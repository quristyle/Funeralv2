#!/bin/sh
# quriCapture(화면 캡처) 설치·삭제 — 소개 사이트 /capture.sh 가 내준다.
#
#   curl -fsSL jsini.co.kr/capture.sh | sh                .deb (sudo 가 있으면) · 없으면 홈에만(tar.gz)
#   curl -fsSL jsini.co.kr/capture.sh | sh -s tar         sudo 없이 홈에만
#   curl -fsSL jsini.co.kr/capture.sh | sh -s uninstall   .deb · 홈 설치 모두 지운다
#
# 받을 파일은 사이트의 /downloads/capture.manifest.json(자료실 화면이 읽는 그 조각)에서 고른다 — 판이 바뀌어도 이 스크립트는 그대로다.
# 넣는 곳과 지울 것의 정본은 quriCaptures 저장소의 README(tar.gz 안)와 deb 의 prerm 이다.
set -eu

SITE='__SITE__'
DEB_PKG=quricapture

kind=
uninstall=
for a in "$@"; do
  case "$a" in
    deb|tar) kind=$a ;;
    uninstall|remove) uninstall=1 ;;
    -h|--help|help) echo "옵션: deb · tar(sudo 없이 홈에만) · uninstall(삭제)"; exit 0 ;;
    *) echo "알 수 없는 옵션: $a (deb · tar · uninstall)" >&2; exit 2 ;;
  esac
done

say() { printf '\033[1m==> %s\033[0m\n' "$*"; }
die() { printf '중단: %s\n' "$*" >&2; exit 1; }

SUDO=
if [ "$(id -u)" -ne 0 ]; then
  command -v sudo >/dev/null 2>&1 && SUDO=sudo
fi

BIN_DIR="$HOME/.local/bin"

# ── 삭제 ───────────────────────────────────────────────
if [ -n "$uninstall" ]; then
  # 그냥 죽이면 데스크톱에서 빼앗아 온 단축키가 사라진 채 남는다 — --quit 은 돌려준 뒤 나간다.
  for exe in "$BIN_DIR/quriCapture" /usr/bin/quriCapture; do
    [ -x "$exe" ] && "$exe" --quit >/dev/null 2>&1 || true
  done
  found=
  if dpkg -s "$DEB_PKG" >/dev/null 2>&1; then
    say "apt-get remove $DEB_PKG"
    [ "$(id -u)" -eq 0 ] || [ -n "$SUDO" ] || die "패키지를 지우려면 sudo 가 필요합니다."
    $SUDO apt-get remove -y "$DEB_PKG"
    found=1
  fi
  for f in "$BIN_DIR/quriCapture" "$BIN_DIR/quriEditor" "$BIN_DIR/quriWatchdog" "$BIN_DIR/qc-capture-test" \
           "$HOME/.local/share/applications/quriCapture.desktop" \
           "${XDG_CONFIG_HOME:-$HOME/.config}/autostart/quriCapture.desktop"; do
    if [ -e "$f" ]; then
      say "지우기: $f"
      rm -f "$f"
      found=1
    fi
  done
  rm -f "$HOME"/.local/share/icons/hicolor/*/apps/quriCapture.png 2>/dev/null || true
  [ -n "$found" ] || die "이 장비에 설치된 quriCapture 가 없습니다."
  say "삭제 완료"
  echo "설정(~/.config/quriCapture)과 캡처한 그림(~/Pictures/quriCapture)은 남겨 두었습니다."
  exit 0
fi

# ── 설치 ───────────────────────────────────────────────
[ "$(uname -m)" = x86_64 ] || die "x86_64 장비만 지원합니다(지금: $(uname -m))."

if [ -z "$kind" ]; then
  if command -v apt-get >/dev/null 2>&1 && { [ "$(id -u)" -eq 0 ] || [ -n "$SUDO" ]; }; then
    kind=deb
  else
    kind=tar
  fi
fi

tmp=$(mktemp -d)
trap 'rm -rf "$tmp"' EXIT INT TERM

get() { # get <주소> <저장할 파일>
  if command -v curl >/dev/null 2>&1; then
    curl -fSL --retry 2 -o "$2" "$1"
  elif command -v wget >/dev/null 2>&1; then
    wget -O "$2" "$1"
  else
    die "curl 이나 wget 이 필요합니다."
  fi
}

get "$SITE/downloads/capture.manifest.json" "$tmp/manifest.json" >/dev/null 2>&1 || die "내려받을 목록을 읽지 못했습니다: $SITE/downloads/capture.manifest.json"
case "$kind" in
  deb) pattern='_amd64\.deb' ;;
  tar) pattern='\.tar\.gz' ;;
esac
url=$(grep -o '"url": *"[^"]*"' "$tmp/manifest.json" | sed 's/.*"\(http[^"]*\)"$/\1/' | grep "$pattern\$" | head -n 1)
[ -n "$url" ] || die "목록에 $kind 파일이 없습니다."

say "내려받기: $url"
if [ "$kind" = deb ]; then
  get "$url" "$tmp/quricapture.deb"
  say "apt-get install"
  $SUDO apt-get install -y "$tmp/quricapture.deb"
  say "설치 완료 — 'quriCapture' 로 실행하거나 앱 목록에서 엽니다."
else
  get "$url" "$tmp/quricapture.tar.gz"
  tar -xzf "$tmp/quricapture.tar.gz" -C "$tmp"
  dir=$(find "$tmp" -mindepth 2 -maxdepth 2 -name install.sh -print | head -n 1)
  [ -n "$dir" ] || die "꾸러미 안에 install.sh 가 없습니다."
  bash "$dir"
fi
echo "지우려면: curl -fsSL $(echo "$SITE" | sed 's#^https\{0,1\}://##')/capture.sh | sh -s uninstall"
