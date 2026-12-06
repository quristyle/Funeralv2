#!/usr/bin/env python3
"""quriCaptures 의 최신 릴리스를 다운로드 화면이 읽을 조각으로 옮긴다.

    capture_manifest.py <gh release view --json 출력> <쓸 파일>

`gh` 가 준 자산 목록에서 **받을 곳(URL)과 크기**만 뽑는다. 바이너리는
가져오지 않는다 — 다운로드 단추가 GitHub 로 바로 간다.

세 자산이 다 있어야 성공한다. 하나라도 빠지면 0 이 아닌 값으로 끝내고,
부르는 쪽이 캡처 항목 없이 넘어간다. 「Windows 는 있는데 Ubuntu 는 없는」
어중간한 목록을 내놓지 않으려는 것이다.

이 규칙을 셸이 아니라 파이썬에 둔 이유는, 셸로 쓰면 JSON 을 만들면서
따옴표와 줄바꿈을 직접 맞춰야 하고 거기서 깨지기 쉬워서다. 여기서는
json.dump 가 맡는다.
"""

import json
import sys

# 파일 이름 규칙은 저쪽 저장소(.github/workflows/release.yml)가 정한다.
# 여기서도 한 번 적는 것은 **어느 자산이 어느 설명에 붙는지** 가려야 하기
# 때문이다. 이름이 바뀌면 이 표가 안 맞아 캡처 항목이 통째로 빠진다 —
# 조용히 틀린 파일을 가리키는 것보다 낫다.
SPECS = [
    {
        "key": "quricapture-win",
        "name": "quriCapture-{v}-windows-x64.zip",
        "title": "quriCapture (Windows)",
        "titleEn": "quriCapture for Windows",
        "desc": "Windows 10/11 x64. 압축을 풀고 quriCapture.exe 를 실행합니다.",
        "descEn": "Windows 10/11 x64. Unzip and run quriCapture.exe.",
    },
    {
        "key": "quricapture-deb",
        "name": "quricapture_{v}_ubuntu24_amd64.deb",
        "title": "quriCapture (Ubuntu .deb)",
        "titleEn": "quriCapture for Ubuntu (.deb)",
        "desc": "Ubuntu 24.04 x64. sudo apt install ./내려받은파일.deb",
        "descEn": "Ubuntu 24.04 x64. sudo apt install ./the-downloaded.deb",
    },
    {
        "key": "quricapture-tgz",
        "name": "quriCapture-{v}-ubuntu24-amd64.tar.gz",
        "title": "quriCapture (Ubuntu tar.gz)",
        "titleEn": "quriCapture for Ubuntu (tar.gz)",
        "desc": "sudo 없이 홈에만 넣습니다. 풀고 ./install.sh 를 실행합니다.",
        "descEn": "Installs into your home without sudo. Unpack and run ./install.sh.",
    },
]

CATEGORY = "화면 캡처"
CATEGORY_EN = "Screen capture"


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
