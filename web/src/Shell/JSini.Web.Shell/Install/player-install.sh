#!/bin/sh
# 빈소 플레이어 설치 — 포털 /p.sh 가 내준다. 사람이 장비 앞에서 직접 칠 수 있게 명령을 짧게 둔다.
#
#   curl -fsSL portal.jsini.co.kr/p.sh | sh               이 장비에 맞는 .deb
#   curl -fsSL portal.jsini.co.kr/p.sh | sh -s novideo    저사양(Debian 12) 영상 없는 판
#   curl -fsSL portal.jsini.co.kr/p.sh | sh -s tar        .deb 를 못 쓰는 장비(수동 배치)
#   curl -fsSL portal.jsini.co.kr/p.sh | sh -s apk        PC 에서 adb 로 Android TV 에 설치
#   curl -fsSL portal.jsini.co.kr/p.sh | sh -s uninstall  이 장비의 플레이어 삭제(.deb · 수동 배치 모두)
#   curl -fsSL portal.jsini.co.kr/p.sh | sh -s apk uninstall   PC 에서 adb 로 Android TV 의 앱 삭제
#
# 배포판·아키텍처는 /etc/os-release 와 dpkg 로 알아내고, 파일은 포털의 /dl/{이름} 이 늘 최신 판으로 넘긴다.
# 맞는 파일 이름은 AuthServer ShortNameOf · 「플레이어 다운로드」 화면과 같은 규칙이다.
set -eu

PORTAL='__PORTAL__'

kind=deb
novideo=
distro=
uninstall=
for a in "$@"; do
  case "$a" in
    deb|tar|apk) kind=$a ;;
    uninstall|remove) uninstall=1 ;;
    novideo) novideo=-novideo ;;
    ubuntu24|debian12|debian13) distro=$a ;;
    -h|--help|help)
      echo "옵션: novideo(저사양 영상 없음) · tar(수동 배치) · apk(adb) · ubuntu24 · debian12 · debian13(배포판 지정) · uninstall(삭제)"
      exit 0 ;;
    *) echo "알 수 없는 옵션: $a (novideo · tar · apk · ubuntu24 · debian12 · debian13 · uninstall)" >&2; exit 2 ;;
  esac
done

say() { printf '\033[1m==> %s\033[0m\n' "$*"; }
die() { printf '설치 중단: %s\n' "$*" >&2; exit 1; }

fetch() { # fetch <이름> <저장할 파일>
  if command -v curl >/dev/null 2>&1; then
    curl -fSL --retry 2 -o "$2" "$PORTAL/dl/$1"
  elif command -v wget >/dev/null 2>&1; then
    wget -O "$2" "$PORTAL/dl/$1"
  else
    die "curl 이나 wget 이 필요합니다."
  fi
}

# 앱 아이디 · 패키지 이름 · 배치 경로의 정본은 packaging/build_deb.sh 와 android/app/build.gradle.kts 다.
APK_ID=com.quristyle.funeralv2_player
DEB_PKG=funeralv2-player

# ── Android: 장비가 아니라 adb 를 쥔 PC 에서 돈다 ─────────────
if [ "$kind" = apk ] && [ -n "$uninstall" ]; then
  command -v adb >/dev/null 2>&1 || die "adb 가 없습니다. Android platform-tools 를 설치하고 adb connect <기기IP> 를 먼저 하십시오."
  say "adb uninstall $APK_ID"
  adb uninstall "$APK_ID" || die "삭제하지 못했습니다. 이미 지웠거나 adb 연결이 끊겼습니다(adb devices 로 확인)."
  say "삭제 완료"
  exit 0
fi

if [ "$kind" = apk ]; then
  command -v adb >/dev/null 2>&1 || die "adb 가 없습니다. Android platform-tools 를 설치하고 adb connect <기기IP> 를 먼저 하십시오."
  apk=funeralv2_player.apk
  say "APK 내려받기"
  fetch android-releasesigned.apk "$apk" 2>/dev/null || fetch android-debugsigned.apk "$apk" \
    || die "이 판에 APK 가 없습니다."
  say "adb install"
  adb install -r "$apk"
  rm -f "$apk"
  say "설치 완료"
  exit 0
fi

# ── 리눅스 장비 ─────────────────────────────────────────────
[ "$(uname -s)" = Linux ] || die "리눅스 장비에서 실행하십시오. (Windows: PowerShell 에서 irm ${PORTAL#https://}/p.ps1 | iex · 삭제는 u.ps1)"

if [ "$(id -u)" -eq 0 ]; then SUDO=; else
  command -v sudo >/dev/null 2>&1 || die "root 로 실행하거나 sudo 를 설치하십시오."
  SUDO=sudo
fi

# ── 삭제: .deb 로 깔았으면 purge, 수동 배치면 깔았던 파일을 하나씩 걷는다 ──
if [ -n "$uninstall" ]; then
  $SUDO systemctl disable --now funeral-player.service >/dev/null 2>&1 || true
  if command -v dpkg-query >/dev/null 2>&1 \
     && dpkg-query -W -f='${Status}' "$DEB_PKG" 2>/dev/null | grep -q 'ok installed'; then
    say "패키지 삭제 (apt-get purge $DEB_PKG)"
    $SUDO apt-get purge -y "$DEB_PKG"
  else
    say "수동 배치 걷기 (/opt/funeralv2-player)"
    $SUDO rm -rf /opt/funeralv2-player /usr/lib/funeralv2-player
    $SUDO rm -f /usr/bin/funeralv2-player-session /lib/systemd/system/funeral-player.service /etc/default/funeralv2-player
  fi
  $SUDO rm -rf /etc/systemd/system/funeral-player.service.d /etc/funeralv2-player /var/lib/funeralv2-player
  $SUDO rm -f /etc/sudoers.d/funeralv2-player
  $SUDO systemctl daemon-reload >/dev/null 2>&1 || true
  say "삭제 완료 — 함께 깔린 의존 패키지는 sudo apt-get autoremove 로 정리합니다."
  say "장비 설정(장비 코드 등)은 실행 계정의 ~/.local/share/$APK_ID 에 남아 있습니다. 완전히 지우려면 그 폴더도 지웁니다."
  exit 0
fi

if command -v dpkg >/dev/null 2>&1; then
  arch=$(dpkg --print-architecture)
else
  case "$(uname -m)" in
    x86_64|amd64) arch=amd64 ;;
    aarch64|arm64) arch=arm64 ;;
    *) arch=$(uname -m) ;;
  esac
fi

if [ -z "$distro" ]; then
  [ -r /etc/os-release ] || die "/etc/os-release 가 없어 배포판을 알 수 없습니다. ubuntu24 · debian12 · debian13 중 하나를 옵션으로 주십시오."
  . /etc/os-release
  case "${ID:-}" in
    ubuntu) distro=ubuntu24 ;;
    debian|raspbian)
      case "${VERSION_ID:-}" in
        12) distro=debian12 ;;
        13) distro=debian13 ;;
        *) die "Debian ${VERSION_ID:-?} 용 판은 없습니다(12 · 13 만)." ;;
      esac ;;
    *) die "${PRETTY_NAME:-이 배포판} 용 판은 없습니다. Ubuntu 24.04 · Debian 12 · Debian 13 만 됩니다." ;;
  esac
fi

case "$distro-$arch" in
  ubuntu24-amd64|ubuntu24-arm64|debian12-arm64|debian13-arm64) ;;
  *) die "$distro $arch 용 판은 없습니다." ;;
esac
if [ -n "$novideo" ] && [ "$distro" != debian12 ]; then
  die "영상 없는 판(novideo)은 Debian 12 arm64 에만 있습니다."
fi


tmp=$(mktemp -d)
trap 'rm -rf "$tmp"' EXIT
chmod 755 "$tmp"   # apt 의 _apt 사용자가 읽을 수 있어야 한다

if [ "$kind" = deb ]; then
  name="$distro$novideo-$arch.deb"
  say "내려받기: $name ($distro · $arch)"
  fetch "$name" "$tmp/$name"
  chmod 644 "$tmp/$name"
  say "설치 (apt)"
  $SUDO apt-get update
  $SUDO apt-get install -y "$tmp/$name"
  say "설치 완료 — sudo reboot 하면 화면에 자동 실행됩니다."
else
  name="$distro$novideo-$arch.tar.gz"
  say "내려받기: $name ($distro · $arch)"
  fetch "$name" "$tmp/$name"
  tar -xzf "$tmp/$name" -C "$tmp"
  dir=$(find "$tmp" -mindepth 1 -maxdepth 1 -type d | head -n 1)
  [ -n "$dir" ] || die "묶음을 풀지 못했습니다."
  say "배치 (/opt/funeralv2-player)"
  $SUDO rm -rf /opt/funeralv2-player
  $SUDO cp -a "$dir/bundle" /opt/funeralv2-player
  $SUDO install -m 755 "$dir/bin/funeralv2-player-session" /usr/bin/
  $SUDO install -m 644 "$dir/systemd/funeral-player.service" /lib/systemd/system/
  $SUDO install -m 644 "$dir/funeralv2-player.default" /etc/default/funeralv2-player
  $SUDO systemctl daemon-reload
  say "배치 완료 — 의존 패키지를 설치하고 /etc/default/funeralv2-player 에 실행 계정을 적은 뒤"
  say "sudo systemctl enable --now funeral-player.service"
fi
