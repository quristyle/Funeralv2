#!/usr/bin/env sh
#
# 소개 사이트 자료실(:5556)을 로컬에서 운영과 같은 모습으로 보기 위한 조각 내려받기.
#
# wwwroot/downloads 는 CI 가 배포할 때 채우는 자리라 저장소에 없다(.gitignore).
# 그래서 개발 장비의 자료실은 탭이 「빈소 디스플레이」 하나뿐이다 — 그 탭만 조각이
# 없어도 서기 때문이고(릴리스가 없으면 「준비 중」), 나머지 탭은 조각이 들고 온다.
#
# 받는 것은 조각(JSON)뿐이고 설치 파일은 받지 않는다. 조각에 적힌 주소가 GitHub
# Release 를 가리키므로 목록도 단추도 그대로 선다.
#
#   ./scripts/site-downloads-dev.sh              운영(jsini.co.kr)에서 받는다
#   ./scripts/site-downloads-dev.sh http://...   다른 곳에서 받는다
#
set -eu

host=${1:-https://jsini.co.kr}
root=$(CDPATH= cd -- "$(dirname -- "$0")/.." && pwd)
dir=$root/web/src/Site/JSini.PublicSite/wwwroot/downloads

mkdir -p "$dir"
echo "조각을 받습니다: $host → $dir"

for name in capture qurirecord qurilandchat player; do
    if curl -fsSL "$host/downloads/$name.manifest.json" -o "$dir/$name.manifest.json"; then
        echo "  ✓ $name.manifest.json"
    else
        echo "  · $name.manifest.json — 없습니다(건너뜁니다)"
    fi
done

# 안드로이드 앱만 아직 옛 방식이다 — 판 한 줄(android-app-version.txt)과 그 판의 APK 다.
# 그 APK 는 우리 wwwroot 에 실제로 있어야 목록에 서므로, 로컬에서는 조각으로 바꿔
# 운영 주소를 가리킨다. 3MB 를 받지 않고도 탭이 서고, 단추는 운영 파일을 받는다.
version=$(curl -fsSL "$host/downloads/android-app-version.txt" 2>/dev/null | tr -d ' \r\n' || true)

if [ -n "$version" ]; then
    size=$(curl -fsSLI "$host/downloads/jsini-portal-$version.apk" 2>/dev/null \
        | awk 'tolower($1) == "content-length:" { gsub(/\r/, "", $2); print $2 }' | tail -1)

    cat > "$dir/android-app.manifest.json" <<JSON
[
  {
    "key": "android-app",
    "version": "$version",
    "url": "$host/downloads/jsini-portal-$version.apk",
    "fileName": "jsini-portal-$version.apk",
    "size": ${size:-0},
    "category": "안드로이드 앱",
    "categoryEn": "Android app",
    "title": "JSini 포털 안드로이드 앱",
    "titleEn": "JSini Portal for Android",
    "desc": "JSini 업무 포털을 앱으로 엽니다. main 배포 때 최신 설치 파일로 갱신됩니다.",
    "descEn": "Opens the JSini portal as an app. Refreshed on every main deploy."
  }
]
JSON
    echo "  ✓ android-app.manifest.json (v$version)"
else
    echo "  · 안드로이드 판을 읽지 못했습니다(건너뜁니다)"
fi

echo
echo "다 받았습니다. 사이트를 띄우고 보십시오:"
echo "  ./backend_run_ubuntu.sh web   →   http://localhost:5556/ko/downloads"
