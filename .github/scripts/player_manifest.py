#!/usr/bin/env python3
"""빈소 디스플레이 플레이어의 최신 릴리스를 다운로드 화면이 읽을 조각으로 옮긴다.

    player_manifest.py <gh release view --json 출력> <쓸 파일>

바이너리는 가져오지 않고 **받을 곳(URL)과 크기**만 적는다. 단추가 GitHub
Release 로 바로 간다(저장소가 공개라 익명으로 받힌다).

정본은 이 저장소의 `releases/latest` 다 — 포털의 플레이어 다운로드 화면도
AuthServer 를 거쳐 같은 것을 읽는다. 둘이 다른 판을 보이지 않게 하려는 것이다.

화면 캡처(capture_manifest.py)와 달리 **일부만 있어도 싣는다.** 플레이어는
OS 마다 쓰는 장비가 다르고, 안드로이드 갈래 하나가 깨졌다고 Windows 설치
파일까지 숨길 까닭이 없다. 하나도 못 찾으면 0 이 아닌 값으로 끝내고, 그때
화면은 「준비 중」을 띄운다.
"""

import json
import re
import sys

# 이름 규칙은 .github/workflows/release.yml 이 정한다. 포털 PlayerDownload 화면의
# 짝짓기 규칙과 같다. key 는 화면(Downloads.razor.cs)이 OS 이름을 붙이는 열쇠다 —
# 화면 문구를 여기 두지 않는 것은 그쪽이 언어별 문구를 한 곳(SiteMessages)에 모으기 때문이다.
SPECS = [
    ("windows", r"^funeralv2_player-{v}-windows-x64\.zip$"),
    ("raspberrypi", r"^funeralv2-player_{v}_debian13_arm64\.deb$"),
    ("ubuntu-x64", r"^funeralv2-player_{v}_ubuntu24_amd64\.deb$"),
    ("ubuntu-arm64", r"^funeralv2-player_{v}_ubuntu24_arm64\.deb$"),
    # bookworm arm64 보드용 짝. 규칙이 앵커로 묶여 있어 둘이 섞이지 않는다 —
    # 섞이면 1GB 보드가 영상판을 받아 영상이 끊기거나, 그 반대가 된다.
    # 라즈베리파이 규칙은 debian13 이라 여기에도 안 걸린다.
    ("lowend-arm64-video", r"^funeralv2-player_{v}_debian12_arm64\.deb$"),
    ("lowend-arm64", r"^funeralv2-player_{v}_debian12-novideo_arm64\.deb$"),
    ("android", r"^funeralv2_player-{v}-android-[a-z]+signed\.apk$"),
]


def build(release):
    tag = (release.get("tagName") or "").strip()
    if not tag:
        raise SystemExit("릴리스에 태그가 없습니다.")
    version = tag[1:] if tag.startswith("v") else tag
    date = release.get("publishedAt") or release.get("createdAt") or ""

    assets = []
    for a in release.get("assets") or []:
        url = a.get("url") or a.get("browserDownloadUrl")
        if a.get("name") and url:
            assets.append((a["name"], url, int(a.get("size") or 0)))

    items = []
    missing = []
    for key, pattern in SPECS:
        rx = re.compile(pattern.format(v=re.escape(version)))
        hit = next((x for x in assets if rx.match(x[0]) and x[2] > 0), None)
        if hit is None:
            missing.append(key)
            continue
        name, url, size = hit
        items.append({"key": key, "fileName": name, "url": url, "size": size})

    if not items:
        raise SystemExit(f"{tag} 에 플레이어 설치 파일이 하나도 없습니다.")
    if missing:
        print(f"::warning::{tag} 에 없는 갈래: {', '.join(missing)} — 있는 것만 싣는다.")

    return {
        "version": version,
        "date": date,
        "releaseUrl": release.get("url") or "",
        "assets": items,
    }


def main():
    if len(sys.argv) != 3:
        raise SystemExit(__doc__)
    with open(sys.argv[1], encoding="utf-8") as f:
        release = json.load(f)
    manifest = build(release)
    with open(sys.argv[2], "w", encoding="utf-8") as f:
        json.dump(manifest, f, ensure_ascii=False, indent=2)
        f.write("\n")
    print(f"플레이어 v{manifest['version']} 자산 {len(manifest['assets'])}개를 적었습니다.")


if __name__ == "__main__":
    main()
