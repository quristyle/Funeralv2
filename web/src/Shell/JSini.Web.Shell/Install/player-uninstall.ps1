# 빈소 플레이어 삭제 (Windows) — 포털 /u.ps1 이 내준다.
#   irm portal.jsini.co.kr/u.ps1 | iex
# 설치 폴더는 player-install.ps1, 설정 폴더(%APPDATA%\com.quristyle\JSINI)는 windows/runner/Runner.rc 의 회사·제품 이름이 정한다.
$ErrorActionPreference = 'Stop'
$portal = '__PORTAL__'
$dst = Join-Path $env:LOCALAPPDATA 'funeralv2_player'
$cfg = Join-Path $env:APPDATA 'com.quristyle\JSINI'

Write-Host '==> 실행 중인 플레이어 끄기'
Get-Process funeralv2_player -ErrorAction SilentlyContinue | Stop-Process -Force
Start-Sleep -Milliseconds 500

foreach ($p in @($dst, $cfg)) {
  if (Test-Path $p) {
    Write-Host "==> 지우기: $p"
    Remove-Item -Recurse -Force $p
  }
}
Write-Host "삭제 완료 (다시 설치: irm $($portal -replace '^https?://','')/p.ps1 | iex)"
