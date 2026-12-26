#!/bin/sh
# QuriRecord(화면 녹화) 설치·삭제 — 소개 사이트 /record.sh 가 내준다.
#
#   curl -fsSL jsini.co.kr/record.sh | sh                AppImage 를 홈(~/.local)에 넣고 앱 목록에 올린 뒤 바로 띄운다 — sudo 가 필요 없다
#   curl -fsSL jsini.co.kr/record.sh | sh -s norun       띄우지는 않는다
#   curl -fsSL jsini.co.kr/record.sh | sh -s uninstall   그것을 지운다
#
# 받을 파일은 사이트의 /downloads/qurirecord.manifest.json(자료실 화면이 읽는 그 조각)에서 고른다.
set -eu

SITE='__SITE__'

uninstall=
norun=
for a in "$@"; do
  case "$a" in
    uninstall|remove) uninstall=1 ;;
    norun|no-run|--no-run) norun=1 ;;
    -h|--help|help) echo "옵션: uninstall(삭제) · norun(설치만 하고 띄우지 않는다)"; exit 0 ;;
    *) echo "알 수 없는 옵션: $a (uninstall, norun)" >&2; exit 2 ;;
  esac
done

say() { printf '\033[1m==> %s\033[0m\n' "$*"; }
die() { printf '중단: %s\n' "$*" >&2; exit 1; }

APP="$HOME/.local/bin/QuriRecord.AppImage"
DESKTOP="$HOME/.local/share/applications/qurirecord.desktop"
ICON="$HOME/.local/share/icons/qurirecord.png"

# AppImage 는 FUSE 2 로 자신을 마운트한다. 우분투 22.04 부터는 기본으로 없다(판에 따라 없어도 뜨므로, 못 떴을 때만 알린다).
fuse_hint() {
  if command -v ldconfig >/dev/null 2>&1 && ! ldconfig -p 2>/dev/null | grep -q 'libfuse\.so\.2'; then
    echo "⚠ libfuse2 가 없습니다. 실행이 안 되면: sudo apt install libfuse2t64  (22.04 는 libfuse2)"
  fi
}

stop_running() {
  if command -v pkill >/dev/null 2>&1 && pkill -f "$APP" 2>/dev/null; then
    sleep 1
  fi
}

# ── 삭제 ───────────────────────────────────────────────
if [ -n "$uninstall" ]; then
  stop_running
  found=
  for f in "$APP" "$DESKTOP" "$ICON"; do
    if [ -e "$f" ]; then
      say "지우기: $f"
      rm -f "$f"
      found=1
    fi
  done
  [ -n "$found" ] || die "이 장비에 이 스크립트로 설치한 QuriRecord 가 없습니다(내려받아 둔 AppImage 는 그 파일만 지우면 됩니다)."
  command -v update-desktop-database >/dev/null 2>&1 &&
    update-desktop-database "$HOME/.local/share/applications" >/dev/null 2>&1 || true
  say "삭제 완료"
  echo "설정과 녹화본(~/.config/QuriRecord 등)은 남겨 두었습니다."
  exit 0
fi

# ── 설치 ───────────────────────────────────────────────
[ "$(uname -m)" = x86_64 ] || die "x86_64 장비만 지원합니다(지금: $(uname -m))."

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

get "$SITE/downloads/qurirecord.manifest.json" "$tmp/manifest.json" >/dev/null 2>&1 || die "내려받을 목록을 읽지 못했습니다: $SITE/downloads/qurirecord.manifest.json"
url=$(grep -o '"url": *"[^"]*"' "$tmp/manifest.json" | sed 's/.*"\(http[^"]*\)"$/\1/' | grep '\.AppImage$' | head -n 1)
[ -n "$url" ] || die "목록에 AppImage 가 없습니다."

say "내려받기: $url"
get "$url" "$tmp/QuriRecord.AppImage"
chmod +x "$tmp/QuriRecord.AppImage"
stop_running
mkdir -p "$(dirname "$APP")" "$(dirname "$DESKTOP")"
mv -f "$tmp/QuriRecord.AppImage" "$APP"
say "넣은 곳: $APP"

# 아이콘은 AppImage 안의 .DirIcon 이다 — 실제 그림을 가리키는 링크라 그 대상을 한 번 더 꺼낸다. 못 꺼내도 앱 목록에 기본 그림으로 선다.
icon=
if (cd "$tmp" && "$APP" --appimage-extract .DirIcon) >/dev/null 2>&1; then
  link=$(readlink "$tmp/squashfs-root/.DirIcon" 2>/dev/null || true)
  [ -n "$link" ] && (cd "$tmp" && "$APP" --appimage-extract "$link") >/dev/null 2>&1 || true
  if [ -s "$tmp/squashfs-root/.DirIcon" ]; then
    mkdir -p "$(dirname "$ICON")"
    cp -fL "$tmp/squashfs-root/.DirIcon" "$ICON" 2>/dev/null && icon=$ICON
  fi
fi

cat > "$DESKTOP" <<DESK
[Desktop Entry]
Type=Application
Name=QuriRecord
Comment=Screen recording
Exec="$APP" %U
Icon=${icon:-qurirecord}
Terminal=false
Categories=AudioVideo;
DESK
command -v update-desktop-database >/dev/null 2>&1 &&
  update-desktop-database "$HOME/.local/share/applications" >/dev/null 2>&1 || true
say "앱 목록에 올렸습니다: $DESKTOP"

say "설치 완료"

# 설치한 자리에서 바로 띄운다. curl | sh 로 들어와 stdin 이 파이프이고 터미널은 이 스크립트가 끝나기를
# 기다리므로, 세션에서 끊고(setsid) 입출력을 돌려놓지 않으면 터미널이 앱과 함께 묶인다.
alive() {
  if command -v pgrep >/dev/null 2>&1; then
    pgrep -f "$APP" >/dev/null 2>&1
  else
    ps -eo args 2>/dev/null | grep -F "$APP" | grep -qv grep
  fi
}

if [ -n "$norun" ]; then
  echo "띄우지 않았습니다 — 앱 목록의 QuriRecord 나 $APP 로 엽니다."
  fuse_hint
elif [ -z "${DISPLAY:-}" ] && [ -z "${WAYLAND_DISPLAY:-}" ]; then
  echo "화면이 없는 자리(SSH 등)라 띄우지 않았습니다 — 화면 앞에서: $APP"
  fuse_hint
else
  say "실행"
  if command -v setsid >/dev/null 2>&1; then
    setsid "$APP" </dev/null >/dev/null 2>&1 &
  else
    nohup "$APP" </dev/null >/dev/null 2>&1 &
  fi
  sleep 3
  if alive; then
    echo "QuriRecord 가 떴습니다 — 다음부터는 앱 목록에서 엽니다."
  else
    echo "⚠ 바로 뜨지 않았습니다. 까닭을 보려면 터미널에서: $APP"
    fuse_hint
  fi
fi

echo "지우려면: curl -fsSL $(echo "$SITE" | sed 's#^https\{0,1\}://##')/record.sh | sh -s uninstall"
