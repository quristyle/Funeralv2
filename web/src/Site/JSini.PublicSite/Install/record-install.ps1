# QuriRecord(화면 녹화) 설치·삭제 (Windows) — 소개 사이트가 내준다.
#   irm jsini.co.kr/record.ps1 | iex             설치본을 조용히(/S) 깔고 바로 띄운다. 다시 치면 새 판으로 바꾼다
#   irm jsini.co.kr/record-uninstall.ps1 | iex   삭제(설치본의 제거 프로그램을 조용히 부른다)
# irm | iex 에는 옵션을 넘길 길이 없어 서버가 주소에 따라 아래 __ACTION__ 을 채운다.
# 설치본은 electron-builder NSIS 다(QuriRecord 저장소 electron-builder.json5) — /S 면 이 사용자에게만 깔린다.
& {
$ErrorActionPreference = 'Stop'
$ProgressPreference = 'SilentlyContinue'
$action = '__ACTION__'
$site = '__SITE__'
$short = $site -replace '^https?://', ''

function Get-QuriRecordEntry {
  $roots = 'HKCU:\Software\Microsoft\Windows\CurrentVersion\Uninstall',
           'HKLM:\Software\Microsoft\Windows\CurrentVersion\Uninstall',
           'HKLM:\Software\WOW6432Node\Microsoft\Windows\CurrentVersion\Uninstall'
  foreach ($r in $roots) {
    Get-ChildItem $r -ErrorAction SilentlyContinue |
      ForEach-Object { Get-ItemProperty $_.PSPath -ErrorAction SilentlyContinue } |
      Where-Object { $_.DisplayName -like 'QuriRecord*' -and $_.UninstallString } |
      ForEach-Object { [pscustomobject]@{ Hive = $r.Substring(0, 4); Name = $_.DisplayName; Path = $_.PSPath; Location = $_.InstallLocation; Icon = $_.DisplayIcon; Command = $(if ($_.QuietUninstallString) { $_.QuietUninstallString } else { "$($_.UninstallString) /S" }) } }
  }
}

# 깐 실행 파일. 설치 자리는 사용자가 바꿀 수 있어(allowToChangeInstallationDirectory) 등록부를 먼저 믿고, 없으면 기본 자리를 본다.
function Get-QuriRecordExe {
  foreach ($e in @(Get-QuriRecordEntry)) {
    if ($e.Location) {
      $exe = Join-Path $e.Location 'QuriRecord.exe'
      if (Test-Path -LiteralPath $exe) { return $exe }
    }
    if ($e.Icon) {
      $icon = ($e.Icon -replace ',\d+$', '').Trim('"')
      if ($icon -like '*.exe' -and (Test-Path -LiteralPath $icon)) { return $icon }
    }
  }
  foreach ($d in @("$env:LOCALAPPDATA\Programs\QuriRecord", "$env:ProgramFiles\QuriRecord", "${env:ProgramFiles(x86)}\QuriRecord")) {
    $exe = Join-Path $d 'QuriRecord.exe'
    if (Test-Path -LiteralPath $exe) { return $exe }
  }
  return $null
}

if ($action -eq 'uninstall') {
  $entries = @(Get-QuriRecordEntry)
  if ($entries.Count -eq 0) { Write-Host '이 PC 에 설치된 QuriRecord 가 없습니다. 무설치(zip)판은 풀어 둔 폴더만 지우면 됩니다.'; return }
  Write-Host '==> 실행 중인 QuriRecord 끄기'
  Get-Process QuriRecord -ErrorAction SilentlyContinue | Stop-Process -Force -ErrorAction SilentlyContinue
  Start-Sleep -Seconds 1
  $admin = ([Security.Principal.WindowsPrincipal][Security.Principal.WindowsIdentity]::GetCurrent()).IsInRole([Security.Principal.WindowsBuiltInRole]::Administrator)
  foreach ($e in $entries) {
    if ($e.Hive -eq 'HKLM' -and -not $admin) { Write-Host "$($e.Name) 은 모든 사용자용으로 깔려 있습니다 — 관리자 PowerShell 에서 다시 치십시오."; continue }
    if ($e.Command -notmatch '^\s*"([^"]+)"\s*(.*)$') { Write-Host "제거 명령을 읽지 못했습니다: $($e.Command)"; continue }
    Write-Host "==> 제거: $($e.Name)"
    Start-Process -FilePath $Matches[1] -ArgumentList $Matches[2] -Wait
    # NSIS 제거기는 임시 폴더로 자신을 옮겨 다시 뜨므로 -Wait 가 먼저 돌아온다. 등록이 사라질 때까지 기다린다.
    for ($i = 0; $i -lt 60 -and (Test-Path $e.Path); $i++) { Start-Sleep -Seconds 1 }
    if (Test-Path $e.Path) { Write-Host '아직 지우는 중입니다. 잠시 뒤 앱 목록에서 사라졌는지 확인하십시오.' }
  }
  Write-Host '삭제 완료 — 설정과 녹화본(%APPDATA%\QuriRecord 등)은 남겨 두었습니다.'
  Write-Host "다시 설치: irm $short/record.ps1 | iex"
  return
}

if (-not [Environment]::Is64BitOperatingSystem) { throw '64비트 Windows 10/11 만 지원합니다.' }
# 변수에 받은 뒤 흘린다 — Windows PowerShell 5.1 은 irm 의 배열을 통째로 한 덩어리로 흘려서, 바로 거르면 셋이 함께 걸린다.
$list = Invoke-RestMethod "$site/downloads/qurirecord.manifest.json"
$item = $list | Where-Object { $_.key -eq 'qurirecord-win' } | Select-Object -First 1
if (-not $item) { throw "내려받을 목록에 Windows 설치본이 없습니다: $site/downloads/qurirecord.manifest.json" }

$setup = Join-Path $env:TEMP $item.fileName
Write-Host "==> 내려받기: $($item.url) ($([math]::Round($item.size / 1MB)) MB)"
Invoke-WebRequest -Uri $item.url -OutFile $setup -UseBasicParsing
Write-Host '==> 실행 중인 QuriRecord 끄기'
Get-Process QuriRecord -ErrorAction SilentlyContinue | Stop-Process -Force -ErrorAction SilentlyContinue
Write-Host '==> 설치(/S)'
$p = Start-Process -FilePath $setup -ArgumentList '/S' -Wait -PassThru
Remove-Item $setup -Force -ErrorAction SilentlyContinue
if ($p.ExitCode -ne 0) { throw "설치가 실패했습니다(종료 코드 $($p.ExitCode))." }
Write-Host "설치 완료 (v$($item.version))"

# 조용히(/S) 깔면 마침 화면이 없어 아무것도 뜨지 않는다 — 깐 자리를 찾아 직접 띄운다.
$exe = Get-QuriRecordExe
if ($exe) {
  Write-Host '==> 실행'
  try {
    Start-Process -FilePath $exe -WorkingDirectory (Split-Path -Parent $exe)
    Start-Sleep -Seconds 3
    if (Get-Process QuriRecord -ErrorAction SilentlyContinue) {
      Write-Host 'QuriRecord 가 떴습니다 — 다음부터는 시작 메뉴 · 바탕화면에서 엽니다.'
    } else {
      Write-Host "⚠ 바로 뜨지 않았습니다. 시작 메뉴의 QuriRecord 로 열어 보십시오($exe)."
    }
  } catch {
    Write-Host "⚠ 띄우지 못했습니다($($_.Exception.Message)) — 시작 메뉴 · 바탕화면의 QuriRecord 로 엽니다."
  }
} else {
  Write-Host '깐 자리를 찾지 못해 띄우지 않았습니다 — 시작 메뉴 · 바탕화면의 QuriRecord 로 엽니다.'
}

Write-Host "지우려면: irm $short/record-uninstall.ps1 | iex"
}
