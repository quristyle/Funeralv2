#!/usr/bin/env bash
#
# funeralv2_player 의 Linux 빌드 산출물을 배포 패키지로 만든다.
#
#   사용법: bash packaging/build_deb.sh <버전>
#   예:     bash packaging/build_deb.sh 1.0.0
#
# 선행 조건: funeralv2_player 에서 `flutter build linux --release` 가 완료되어 있을 것.
#
# 산출물 (dist/):
#   funeralv2-player_<버전>_<배포판>_<arch>.deb          ← 현장 배포 주력
#   funeralv2_player-<버전>-<배포판>-<arch>.tar.gz       ← deb 를 쓸 수 없는 환경용
#
#
# ── 왜 파일 이름에 배포판이 들어가나 ────────────────────────
#
# Flutter 리눅스 빌드는 **빌드한 곳의 glibc 를 그대로 요구한다.**
# Debian 13 trixie(glibc 2.41)에서 빌드한 바이너리는 Ubuntu 24.04(glibc 2.39)에서
# 실행되지 않는다 — 그 반대는 된다. 그래서 배포판마다 따로 빌드해야 하고,
# 산출물이 섞이지 않게 이름으로 구분한다.
#
# 의존 패키지 이름도 배포판마다 다르다(jammy 는 libgtk-3-0, noble/trixie 는
# libgtk-3-0t64). 그래서 `/etc/os-release` 를 보고 고른다.
# 빌드하는 컨테이너·러너가 곧 대상 환경이므로 이 판단이 맞다.
#
# **xwayland 는 우리가 걸어야 한다.** 데비안의 cage 는 Xwayland 지원으로 빌드되어
# 있어서 `/usr/bin/Xwayland` 가 없으면 세션 생성 단계에서 죽는다 — 그런데 cage
# 패키지는 xwayland 를 Depends 에도 Recommends 에도 걸지 않는다. 그 상태에서는
# cage 만 뜬 채 플레이어가 아예 실행되지 않고, 화면은 까만 채로 남는다.
#
# **libmpv 만은 배포판 표로 고르지 않는다.** 꾸러미 이름은 t64 전환이 아니라
# mpv 의 SONAME 을 따라가는데 둘이 같이 가지 않는다 — bookworm 은 gtk 가 t64
# 이전(libgtk-3-0)인데 mpv 는 이미 libmpv2(0.35.1-4)다. 표로 적었다가 bookworm
# 에서 `libmpv1 하지만 설치할 수 없습니다` 로 설치가 통째로 막혔다. 그래서
# **산출물이 실제로 요구하는 SONAME 을 읽어** 이름을 끌어낸다. 추측이 아니다.
#
# 환경변수로 덮어쓸 수 있다.
#   PLAYER_DISTRO_TAG    파일 이름에 넣을 배포판 태그 (debian13 · ubuntu24 …)
#   PLAYER_DEB_DEPENDS   Depends 줄 전체
#   PLAYER_DEB_ARCH      dpkg 아키텍처 (기본: dpkg --print-architecture)
#   PLAYER_OS_RELEASE    배포판을 읽을 파일 (기본: /etc/os-release)
#   PLAYER_NO_VIDEO      1 이면 영상 없는 경량 빌드로 본다 (아래 참고)
#   DEB_MAINTAINER       패키지 관리자 주소
#
#
# ── 영상 없는 경량 빌드 (PLAYER_NO_VIDEO=1) ──────────────────
#
# libmpv 를 Depends 에서 빼고 파일 이름에 `-novideo` 를 붙인다.
#   funeralv2-player_<버전>_debian12-novideo_arm64.deb
#
# **dpkg 패키지 이름은 그대로 `funeralv2-player` 다.** 바꾸면 앱이 스스로 받은
# 새 판을 apply-update 가 거부하고(패키지 이름을 검증한다) 갈아끼우기도 안 된다.
# 갈래를 가리는 일은 받는 쪽이 한다 — update_service.dart 의 PlayerTarget.variant.
# 까닭은 docs/player-novideo-build.md 4절.
#
# 이 스크립트는 **빌드 산출물이 정말 영상 없는 것인지 확인하지 않는다.**
# 만드는 길은 packaging/build_novideo.sh 하나로 두는 편이 안전하다.
#
# 뒤의 둘은 판별 결과를 확인해 볼 수 있게 열어 둔 것이다.
#   PLAYER_DEB_ARCH=arm64 PLAYER_OS_RELEASE=/tmp/os bash packaging/build_deb.sh 1.0.0
#
set -euo pipefail

VERSION="${1:?사용법: bash packaging/build_deb.sh <버전>}"

ROOT="$(cd "$(dirname "$0")/.." && pwd)"
APP_DIR="$ROOT/funeralv2_player"
DIST="$ROOT/dist"

PKG_NAME="funeralv2-player"
ARCH="${PLAYER_DEB_ARCH:-$(dpkg --print-architecture)}"

# 영상 없는 경량 빌드인가. `1` 과 `true` 를 모두 받는다.
case "${PLAYER_NO_VIDEO:-}" in
  1|true|TRUE|yes) NO_VIDEO=1 ;;
  *)               NO_VIDEO=0 ;;
esac

# Flutter 의 리눅스 출력 폴더는 **dpkg 아키텍처 이름과 다르다.**
#   dpkg   : amd64 / arm64
#   Flutter: x64   / arm64      ← x86_64 만 이름이 갈린다
# 예전에는 $ARCH 를 그대로 경로에 썼다가 amd64 에서 산출물을 못 찾고 죽었다.
case "$ARCH" in
  amd64) FLUTTER_ARCH='x64' ;;
  *)     FLUTTER_ARCH="$ARCH" ;;
esac
BUNDLE="$APP_DIR/build/linux/$FLUTTER_ARCH/release/bundle"

# 패키지 관리자 주소. 필요하면 DEB_MAINTAINER 환경변수로 덮어쓴다.
MAINTAINER="${DEB_MAINTAINER:-quristyle <quristyle@users.noreply.github.com>}"

# ---------------------------------------------------------------------------
# 대상 배포판 판별
# ---------------------------------------------------------------------------
#
# 여기서 정하는 것은 둘이다.
#   DISTRO_TAG   파일 이름에 넣을 짧은 이름
#   DEPENDS      .deb 의 Depends 줄
#
# 산출물이 링크한 libmpv 의 SONAME 에서 꾸러미 이름을 끌어낸다.
# 영상 없는 빌드에서는 아무것도 안 나오고 MPV_DEP 가 빈 문자열로 남는다.
MPV_DEP=''
detect_mpv_dep() {
  local soname=''
  if command -v readelf >/dev/null 2>&1; then
    soname="$(find "$BUNDLE" -name '*.so*' -exec readelf -d {} + 2>/dev/null       | grep -o 'libmpv\.so\.[0-9][0-9]*' | sort -u | head -1 || true)"
  fi
  # readelf 가 없는 곳을 대비해 바이트에서 직접 찾는다(SONAME 은 문자열로 박혀 있다).
  if [ -z "$soname" ]; then
    soname="$(grep -rhao 'libmpv\.so\.[0-9][0-9]*' "$BUNDLE" 2>/dev/null | sort -u | head -1 || true)"
  fi

  case "$soname" in
    '') MPV_DEP='' ;;
    *)  MPV_DEP="libmpv${soname##*.}" ;;
  esac

  # 갈래와 산출물이 어긋나면 여기서 멈춘다. 경량판에 libmpv 가 남은 채로 나가면
  # 이 갈래를 만든 뜻이 없고, 영상판에 없으면 영상이 안 나오는 것을 모른 채 나간다.
  if [ "$NO_VIDEO" = 1 ] && [ -n "$MPV_DEP" ]; then
    echo "오류: 경량 빌드인데 산출물이 $soname 를 요구한다." >&2
    exit 1
  fi
  if [ "$NO_VIDEO" != 1 ] && [ -z "$MPV_DEP" ]; then
    echo "경고: 영상판인데 산출물에서 libmpv 를 찾지 못했다. 영상이 안 나올 수 있다." >&2
  fi
}

# 모르는 배포판이면 noble/trixie 기준(t64 이후)을 쓴다. 요즘 배포판은 대부분
# 그쪽이고, 틀리면 설치할 때 apt 가 없는 패키지를 알려 주므로 조용히 깨지지 않는다.
detect_target() {
  local id='' ver=''
  local os_release="${PLAYER_OS_RELEASE:-/etc/os-release}"

  # `/etc/os-release` 는 **VERSION 이라는 이름을 쓴다**
  # (예: VERSION="24.04.4 LTS (Noble Numbat)"). 아래에서 그것을 읽어 들이면
  # 이 스크립트가 인자로 받은 **패키지 버전이 통째로 덮인다.**
  # 그러면 control 파일의 Version 이 '24.04.4 LTS (Noble Numbat)' 이 되어
  # dpkg-deb 가 "version string has embedded spaces" 로 거절한다.
  # 그래서 함수 안에서 local 로 가려 두고, 읽은 뒤에는 쓰지 않는다.
  local VERSION VERSION_CODENAME PRETTY_NAME NAME ID_LIKE

  if [ -r "$os_release" ]; then
    # shellcheck disable=SC1091
    . "$os_release"
    id="${ID:-}"
    ver="${VERSION_ID:-}"
  fi

  # libmpv 를 뺀 바탕. t64(64비트 time_t) 전환 이후 이름 — Debian 13+ · Ubuntu 24.04+.
  local deps_t64='libgtk-3-0t64, libepoxy0, libsqlite3-0, cage, wlr-randr, xwayland'
  # 전환 이전 이름. Ubuntu 22.04 · Debian 12 가 여기에 든다.
  local deps_pre='libgtk-3-0, libepoxy0, libsqlite3-0, cage, wlr-randr, xwayland'

  # 영상 엔진이 실려 있으면 그 SONAME 에서 꾸러미 이름을 끌어내 앞에 붙인다.
  # 경량 빌드는 아무것도 안 나와 자연히 빠진다 — 그것이 이 갈래의 목표다
  # (들어 있으면 apt 가 ffmpeg 꾸러미를 통째로 끌고 온다).
  detect_mpv_dep
  if [ -n "$MPV_DEP" ]; then
    deps_t64="$MPV_DEP, $deps_t64"
    deps_pre="$MPV_DEP, $deps_pre"
  fi

  case "$id:$ver" in
    debian:12*)  DISTRO_TAG='debian12'; DEPENDS="$deps_pre" ;;
    debian:13*)  DISTRO_TAG='debian13'; DEPENDS="$deps_t64" ;;
    debian:*)    DISTRO_TAG="debian${ver%%.*}"; DEPENDS="$deps_t64" ;;
    ubuntu:22*)  DISTRO_TAG='ubuntu22'; DEPENDS="$deps_pre" ;;
    ubuntu:24*)  DISTRO_TAG='ubuntu24'; DEPENDS="$deps_t64" ;;
    ubuntu:*)    DISTRO_TAG="ubuntu${ver%%.*}"; DEPENDS="$deps_t64" ;;
    *)           DISTRO_TAG='linux';    DEPENDS="$deps_t64" ;;
  esac

  # 명시로 준 값이 있으면 그것을 쓴다.
  DISTRO_TAG="${PLAYER_DISTRO_TAG:-$DISTRO_TAG}"
  DEPENDS="${PLAYER_DEB_DEPENDS:-$DEPENDS}"

  # 갈래 표식은 배포판 태그 뒤에 붙인다 — 파일 이름의 자리를 늘리지 않으려는 것이고,
  # 받는 쪽은 `novideo` 라는 낱말만 본다.
  if [ "$NO_VIDEO" = 1 ]; then
    case "$DISTRO_TAG" in
      *novideo*) ;;
      *) DISTRO_TAG="${DISTRO_TAG}-novideo" ;;
    esac
  fi
}

if [ ! -x "$BUNDLE/funeralv2_player" ]; then
  echo "오류: 빌드 산출물이 없다 → $BUNDLE" >&2
  echo "      먼저 'flutter build linux --release' 를 실행할 것." >&2
  exit 1
fi

detect_target
echo "대상: $DISTRO_TAG / $ARCH"
echo "의존: $DEPENDS"
if [ "$NO_VIDEO" = 1 ]; then
  echo "갈래: 영상·추모곡 없는 경량 빌드 (libmpv 의존 없음)"
fi

# tar.gz 의 README 에 넣을 apt 설치 줄 (Depends 를 그대로 쓴다)
APT_LINE="sudo apt install -y $(echo "$DEPENDS" | sed 's/,//g')"

STAGE="$(mktemp -d)"
trap 'rm -rf "$STAGE"' EXIT
mkdir -p "$DIST"

# ---------------------------------------------------------------------------
# 공통 구성요소: cage 런처 스크립트와 systemd 유닛
# ---------------------------------------------------------------------------

# cage(Wayland 키오스크 컴포지터) 안에서 실행되는 런처.
# wlroots 계열 컴포지터는 커널의 video= 파라미터를 무시하고 EDID 선호 모드를 쓰기 때문에,
# 출력 해상도는 이렇게 컴포지터가 뜬 뒤 wlr-randr 로 잡아야 한다.
# (4K 패널이 3840x2160@30Hz 로 잡히면 사이니지 재생이 끊긴다)
write_launcher() {
  cat > "$1" <<'LAUNCHER'
#!/bin/sh
# cage 내부에서 실행된다. 출력 모드를 고정한 뒤 플레이어를 exec 한다.
set -eu

[ -r /etc/default/funeralv2-player ] && . /etc/default/funeralv2-player

PLAYER_OUTPUT="${PLAYER_OUTPUT:-HDMI-A-1}"
PLAYER_OUTPUT_MODE="${PLAYER_OUTPUT_MODE:-1920x1080}"
PLAYER_GL="${PLAYER_GL:-auto}"

# Mali-400/450(lima 드라이버)은 OpenGL ES 2.0 까지라 Flutter 가 GL 컨텍스트를
# 만들지 못한다("Failed to create OpenGL context"). 그러면 프로세스는 살아 있는데
# 창을 한 번도 안 그려서 **화면이 까만 채로 남고 마우스 커서만 보인다** —
# 서비스는 active 라 로그를 보기 전에는 멀쩡해 보인다.
# 그런 장비에서는 메사의 소프트웨어 GL 로 돌린다. CPU 를 쓰지만 그리기는 한다.
if [ "$PLAYER_GL" = "software" ]; then
  LIBGL_ALWAYS_SOFTWARE=1
elif [ "$PLAYER_GL" = "auto" ]; then
  for d in /sys/class/drm/renderD*/device/driver; do
    [ -e "$d" ] || continue
    case "$(basename "$(readlink -f "$d")")" in
      lima) LIBGL_ALWAYS_SOFTWARE=1 ;;
    esac
  done
fi
if [ -n "${LIBGL_ALWAYS_SOFTWARE:-}" ]; then
  export LIBGL_ALWAYS_SOFTWARE
  echo "소프트웨어 GL 로 실행한다 (PLAYER_GL=$PLAYER_GL)." >&2
fi

if [ "$PLAYER_OUTPUT_MODE" != "none" ] && command -v wlr-randr >/dev/null 2>&1; then
  wlr-randr --output "$PLAYER_OUTPUT" --mode "$PLAYER_OUTPUT_MODE" >/dev/null 2>&1 || \
    echo "경고: 출력 모드 설정 실패 ($PLAYER_OUTPUT $PLAYER_OUTPUT_MODE). 기본 모드로 계속한다." >&2
fi

exec /opt/funeralv2-player/funeralv2_player "$@"
LAUNCHER
  chmod 755 "$1"
}

write_unit() {
  cat > "$1" <<'UNIT'
[Unit]
Description=JSINI 사이니지 플레이어 (cage kiosk)
Documentation=https://github.com/quristyle/Funeralv2
After=systemd-user-sessions.service getty@tty1.service network-online.target
Wants=network-online.target
# tty1 의 로그인 콘솔 대신 플레이어가 화면을 점유한다.
Conflicts=getty@tty1.service

# 디스플레이 매니저가 깔린 데스크톱에서는 아예 뜨지 않는다. GDM 이 이미 seat0 를
# 쥐고 있으면 cage 는 DRM 세션을 못 잡고 10초 만에 죽는데, Restart=always 가 그것을
# 무한 반복하면서 15초마다 새 로그인 세션을 열어 데스크톱 세션을 계속 비활성으로
# 밀어낸다 — 화면이 꺼지고 암호를 넣어도 잠금이 안 풀리는 것처럼 보인다.
# 조건이 걸리면 프로세스도 PAM 세션도 만들지 않으므로 재시작 루프 자체가 없다.
# 디스플레이 매니저가 있는 기기에서 그래도 키오스크로 쓰려면 force-kiosk 를 만든다.
ConditionPathExists=|/etc/funeralv2-player/force-kiosk
ConditionPathExists=|!/etc/X11/default-display-manager

[Service]
Type=simple
# 실제 실행 계정은 설치 시 postinst 가 10-user.conf 드롭인으로 덮어쓴다.
User=quri
# PAMName=login 이 있어야 logind 세션이 만들어지고 seat0(DRM/입력) 접근이 가능하다.
PAMName=login
TTYPath=/dev/tty1
TTYReset=yes
TTYVHangup=yes
StandardInput=tty-fail
StandardOutput=journal
StandardError=journal
EnvironmentFile=-/etc/default/funeralv2-player
Environment=XDG_RUNTIME_DIR=/run/user/1000
ExecStart=/usr/bin/cage -- /usr/bin/funeralv2-player-session
Restart=always
RestartSec=5

[Install]
WantedBy=multi-user.target
UNIT
  chmod 644 "$1"
}

write_defaults() {
  cat > "$1" <<'DEFAULTS'
# funeralv2-player 실행 설정
#
# PLAYER_OUTPUT       출력 커넥터 이름. `wlr-randr` 로 확인한다. (예: HDMI-A-1, HDMI-A-2)
# PLAYER_OUTPUT_MODE  고정할 해상도(예: 1920x1080). "none" 이면 모드를 건드리지 않는다.
#                     주사율은 붙이지 않는다 - 패널마다 59.9 등으로 달라 정확히 맞지 않으면 거부된다.
# PLAYER_GL           그리기 경로. auto(기본) | software | hardware
#                     auto 는 lima(Mali-400/450) 장비만 소프트웨어 GL 로 돌린다.
#                     그 GPU 는 GLES2 까지라 Flutter 가 GL 컨텍스트를 못 만들고,
#                     그러면 화면이 까만 채로 남는다(커서만 보인다).
#                     화면이 까맣게 남는 다른 장비에서는 software 로 바꿔 본다.
#                     소프트웨어 GL 은 CPU 와 메모리를 더 쓴다 - 1080p 보다
#                     1280x720 이 편한 장비가 있다.
#
PLAYER_OUTPUT=HDMI-A-1
PLAYER_OUTPUT_MODE=1920x1080
PLAYER_GL=auto
DEFAULTS
  chmod 644 "$1"
}

# 플레이어 로그를 읽는 길 (현장 진단)
#
#   journalctl -b _COMM=funeralv2_playe
#
# `journalctl -u funeral-player.service` 로는 **안 보인다.** 유닛이
# PAMName=login 으로 사용자 세션을 여는 탓에 앱 출력이 그쪽 슬라이스로 분류되고,
# 줄에는 `cage[pid]` 가 붙는다. 그걸 모르면 로그가 없는 줄 알고 헤맨다.

# 앱이 스스로 새 버전을 설치할 때 쓰는 root 도우미 (결정 D-P2).
#
# 플레이어는 일반 사용자로 돌지만 .deb 설치에는 root 가 필요하다. sudo 를 통째로
# 열지 않고, **인자를 받지 않는 이 스크립트 하나**만 sudoers 로 허용한다(postinst).
# 설치할 파일은 고정 폴더(/var/lib/funeralv2-player/updates)에서만 집고,
# 패키지 이름까지 검증한다 — 그 폴더에 다른 .deb 를 떨어뜨려도 설치되지 않는다.
#
# 앱은 이것을 직접 부르지 않고 `sudo systemd-run --unit=... --collect <이 스크립트>` 로
# 부른다. apt 가 funeral-player.service 를 재시작하면 서비스 cgroup 의 프로세스가
# 전부 죽는데(sudo 자식 포함), systemd-run 은 별도 유닛으로 떼어 내므로
# 설치 도중에 자기가 죽는 일이 없다.
write_apply_update() {
  cat > "$1" <<'APPLY'
#!/bin/sh
# funeralv2-player 새 버전 설치 도우미. sudoers 로 이 파일만 허용된다.
# 로그: journalctl -u funeralv2-player-update
set -eu

UPDATES_DIR=/var/lib/funeralv2-player/updates

DEB="$(ls -1t "$UPDATES_DIR"/*.deb 2>/dev/null | head -1 || true)"
if [ -z "$DEB" ]; then
  echo "설치할 .deb 가 없다: $UPDATES_DIR" >&2
  exit 3
fi

# 패키지 이름 검증 — 이 통로로는 funeralv2-player 만 설치된다.
PKG="$(dpkg-deb -f "$DEB" Package || true)"
if [ "$PKG" != "funeralv2-player" ]; then
  echo "funeralv2-player 패키지가 아니다: $DEB ($PKG)" >&2
  rm -f "$DEB"
  exit 4
fi

echo "설치 시작: $DEB"
# --allow-downgrades: 문제가 있는 버전에서 되돌릴 때도 같은 통로를 쓴다.
apt-get install -y --allow-downgrades "$DEB"
rm -f "$UPDATES_DIR"/*.deb

# postinst 가 '돌고 있으면 재시작' 을 이미 하지만, 명시적으로 한 번 더 보장한다.
systemctl restart funeral-player.service || true
echo "설치 완료"
APPLY
  chmod 755 "$1"
}

# ---------------------------------------------------------------------------
# .deb
# ---------------------------------------------------------------------------
DEB_ROOT="$STAGE/deb"
mkdir -p "$DEB_ROOT/DEBIAN" \
         "$DEB_ROOT/opt/$PKG_NAME" \
         "$DEB_ROOT/usr/bin" \
         "$DEB_ROOT/usr/lib/$PKG_NAME" \
         "$DEB_ROOT/lib/systemd/system" \
         "$DEB_ROOT/etc/default"

cp -a "$BUNDLE/." "$DEB_ROOT/opt/$PKG_NAME/"

# 아이콘과 .desktop. 키오스크(cage)에는 창 장식이 없어 안 보이지만, 데스크톱 배포판에서는
# Wayland 가 창 아이콘을 **앱 ID 와 같은 이름의 .desktop** 에서 찾는다(linux/CMakeLists.txt 의
# APPLICATION_ID). 메뉴에서 띄우면 서비스가 띄운 것과 둘이 되므로 메뉴에는 숨긴다.
if [ -f "$BUNDLE/data/app_icon.png" ]; then
  install -D -m 644 "$BUNDLE/data/app_icon.png" \
    "$DEB_ROOT/usr/share/icons/hicolor/256x256/apps/$PKG_NAME.png"
  install -d "$DEB_ROOT/usr/share/applications"
  cat > "$DEB_ROOT/usr/share/applications/com.quristyle.funeralv2_player.desktop" <<DESKTOP
[Desktop Entry]
Type=Application
Name=JSINI 플레이어
Comment=장례식장 사이니지 플레이어
Exec=/opt/$PKG_NAME/funeralv2_player
Icon=$PKG_NAME
Terminal=false
NoDisplay=true
StartupWMClass=com.quristyle.funeralv2_player
Categories=AudioVideo;
DESKTOP
  chmod 644 "$DEB_ROOT/usr/share/applications/com.quristyle.funeralv2_player.desktop"
fi

write_launcher     "$DEB_ROOT/usr/bin/funeralv2-player-session"
write_unit         "$DEB_ROOT/lib/systemd/system/funeral-player.service"
write_defaults     "$DEB_ROOT/etc/default/$PKG_NAME"
write_apply_update "$DEB_ROOT/usr/lib/$PKG_NAME/apply-update"

INSTALLED_SIZE="$(du -sk "$DEB_ROOT" | cut -f1)"

DESC_VARIANT=''
if [ "$NO_VIDEO" = 1 ]; then
  DESC_VARIANT='
 .
 영상 없는 경량 빌드다. 배경 영상과 추모곡(BGM)을 재생하지 않는다 -
 리눅스에서는 둘이 같은 libmpv 를 쓰기 때문이다. 이미지와 글자만 쓰는
 영정(FUNERAL_PORTRAIT) 호실안내(ROOM_GUIDE) 역할을 1GB 급 장비에 올릴 때 쓴다.'
fi

cat > "$DEB_ROOT/DEBIAN/control" <<CONTROL
Package: $PKG_NAME
Version: $VERSION
Section: video
Priority: optional
Architecture: $ARCH
Maintainer: $MAINTAINER
Installed-Size: $INSTALLED_SIZE
Depends: $DEPENDS
Description: 장례식장 사이니지 플레이어 ($DISTRO_TAG)
 funeralv2 사이니지 플레이어. cage(Wayland 키오스크 컴포지터) 위에서
 전체화면으로 동작하며, systemd 로 부팅 시 자동 실행된다.
 한글 폰트는 앱에 번들되어 있어 별도 설치가 필요 없다.
 .
 이 패키지는 $DISTRO_TAG 에서 빌드했다. Flutter 리눅스 빌드는 빌드한 곳의
 glibc 를 요구하므로 더 낮은 버전의 배포판에서는 실행되지 않는다.$DESC_VARIANT
CONTROL

echo "/etc/default/$PKG_NAME" > "$DEB_ROOT/DEBIAN/conffiles"

cat > "$DEB_ROOT/DEBIAN/postinst" <<'POSTINST'
#!/bin/sh
set -e

case "$1" in
  configure)
    # 실행 계정을 uid 1000(라즈베리파이 OS 의 기본 사용자)으로 맞춘다.
    # 유닛 파일을 직접 고치지 않고 드롭인으로 덮어써서 패키지 업그레이드에도 살아남게 한다.
    user_name="$(getent passwd 1000 | cut -d: -f1 || true)"
    if [ -n "$user_name" ]; then
      mkdir -p /etc/systemd/system/funeral-player.service.d
      cat > /etc/systemd/system/funeral-player.service.d/10-user.conf <<EOF
[Service]
User=$user_name
Environment=XDG_RUNTIME_DIR=/run/user/1000
EOF
    else
      echo "경고: uid 1000 사용자를 찾지 못했다. funeral-player.service 의 User= 를 직접 지정할 것." >&2
    fi

    # 앱 자체 업데이트(D-P2) 준비 — 내려받기 폴더와 sudoers 허용 한 줄.
    #
    # sudoers 는 **인자 없는 정확한 명령 한 줄**만 허용한다. systemd-run 을 쓰는 이유는
    # apply-update 스크립트 머리말에 있다(서비스 재시작이 sudo 자식을 죽이는 문제).
    # visudo -c 검증에 실패하면 파일을 지운다 — 깨진 sudoers 는 sudo 전체를 잠근다.
    if [ -n "$user_name" ]; then
      mkdir -p /var/lib/funeralv2-player/updates
      chown "$user_name" /var/lib/funeralv2-player/updates
      cat > /etc/sudoers.d/funeralv2-player <<EOF
$user_name ALL=(root) NOPASSWD: /usr/bin/systemd-run --unit=funeralv2-player-update --collect /usr/lib/funeralv2-player/apply-update
EOF
      chmod 440 /etc/sudoers.d/funeralv2-player
      if ! visudo -c -f /etc/sudoers.d/funeralv2-player >/dev/null 2>&1; then
        rm -f /etc/sudoers.d/funeralv2-player
        echo "경고: sudoers 검증 실패 — 앱 자체 업데이트가 비활성화된다." >&2
      fi
    fi

    systemctl daemon-reload >/dev/null 2>&1 || true

    # 디스플레이 매니저가 있으면 데스크톱으로 보고 서비스를 켜지 않는다.
    # 유닛의 ConditionPathExists 는 /etc/X11/default-display-manager 만 보지만
    # greetd 처럼 그 파일을 안 쓰는 것도 있어 여기서는 유닛 이름까지 훑는다.
    dm_present() {
      [ -s /etc/X11/default-display-manager ] && return 0
      for u in display-manager gdm gdm3 lightdm sddm lxdm xdm greetd ly nodm; do
        systemctl is-enabled --quiet "$u.service" 2>/dev/null && return 0
        systemctl is-active  --quiet "$u.service" 2>/dev/null && return 0
      done
      return 1
    }

    if [ ! -e /etc/funeralv2-player/force-kiosk ] && dm_present; then
      systemctl disable --now funeral-player.service >/dev/null 2>&1 || true
      cat >&2 <<'DESKTOP_NOTICE'
알림: 디스플레이 매니저가 있는 데스크톱으로 판단해 funeral-player.service 를 켜지 않았다.
      키오스크 전용 기기가 아니면 그대로 두면 된다. 플레이어를 보려면 그냥 실행한다.
        /opt/funeralv2-player/funeralv2_player
      이 기기를 정말 키오스크로 쓰려면 디스플레이 매니저를 끄거나 강제 파일을 만든다.
        sudo mkdir -p /etc/funeralv2-player && sudo touch /etc/funeralv2-player/force-kiosk
        sudo systemctl enable --now funeral-player.service
DESKTOP_NOTICE
    else
      systemctl enable funeral-player.service >/dev/null 2>&1 || true

      # 업그레이드로 이미 돌고 있던 경우에만 즉시 재시작한다.
      # 신규 설치 때는 tty1 을 갑자기 가로채지 않도록 재부팅(또는 수동 start)을 기다린다.
      if systemctl is-active --quiet funeral-player.service; then
        systemctl restart funeral-player.service >/dev/null 2>&1 || true
      else
        echo "설치 완료. 재부팅하거나 'sudo systemctl start funeral-player.service' 로 시작한다."
      fi
    fi
    ;;
esac

exit 0
POSTINST

cat > "$DEB_ROOT/DEBIAN/prerm" <<'PRERM'
#!/bin/sh
set -e

case "$1" in
  remove|deconfigure)
    systemctl disable --now funeral-player.service >/dev/null 2>&1 || true
    ;;
esac

exit 0
PRERM

cat > "$DEB_ROOT/DEBIAN/postrm" <<'POSTRM'
#!/bin/sh
set -e

case "$1" in
  purge)
    rm -rf /etc/systemd/system/funeral-player.service.d
    rm -f /etc/sudoers.d/funeralv2-player
    rm -rf /var/lib/funeralv2-player
    rm -rf /etc/funeralv2-player
    ;;
esac

systemctl daemon-reload >/dev/null 2>&1 || true
exit 0
POSTRM

chmod 755 "$DEB_ROOT/DEBIAN/postinst" "$DEB_ROOT/DEBIAN/prerm" "$DEB_ROOT/DEBIAN/postrm"

DEB_FILE="$DIST/${PKG_NAME}_${VERSION}_${DISTRO_TAG}_${ARCH}.deb"
dpkg-deb --root-owner-group --build "$DEB_ROOT" "$DEB_FILE" >/dev/null
echo "생성: $DEB_FILE"

# ---------------------------------------------------------------------------
# .tar.gz (deb 를 쓸 수 없는 환경용)
# ---------------------------------------------------------------------------
TAR_NAME="funeralv2_player-${VERSION}-${DISTRO_TAG}-${ARCH}"
TAR_ROOT="$STAGE/$TAR_NAME"
mkdir -p "$TAR_ROOT/bundle" "$TAR_ROOT/systemd" "$TAR_ROOT/bin"

cp -a "$BUNDLE/." "$TAR_ROOT/bundle/"
write_launcher "$TAR_ROOT/bin/funeralv2-player-session"
write_unit     "$TAR_ROOT/systemd/funeral-player.service"
write_defaults "$TAR_ROOT/funeralv2-player.default"

cat > "$TAR_ROOT/README.txt" <<README
funeralv2_player $VERSION ($DISTRO_TAG/$ARCH)

이 빌드는 $DISTRO_TAG 에서 만들었다. Flutter 리눅스 빌드는 빌드한 곳의 glibc 를
요구하므로 **더 낮은 버전의 배포판에서는 실행되지 않는다.**
(trixie 빌드 → Ubuntu 24.04 에서 실행 안 됨. 반대는 된다.)

가능하면 .deb 를 쓸 것. 이 tar.gz 는 의존성 설치와 배치를 직접 해야 한다.

1) 런타임 의존성 설치
   $APT_LINE

2) 배치
   sudo cp -a bundle /opt/funeralv2-player
   sudo install -m 755 bin/funeralv2-player-session /usr/bin/
   sudo install -m 644 systemd/funeral-player.service /lib/systemd/system/
   sudo install -m 644 funeralv2-player.default /etc/default/funeralv2-player

3) 실행 계정 지정 (기본 유닛은 User=quri 로 되어 있다)
   sudo mkdir -p /etc/systemd/system/funeral-player.service.d
   printf '[Service]\nUser=%s\n' "\$(id -un 1000)" | \\
     sudo tee /etc/systemd/system/funeral-player.service.d/10-user.conf

4) 활성화
   sudo systemctl daemon-reload
   sudo systemctl enable --now funeral-player.service

해상도는 /etc/default/funeralv2-player 에서 조정한다.

주의 — 데스크톱 배포판(Ubuntu Desktop 등)
  이 서비스는 tty1 을 가져가 화면을 점유한다(Conflicts=getty@tty1.service).
  GDM 같은 디스플레이 매니저가 이미 화면을 쓰고 있으면 서로 부딪힌다 —
  cage 가 seat0 를 못 잡고 죽기를 반복하며 데스크톱 세션을 계속 비활성으로 밀어낸다.
  그래서 유닛에 조건이 걸려 있어 /etc/X11/default-display-manager 가 있으면 뜨지 않는다.
  키오스크로 쓸 기기라면 서버/최소 설치를 쓰거나 디스플레이 매니저를 끈다.

    sudo systemctl disable --now gdm3    # 또는 lightdm · sddm
    sudo systemctl set-default multi-user.target

  디스플레이 매니저를 그대로 두고 강행하려면(권장하지 않는다):

    sudo mkdir -p /etc/funeralv2-player && sudo touch /etc/funeralv2-player/force-kiosk

  그냥 화면을 한번 보고 싶은 것뿐이라면 서비스 없이 직접 실행한다.

    /opt/funeralv2-player/funeralv2_player
README

TAR_FILE="$DIST/${TAR_NAME}.tar.gz"
tar -czf "$TAR_FILE" -C "$STAGE" "$TAR_NAME"
echo "생성: $TAR_FILE"

ls -lh "$DIST"
