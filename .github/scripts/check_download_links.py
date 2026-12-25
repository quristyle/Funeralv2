#!/usr/bin/env python3
"""배포한 사이트에 화면 캡처 설치 파일 링크가 제대로 걸렸는지 본다.

    check_capture_links.py <capture.manifest.json> <받아 둔 /ko/downloads HTML>

조각에 적힌 주소가 **화면에 실제로 박혀 나오는지**만 확인한다. 파일 자체는
우리가 들고 있지 않고 GitHub Release 를 가리키므로, 우리가 보장할 수 있는
것은 거기까지다.

GitHub 에 닿는지는 여기서 보지 않는다. 운영 서버에서 github.com 이 막혀
있어도 사용자 브라우저에서는 열린다 — 그것으로 배포를 실패시키면 안 된다.
(부르는 쪽이 따로 HEAD 를 찔러 보고 경고만 남긴다.)
"""

import html as htmllib
import json
import sys


def main():
    if len(sys.argv) != 3:
        raise SystemExit(__doc__)

    with open(sys.argv[1], encoding="utf-8") as f:
        items = json.load(f)
    with open(sys.argv[2], encoding="utf-8") as f:
        page = f.read()

    if len(items) != 3:
        raise SystemExit(f"조각에 자산이 셋이 아니다: {len(items)}개")

    # 렌더된 HTML 은 & 를 &amp; 로 바꿔 둔다. 풀어서 본다.
    unescaped = htmllib.unescape(page)

    missing = [i for i in items if i["url"] not in unescaped]
    for i in items:
        mark = "없음" if i in missing else "걸림"
        print(f"  {mark}  {i['fileName']}")
    if missing:
        raise SystemExit(f"{len(missing)}개가 화면에 없다.")

    print(f"캡처 v{items[0]['version']} 세 자산이 모두 화면에 걸렸다.")


if __name__ == "__main__":
    main()
