#!/usr/bin/env bash
#
# 영상 없는 경량 플레이어를 빌드하고 .deb / .tar.gz 까지 만든다.
#
#   사용법: bash packaging/build_novideo.sh <버전>
#   예:     bash packaging/build_novideo.sh 1.0.7
#
# 대상: X96 Mini(Amlogic S905W · 1GB RAM · 8GB eMMC · Armbian bookworm arm64) 같은
#       소프트웨어 디코딩으로 영상을 돌릴 수 없는 장비. 역할은 FUNERAL_PORTRAIT ·
#       ROOM_GUIDE 처럼 이미지와 글자만 쓰는 것.
#
# **반드시 대상과 같은 배포판·아키텍처에서 돌린다.** Flutter 리눅스 빌드는
# 빌드한 곳의 glibc 를 그대로 요구한다.
#
#
# ── 이 스크립트가 끊는 세 겹 ─────────────────────────────────
#
#   1) Dart    : 엔트리포인트를 lib/main_novideo.dart 로 바꾼다.
#                그 길에서는 package:media_kit 에 한 번도 닿지 않는다.
#   2) 네이티브: pubspec.yaml 의 `# >>> media-engine` 구간을 지운 채 빌드한다.
#                플러그인 등록 코드(generated_plugin_registrant.cc)는 엔트리포인트가
#                아니라 **pubspec 에서 생성**되므로, 이것을 안 하면 Dart 쪽에서
#                아무도 안 써도 libmpv 가 링크된다.
#   3) .deb    : PLAYER_NO_VIDEO=1 로 build_deb.sh 가 Depends 에서 libmpv 를 뺀다.
#
# 글꼴도 함께 줄인다 — 조선일보 글꼴 3종이 36MB 라 1GB/8GB 장비에서 크다.
# 자세한 근거는 docs/player-novideo-build.md.
#
set -euo pipefail

VERSION="${1:?사용법: bash packaging/build_novideo.sh <버전>}"
BUILD_NUMBER="${PLAYER_BUILD_NUMBER:-}"

ROOT="$(cd "$(dirname "$0")/.." && pwd)"
APP_DIR="$ROOT/funeralv2_player"
PUBSPEC="$APP_DIR/pubspec.yaml"
BACKUP="$APP_DIR/pubspec.yaml.novideo-backup"
LOCK_BACKUP="$APP_DIR/pubspec.lock.novideo-backup"

if [ -e "$BACKUP" ]; then
  echo "오류: $BACKUP 가 남아 있다. 지난 빌드가 중간에 죽었을 수 있다." >&2
  echo "      내용을 확인하고 pubspec.yaml 로 되돌린 뒤 다시 실행할 것." >&2
  exit 1
fi

# 표식 사이를 지운다. 되돌리기는 trap 이 맡는다 — 중간에 죽어도 pubspec 은 돌아온다.
# pubspec.lock 도 함께 되돌린다 — pub get 이 다시 풀면서 잠금이 흔들려
# 저장소에 엉뚱한 변경이 남는다.
restore_pubspec() {
  if [ -e "$BACKUP" ]; then
    mv -f "$BACKUP" "$PUBSPEC"
    if [ -e "$LOCK_BACKUP" ]; then mv -f "$LOCK_BACKUP" "$APP_DIR/pubspec.lock"; fi
    ( cd "$APP_DIR" && flutter pub get >/dev/null 2>&1 ) || true
    echo "pubspec.yaml 복구 완료"
  fi
}
trap restore_pubspec EXIT

cp -p "$PUBSPEC" "$BACKUP"
if [ -e "$APP_DIR/pubspec.lock" ]; then cp -p "$APP_DIR/pubspec.lock" "$LOCK_BACKUP"; fi

strip_block() {
  # $1: 표식 이름. `# >>> 이름` 부터 `# <<< 이름` 까지(양 끝 포함) 지운다.
  local name="$1"
  if ! grep -q "# >>> $name" "$PUBSPEC"; then
    echo "오류: pubspec.yaml 에 '# >>> $name' 표식이 없다." >&2
    exit 1
  fi
  sed -i "/# >>> $name/,/# <<< $name/d" "$PUBSPEC"
}

strip_block 'media-engine'
strip_block 'chosun-fonts'
echo "pubspec.yaml 에서 media_kit 와 조선 글꼴을 걷어냈다."

cd "$APP_DIR"

flutter config --enable-linux-desktop
flutter pub get

BUILD_ARGS=(
  --release
  -t lib/main_novideo.dart
  --dart-define=PLAYER_NO_VIDEO=1
  --dart-define=PLAYER_LITE_FONTS=1
  --tree-shake-icons
  --split-debug-info=build/symbols-novideo
  --build-name="$VERSION"
)
if [ -n "$BUILD_NUMBER" ]; then
  BUILD_ARGS+=(--build-number="$BUILD_NUMBER")
fi

flutter build linux "${BUILD_ARGS[@]}"

# ── libmpv 가 정말 빠졌는지 확인 ────────────────────────────
#
# 이 갈래의 존재 이유가 그것이라, 조용히 들어 있으면 만든 의미가 없다.
# 빌드 산출물 전체를 훑는다(실행 파일 · 번들 so · 플러그인 so).
ARCH="${PLAYER_DEB_ARCH:-$(dpkg --print-architecture)}"
case "$ARCH" in
  amd64) FLUTTER_ARCH='x64' ;;
  *)     FLUTTER_ARCH="$ARCH" ;;
esac
BUNDLE="$APP_DIR/build/linux/$FLUTTER_ARCH/release/bundle"

# 파이프로 받지 않는다 — `set -o pipefail` 아래에서 grep 이 먼저 끝나면 앞 명령이
# SIGPIPE 로 죽어 **찾았는데도 못 찾은 것처럼** 보인다.
mpv_files="$(find "$BUNDLE" -name '*mpv*' || true)"
if [ -n "$mpv_files" ]; then
  echo "오류: 산출물에 libmpv 가 남아 있다." >&2
  echo "$mpv_files" >&2
  exit 1
fi
if command -v ldd >/dev/null 2>&1; then
  linked="$(ldd "$BUNDLE/funeralv2_player" 2>/dev/null || true)"
  case "$linked" in
    *libmpv*)
      echo "오류: 실행 파일이 아직 libmpv 를 링크한다." >&2
      echo "$linked" | grep 'libmpv' >&2 || true
      exit 1
      ;;
  esac
fi
echo "확인: 산출물에 libmpv 가 없다."

cd "$ROOT"
PLAYER_NO_VIDEO=1 bash packaging/build_deb.sh "$VERSION"
