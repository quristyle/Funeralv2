# quriCapture(화면 캡처) 설치·삭제 (Windows) — 소개 사이트가 내준다.
#   irm jsini.co.kr/capture.ps1 | iex             설치(다시 치면 새 판으로 바꾼다)
#   irm jsini.co.kr/capture-uninstall.ps1 | iex   삭제
# irm | iex 에는 옵션을 넘길 길이 없어 서버가 주소에 따라 아래 __ACTION__ 을 채운다.
# 통째로 스크립트 블록에 담는다 — iex 는 부른 창의 범위에서 돌아서, 안 담으면 변수가 그 창에 남고 exit 가 창을 닫는다.
& {
$ErrorActionPreference = 'Stop'
$ProgressPreference = 'SilentlyContinue'
$action = '__ACTION__'
$site = '__SITE__'
$short = $site -replace '^https?://', ''
$dst = Join-Path $env:LOCALAPPDATA 'Programs\quriCapture'
$exe = Join-Path $dst 'quriCapture.exe'
$lnk = Join-Path ([Environment]::GetFolderPath('Programs')) 'quriCapture.lnk'

function Stop-QuriCapture {
  # 그냥 죽이면 가로챈 단축키가 풀리지 않는다 — --quit 은 돌려준 뒤 워치독까지 데리고 나간다.
  if (Test-Path $exe) {
    try { Start-Process -FilePath $exe -ArgumentList '--quit' -WindowStyle Hidden -Wait -ErrorAction Stop } catch { }
    Start-Sleep -Seconds 1
  }
  Get-Process quriCapture, quriWatchdog, quriEditor -ErrorAction SilentlyContinue | Stop-Process -Force -ErrorAction SilentlyContinue
}

if ($action -eq 'uninstall') {
  if (-not (Test-Path $dst) -and -not (Test-Path $lnk)) { Write-Host "이 PC 에 설치된 quriCapture 가 없습니다($dst)."; return }
  Write-Host '==> 실행 중인 quriCapture 끄기'
  Stop-QuriCapture
  # 로그인할 때 자동 실행(HKCU ...\Run 의 quriCapture 값)은 트레이 설정에서 켠 것이다. 지운 exe 를 가리키지 않게 함께 뺀다.
  Remove-ItemProperty -Path 'HKCU:\Software\Microsoft\Windows\CurrentVersion\Run' -Name 'quriCapture' -ErrorAction SilentlyContinue
  foreach ($p in @($dst, $lnk)) {
    if (Test-Path $p) { Write-Host "==> 지우기: $p"; Remove-Item -Recurse -Force $p }
  }
  Write-Host '삭제 완료 — 설정(%APPDATA%\quriCapture)과 캡처한 그림(사진\quriCapture)은 남겨 두었습니다.'
  Write-Host "다시 설치: irm $short/capture.ps1 | iex"
  return
}

if (-not [Environment]::Is64BitOperatingSystem) { throw '64비트 Windows 10/11 만 지원합니다.' }
# 변수에 받은 뒤 흘린다 — Windows PowerShell 5.1 은 irm 의 배열을 통째로 한 덩어리로 흘려서, 바로 거르면 셋이 함께 걸린다.
$list = Invoke-RestMethod "$site/downloads/capture.manifest.json"
$item = $list | Where-Object { $_.key -eq 'quricapture-win' } | Select-Object -First 1
if (-not $item) { throw "내려받을 목록에 Windows 판이 없습니다: $site/downloads/capture.manifest.json" }

$zip = Join-Path $env:TEMP $item.fileName
Write-Host "==> 내려받기: $($item.url)"
Invoke-WebRequest -Uri $item.url -OutFile $zip -UseBasicParsing
Write-Host '==> 실행 중인 quriCapture 끄기'
Stop-QuriCapture
# 네 실행 파일이 서로를 자기 옆에서 찾는다 — 한 폴더에 통째로 푼다.
Write-Host "==> 풀기: $dst"
New-Item -ItemType Directory -Force -Path $dst | Out-Null
Expand-Archive -Path $zip -DestinationPath $dst -Force
Remove-Item $zip -Force -ErrorAction SilentlyContinue

$shell = New-Object -ComObject WScript.Shell
$s = $shell.CreateShortcut($lnk)
$s.TargetPath = $exe
$s.WorkingDirectory = $dst
$s.Save()
Write-Host "==> 시작 메뉴: $lnk"

Start-Process -FilePath $exe -WorkingDirectory $dst
Write-Host "설치 완료 (v$($item.version)) — 트레이 아이콘을 확인하세요. 로그인할 때 자동 실행은 트레이 메뉴의 [설정…] 에서 켭니다."
Write-Host "지우려면: irm $short/capture-uninstall.ps1 | iex"
}
