# 빈소 플레이어 설치 (Windows) — 포털 /p.ps1 이 내준다.
#   irm portal.jsini.co.kr/p.ps1 | iex
$ErrorActionPreference = 'Stop'
$portal = '__PORTAL__'
$zip = Join-Path $env:TEMP 'funeralv2_player-windows-x64.zip'
$dst = Join-Path $env:LOCALAPPDATA 'funeralv2_player'

Write-Host '==> 내려받기: windows-x64.zip'
curl.exe -fSL -o $zip "$portal/dl/windows-x64.zip"
if ($LASTEXITCODE -ne 0) { throw "내려받지 못했습니다 (curl 종료 코드 $LASTEXITCODE)" }

Write-Host "==> 압축 풀기: $dst"
Expand-Archive -Path $zip -DestinationPath $dst -Force
Remove-Item $zip -Force
Write-Host "설치 완료: $dst\funeralv2_player.exe"
