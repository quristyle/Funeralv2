#!/usr/bin/env python3
"""QuriLandChat 의 최신 릴리스를 다운로드 화면이 읽을 조각으로 옮긴다.

    landchat_manifest.py <gh release view --json 출력> <쓸 파일>
"""

import json
import sys

SPECS = [
    {
        "key": "qurilandchat-win",
        "name": "QuriLandChat-{v}-windows-x64.exe",
        "title": "QuriLandChat (Windows 설치본)",
        "titleEn": "QuriLandChat for Windows (installer)",
        "desc": "Windows 10/11 x64. 내려받아 실행하면 설치됩니다.",
        "descEn": "Windows 10/11 x64. Download and run it to install.",
    },
    {
        "key": "qurilandchat-win-zip",
        "name": "QuriLandChat-{v}-windows-x64.zip",
        "title": "QuriLandChat (Windows 무설치)",
        "titleEn": "QuriLandChat for Windows (portable)",
        "desc": "압축을 풀고 landchat.exe 를 실행합니다. 설치가 막힌 PC 에서 씁니다.",
        "descEn": "Unzip and run landchat.exe. For PCs where installing is blocked.",
    },
    {
        "key": "qurilandchat-linux",
        "name": "QuriLandChat-{v}-linux-x64.tar.gz",
        "title": "QuriLandChat (Linux x64)",
        "titleEn": "QuriLandChat for Linux (x64)",
        "desc": "Ubuntu 등 x64. 압축을 풀고 landchat 을 실행합니다.",
        "descEn": "Ubuntu and other x64 Linux. Extract and run landchat.",
    },
]

CATEGORY = "로컬 메신저"
CATEGORY_EN = "LAN messenger"


def build(release):
    tag = (release.get("tagName") or "").strip()
    if not tag:
        raise SystemExit("릴리스에 태그가 없습니다.")
    version = tag[1:] if tag.startswith("v") else tag
    date = release.get("publishedAt") or release.get("createdAt") or ""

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
