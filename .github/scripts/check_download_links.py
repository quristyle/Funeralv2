#!/usr/bin/env python3
"""배포한 사이트에 설치 파일 링크가 제대로 걸렸는지 본다.

    check_download_links.py <조각.manifest.json> <받아 둔 /ko/downloads HTML> <이름> <자산 수>

조각에 적힌 주소가 **화면에 실제로 박혀 나오는지**만 확인한다. 파일 자체는
우리가 들고 있지 않고 GitHub Release 를 가리키므로, 우리가 보장할 수 있는
것은 거기까지다.

GitHub 에 닿는지는 여기서 보지 않는다. 운영 서버에서 github.com 이 막혀
있어도 사용자 브라우저에서는 열린다 — 그것으로 배포를 실패시키면 안 된다.
(부르는 쪽이 따로 HEAD 를 찔러 보고 경고만 남긴다.)

전에는 `check_capture_links.py` 라는 이름으로 화면 캡처만 봤고, 「자산이
셋」과 「캡처」라는 글자가 안에 박혀 있었다. 화면 녹화(QuriRecord)가 같은
모양의 조각을 들고 오면서 **이름과 자산 수를 밖에서 받도록** 바꿨다.
플레이어처럼 워크플로 안에 파이썬을 또 적는 길도 있었지만, 캡처와 녹화는
조각 모양이 글자 하나까지 같아서 같은 코드를 두 번 두는 꼴이 된다. 대신
파일 이름이 캡처 전용인 채로 녹화를 보게 두지 않으려고 이름도 함께 바꿨다
— 「캡처 검사기가 녹화를 본다」는 쪽이 더 오래 사람을 속인다.
"""

import html as htmllib
import json
import sys


def main():
    if len(sys.argv) != 5:
        raise SystemExit(__doc__)

    manifest, page_file, label, expected = sys.argv[1:5]
    expected = int(expected)

    with open(manifest, encoding="utf-8") as f:
        items = json.load(f)
    with open(page_file, encoding="utf-8") as f:
        page = f.read()

    if len(items) != expected:
        raise SystemExit(f"{label} 조각에 자산이 {expected}개가 아니다: {len(items)}개")

    # 렌더된 HTML 은 & 를 &amp; 로 바꿔 둔다. 풀어서 본다.
    unescaped = htmllib.unescape(page)

    missing = [i for i in items if i["url"] not in unescaped]
    for i in items:
        mark = "없음" if i in missing else "걸림"
        print(f"  {mark}  {i['fileName']}")
    if missing:
        raise SystemExit(f"{len(missing)}개가 화면에 없다.")

    print(f"{label} v{items[0]['version']} 자산 {len(items)}개가 모두 화면에 걸렸다.")


if __name__ == "__main__":
    main()
