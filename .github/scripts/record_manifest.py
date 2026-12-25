#!/usr/bin/env python3
"""QuriRecord 의 최신 릴리스를 다운로드 화면이 읽을 조각으로 옮긴다.

    record_manifest.py <gh release view --json 출력> <쓸 파일>

화면 캡처(capture_manifest.py)와 같은 길이다. `gh` 가 준 자산 목록에서
**받을 곳(URL)과 크기**만 뽑고 바이너리는 가져오지 않는다 — 다운로드 단추가
GitHub 로 바로 간다. 녹화본 인코더를 품고 있어 설치본 하나가 100MB 를 넘고,
이미지에 구우면 녹화와 상관없는 사이트 배포에도 그 레이어가 매번 올라간다.

세 자산이 **모두 있어야 성공한다.** 하나라도 빠지면 0 이 아닌 값으로 끝내고,
부르는 쪽이 녹화 항목 없이 넘어간다. 「Windows 설치본은 있는데 Linux 는
없는」 어중간한 목록을 자료실에 내놓지 않으려는 것이다 — 자기 OS 가 빠진
사람은 「아직 안 나왔다」로 읽지만, 실제로는 그 빌드만 깨진 것이라 그대로
묻힌다.

릴리스에는 GPL 의무로 함께 올리는 `QuriRecord-<ver>-ffmpeg-sources-*.zip`
도 들어 있다. 그것은 받는 물건이 아니라 소스 공개용이라 **여기서 싣지
않는다** — 아래 SPECS 에 적힌 셋만 본다.

이 규칙을 셸이 아니라 파이썬에 둔 이유는 capture_manifest.py 와 같다.
셸로 쓰면 JSON 을 만들면서 따옴표와 줄바꿈을 직접 맞춰야 하고 거기서
깨지기 쉽다. 여기서는 json.dump 가 맡는다.
"""

import json
import sys

# 파일 이름 규칙은 저쪽 저장소(quristyle/QuriRecord 의 릴리스 워크플로)가 정한다.
# 여기서도 한 번 적는 것은 **어느 자산이 어느 설명에 붙는지** 가려야 하기
# 때문이다. 이름이 바뀌면 이 표가 안 맞아 녹화 항목이 통째로 빠진다 —
# 조용히 틀린 파일을 가리키는 것보다 낫다.
SPECS = [
    {
        "key": "qurirecord-win",
        "name": "QuriRecord-{v}-windows-x64.exe",
        "title": "QuriRecord (Windows 설치본)",
        "titleEn": "QuriRecord for Windows (installer)",
        "desc": "Windows 10/11 x64. 내려받아 실행하면 설치됩니다.",
        "descEn": "Windows 10/11 x64. Download and run it to install.",
    },
    {
        "key": "qurirecord-win-zip",
        "name": "QuriRecord-{v}-windows-x64.zip",
        "title": "QuriRecord (Windows 무설치)",
        "titleEn": "QuriRecord for Windows (portable)",
        "desc": "압축을 풀고 QuriRecord.exe 를 실행합니다. 설치가 막힌 PC 에서 씁니다.",
        "descEn": "Unzip and run QuriRecord.exe. For PCs where installing is blocked.",
    },
    {
        "key": "qurirecord-linux",
        "name": "QuriRecord-{v}-linux-x64.AppImage",
        "title": "QuriRecord (Linux AppImage)",
        "titleEn": "QuriRecord for Linux (AppImage)",
        "desc": "Ubuntu 등 x64. 실행 권한을 주고(chmod +x) 바로 실행합니다.",
        "descEn": "Ubuntu and other x64 Linux. Make it executable (chmod +x) and run it.",
    },
]

CATEGORY = "화면 녹화"
CATEGORY_EN = "Screen recording"


def build(release):
    tag = (release.get("tagName") or "").strip()
    if not tag:
        raise SystemExit("릴리스에 태그가 없습니다.")
    version = tag[1:] if tag.startswith("v") else tag
    # 다운로드 화면의 생성일. 초안으로 남아 있던 릴리스는 게시일이 비어 있다.
    date = release.get("publishedAt") or release.get("createdAt") or ""

    # 이름 → (받을 곳, 크기)
    assets = {}
    for a in release.get("assets") or []:
        url = a.get("url") or a.get("browserDownloadUrl")
        if a.get("name") and url:
            assets[a["name"]] = (url, int(a.get("size") or 0))

    items = []
    for spec in SPECS:
        name = spec["name"].format(v=version)
        if name not in assets:
            raise SystemExit(f"{tag} 에 {name} 이(가) 없습니다.")
        url, size = assets[name]
        if size <= 0:
            raise SystemExit(f"{name} 의 크기가 0 입니다.")
        items.append(
            {
                "key": spec["key"],
                "version": version,
                "url": url,
                "fileName": name,
                "size": size,
                "date": date,
                "category": CATEGORY,
                "categoryEn": CATEGORY_EN,
                "title": spec["title"],
                "titleEn": spec["titleEn"],
                "desc": spec["desc"],
                "descEn": spec["descEn"],
            }
        )
    return items


def main():
    if len(sys.argv) != 3:
        raise SystemExit(__doc__)
    with open(sys.argv[1], encoding="utf-8") as f:
        release = json.load(f)
    items = build(release)
    with open(sys.argv[2], "w", encoding="utf-8") as f:
        json.dump(items, f, ensure_ascii=False, indent=2)
        f.write("\n")
    print(f"{len(items)} 개 자산을 적었습니다 (v{items[0]['version']}).")


if __name__ == "__main__":
    main()
