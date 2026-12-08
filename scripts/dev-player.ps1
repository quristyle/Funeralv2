# ============================================================
# funeralv2_player Windows 판을 띄우고 끈다 (dev.bat 의 player 가 부른다)
# ============================================================
#
#   -Action exe      띄울 exe 경로 한 줄 (없으면 아무것도 안 찍는다)
#   -Action start    exe 를 띄운다          STARTED pid=… | NO_EXE | FAILED …
#   -Action stop     떠 있는 플레이어를 내린다  NOT_RUNNING | STOPPED | FAILED pid=…
#   -Action status   UP pid=… | DOWN
#
# 플레이어는 포트를 열지 않아서 dev-stop.ps1 처럼 포트로 판정할 수 없다.
# 대신 **이 저장소의 build\windows 아래에서 실행된 funeralv2_player.exe** 만
# 플레이어로 본다. 이름만으로 고르면 설치본(배포판 플레이어)까지 죽는다.
# ============================================================

[CmdletBinding()]
param(
    [Parameter(Mandatory = $true)][ValidateSet('exe', 'start', 'stop', 'status')][string] $Action,
    [Parameter(Mandatory = $true)][string] $Root,
    [string] $Log = ''
)

$ErrorActionPreference = 'Stop'

$Root     = [IO.Path]::GetFullPath($Root).TrimEnd('\')
$buildDir = Join-Path $Root 'funeralv2_player\build\windows'
$exeName  = 'funeralv2_player.exe'
if (-not $Log) { $Log = Join-Path $Root 'logs\player.log' }

# Release 와 Debug 중 **나중에 빌드된 것**. 방금 고친 소스를 보려는 것이므로
# 판의 종류보다 새것이 낫다(flutter run 은 Debug 를, 빌드 후 실행은 Release 를 갱신한다).
function Find-Exe {
    if (-not (Test-Path $buildDir)) { return $null }
    Get-ChildItem -Path $buildDir -Filter $exeName -Recurse -File -ErrorAction SilentlyContinue |
        Where-Object { $_.Directory.Parent.Name -eq 'runner' } |
        Sort-Object LastWriteTime -Descending |
        Select-Object -First 1 -ExpandProperty FullName
}

function Read-Snapshot {
    $byPid = @{}; $children = @{}
    foreach ($p in Get-CimInstance Win32_Process -Property ProcessId, ParentProcessId, Name, CommandLine, ExecutablePath) {
        $id = [int]$p.ProcessId; $parent = [int]$p.ParentProcessId
        $byPid[$id] = $p
        if (-not $children.ContainsKey($parent)) { $children[$parent] = New-Object 'System.Collections.Generic.List[int]' }
        $children[$parent].Add($id)
    }
    [pscustomobject]@{ ByPid = $byPid; Children = $children }
}

function Get-PlayerExePids($snap) {
    foreach ($p in $snap.ByPid.Values) {
        $exe = $p.ExecutablePath
        if ($p.Name -ieq $exeName -and $exe -and $exe.StartsWith($buildDir + '\', [StringComparison]::OrdinalIgnoreCase)) {
            [int]$p.ProcessId
        }
    }
}

# 이 스크립트와 그 조상(dev.bat · 제어판)은 죽이지 않는다.
function Get-ProtectedPids($snap) {
    $set = New-Object 'System.Collections.Generic.HashSet[int]'
    $cur = $PID
    for ($i = 0; $i -lt 32 -and $snap.ByPid.ContainsKey($cur); $i++) {
        [void]$set.Add($cur)
        $cur = [int]$snap.ByPid[$cur].ParentProcessId
        if ($cur -le 4) { break }
    }
    $set
}

# 위로 올라가며 플레이어를 띄운 껍데기까지 함께 내린다.
#   dev.bat 으로 띄웠으면   cmd /c "…\funeralv2_player.exe" > log
#   flutter run 이면        cmd /c flutter.bat run → dart(flutter_tools) → exe
# 명령줄에 flutter·funeralv2_player 가 없는 셸(사용자 터미널, 편집기)에서 멈춘다.
function Test-Launcher($p) {
    if (-not $p) { return $false }
    if ($p.Name -notin @('cmd.exe', 'dart.exe', 'dartaotruntime.exe')) { return $false }
    $cmd = $p.CommandLine
    return ($cmd -and $cmd -match '(?i)flutter|funeralv2_player')
}

function Get-Targets($snap, $protected) {
    $targets = New-Object 'System.Collections.Generic.HashSet[int]'
    foreach ($seed in Get-PlayerExePids $snap) {
        $top = $seed
        for ($i = 0; $i -lt 8; $i++) {
            $parent = [int]$snap.ByPid[$top].ParentProcessId
            if ($parent -le 4 -or -not $snap.ByPid.ContainsKey($parent)) { break }
            if ($protected.Contains($parent)) { break }
            if (-not (Test-Launcher $snap.ByPid[$parent])) { break }
            $top = $parent
        }
        # 껍데기 아래 전부 (flutter run 이면 frontend_server 같은 곁가지도 있다)
        $queue = New-Object 'System.Collections.Generic.Queue[int]'
        $queue.Enqueue($top)
        while ($queue.Count -gt 0) {
            $id = $queue.Dequeue()
            if ($protected.Contains($id) -or -not $targets.Add($id)) { continue }
            if ($snap.Children.ContainsKey($id)) { foreach ($k in $snap.Children[$id]) { $queue.Enqueue($k) } }
        }
    }
    $targets
}

switch ($Action) {
    'exe' {
        $exe = Find-Exe
        if ($exe) { Write-Output $exe }
        exit 0
    }

    'status' {
        $pids = @(Get-PlayerExePids (Read-Snapshot))
        if ($pids.Count) { Write-Output ('UP pid={0}' -f ($pids -join ',')) } else { Write-Output 'DOWN' }
        exit 0
    }

    'start' {
        $exe = Find-Exe
        if (-not $exe) { Write-Output 'NO_EXE'; exit 2 }

        $logDir = Split-Path $Log -Parent
        if (-not (Test-Path $logDir)) { New-Item -ItemType Directory -Force $logDir | Out-Null }

        # cmd 를 숨긴 **새 콘솔**로 띄운다. 부른 터미널의 콘솔을 물려받으면 그 창을
        # 닫을 때 플레이어도 함께 죽는다(exe 가 부모 콘솔에 붙는다 — runner\main.cpp).
        # 숨는 것은 콘솔뿐이고 플레이어 창은 그대로 보인다.
        # 작업 폴더는 exe 폴더 — DartProject(L"data") 가 상대 경로다.
        $cmdArgs = '/d /s /c ""{0}" > "{1}" 2>&1"' -f $exe, $Log
        Start-Process -FilePath "$env:ComSpec" -ArgumentList $cmdArgs `
            -WorkingDirectory (Split-Path $exe -Parent) -WindowStyle Hidden | Out-Null

        $deadline = (Get-Date).AddSeconds(10)
        while ((Get-Date) -lt $deadline) {
            $pids = @(Get-PlayerExePids (Read-Snapshot))
            if ($pids.Count) { Write-Output ('STARTED pid={0} exe={1}' -f ($pids -join ','), $exe); exit 0 }
            Start-Sleep -Milliseconds 300
        }
        Write-Output ('FAILED exe={0}' -f $exe)
        exit 1
    }

    'stop' {
        $snap    = Read-Snapshot
        $targets = Get-Targets $snap (Get-ProtectedPids $snap)
        if ($targets.Count -eq 0) { Write-Output 'NOT_RUNNING'; exit 0 }

        foreach ($pass in 1, 2) {
            foreach ($id in ($targets | Sort-Object)) {
                try { Stop-Process -Id $id -Force -ErrorAction Stop } catch { }
            }
            $deadline = (Get-Date).AddSeconds(4)
            while ((Get-Date) -lt $deadline) {
                if (-not @(Get-PlayerExePids (Read-Snapshot)).Count) { break }
                Start-Sleep -Milliseconds 250
            }
            $snap    = Read-Snapshot
            $targets = Get-Targets $snap (Get-ProtectedPids $snap)
            if ($targets.Count -eq 0) { break }
        }

        $left = @(Get-PlayerExePids (Read-Snapshot))
        if ($left.Count -eq 0) { Write-Output 'STOPPED'; exit 0 }
        Write-Output ('FAILED pid={0}' -f ($left -join ','))
        exit 1
    }
}
