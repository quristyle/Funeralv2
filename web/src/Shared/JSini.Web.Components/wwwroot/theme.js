/**
 * 테마 · 화면 상태를 다루는 작은 스크립트.
 *
 * [왜 Blazor 가 아니라 순수 JS 인가]
 *
 * 테마는 **첫 그림이 그려지기 전에** 정해져야 한다. Blazor Server 회로는 첫
 * HTML 이 나간 뒤에 붙으므로, 회로에서 테마를 정하면 사용자가 기본 테마로
 * 한 번 그려진 화면을 보고 나서 바뀌는 것을 본다(FOUC). 그래서 이 파일은
 * <head> 안에서 동기로 돈다.
 *
 * [늘 쓰는 두 장은 마크업이 싣는다]
 *
 * Bootstrap 본체와 DevExpress 다리는 JSiniHead 가 <link> 로 붙박아 둔다 —
 * 여기서 꽂으면 브라우저가 첫 그림을 기다려 주지 않아 깨진 화면이 스친다.
 * 이 스크립트는 `data-jsini-theme-src` 로 그것을 찾아 제 것으로 받아 쓰고,
 * 거기 없는 것만 그때그때 붙인다. 한 번 붙인 것은 지우지 않는다
 * (`disabled` 로만 끈다) — 되돌아갈 때 다시 받지 않게.
 *
 * [바꿀 때 번쩍이지 않게 하는 법]
 *
 * 새 스타일시트가 **다 실린 뒤에** 옛 것을 끈다. 순서를 바꾸면 그 사이에
 * 스타일이 하나도 없는 순간이 생겨 화면이 하얗게 번쩍인다.
 *
 * 저장은 localStorage 다. 계정에 저장하는 방법도 있지만(환경설정 API 가 있다)
 * 그러면 로그인 전 화면이 테마를 알 수 없다.
 */
(function () {
  'use strict';

  var STORAGE_KEY = 'jsini.theme';
  var FLUENT = '_content/DevExpress.Blazor.Themes.Fluent/';
  var CLASSIC = '_content/DevExpress.Blazor.Themes/';
  var BOOTSTRAP = '_content/JSini.Web.Components/bootstrap/';

  /**
   * 크기 모드 쿠키.
   *
   * [왜 테마와 달리 쿠키까지 굽나]
   *
   * 테마는 스타일시트라 브라우저에서 갈아 끼우면 끝이다. 크기는 다르다 —
   * DevExpress 는 부품 뿌리에 `dxbl-sm`/`dxbl-lg` 클래스를 **서버가 그릴 때**
   * 붙인다(SizeMode). 그래서 서버가 첫 그림을 그리는 순간 이미 알고 있어야
   * 하고, 그때 읽을 수 있는 것은 요청에 실려 온 쿠키뿐이다.
   *
   * 없으면 프리렌더는 Medium 으로 그려졌다가 회로가 붙으면서 고른 크기로
   * 다시 그려진다 — 화면이 한 번 출렁인다.
   *
   * HttpOnly 가 아니다. 여기서 써야 하기 때문이고, 담기는 값은 'small' 셋 중
   * 하나뿐이라 새어도 잃을 것이 없다.
   */
  var SIZE_COOKIE = 'jsini.size';

  /**
   * 고를 수 있는 크기 — 아홉 단계.
   *
   * [DevExpress 모드는 여전히 셋이다]
   *
   * `DevExpress.Blazor.SizeMode` 가 주는 것은 Small · Medium · Large 뿐이고
   * **우리가 네 번째를 만들지 않는다.** 없는 값을 흘리면 그 크기에서만
   * 그리드·달력·팝업이 따라오지 않아 한 화면에 두 크기가 된다.
   *
   * 그런데 사람이 고치고 싶어 하는 것은 대개 **글자 크기**이고, 그것은
   * 우리 사다리(`--jsini-fs-*`)가 따로 갖고 있다. 그래서 단계를 아홉으로
   * 늘리고 **부품 크기는 가까운 DevExpress 모드로 접는다.**
   *
   *   xxsmall   0.625rem   Small     ← 우리가 넣은 것
   *   xsmall    0.6875rem  Small     ← 우리가 넣은 것
   *   small     0.75rem    Small
   *   compact   0.8125rem  Small     ← 우리가 넣은 것
   *   medium    0.875rem   Medium
   *   large     1rem       Large
   *   xlarge    1.125rem   Large     ← 우리가 넣은 것
   *   xxlarge   1.25rem    Large     ← 우리가 넣은 것
   *   xxxlarge  1.5rem     Large     ← 우리가 넣은 것
   *
   * **「크게」 위의 셋은 Large 에 얹은 것이다.** 아래쪽 셋이 Small 에 얹혀
   * 「같은 밀도에서 글자만 작게」였던 것과 거울이다 — 줄 높이·단추 높이는
   * 「크게」와 같고 글자만 더 커진다. DevExpress 에 Large 보다 큰 모드가
   * 없으니 그 위로는 이 길밖에 없다.
   *
   * 접는 표는 **서버 쪽(`ThemeSize.Steps`)에 있다.** 여기 두면 두 곳에
   * 같은 표가 생기고, 어긋나도 예외가 안 나서 「글자는 바뀌는데 부품이
   * 안 따라온다」로만 보인다. 이 파일이 아는 것은 아이디와 이름뿐이다.
   *
   * `--jsini-fs-base` 를 실제로 정하는 것은 app.css 의
   * `:root[data-dx-size='…']` 이고, 그 속성은 아래 apply() 가 세운다.
   *
   * 이름은 한국어다. 셋일 때는 DevExpress 이름(Small·Medium·Large)을 그대로
   * 썼지만, 아홉 중 여섯은 DevExpress 에 없는 단계라 그 이름을 이어 쓸 수 없다.
   * 순서대로 읽히는 것이 중요해서
   * 「가장작게 < 아주작게 < 작게 < 조금작게 < 보통 < 크게 < 더크게 <
   * 아주크게 < 최대한크게」로 둔다.
   */
  var SIZES = [
    { id: 'xxsmall', name: '가장작게' },
    { id: 'xsmall', name: '아주작게' },
    { id: 'small', name: '작게' },
    { id: 'compact', name: '조금작게' },
    { id: 'medium', name: '보통' },
    { id: 'large', name: '크게' },
    { id: 'xlarge', name: '더크게' },
    { id: 'xxlarge', name: '아주크게' },
    { id: 'xxxlarge', name: '최대한크게' },
  ];

  /**
   * [테마는 Tabler 하나다 (2026-09-26)]
   *
   * preview.tabler.io 의 생김새를 따른다. DevExpress 부품은 Bootstrap 테마
   * (`bootstrap-external.bs5.min.css`)로 그리고, 그 테마가 읽는 `--bs-*` 변수를
   * **Tabler 값으로 채운다**(tabler/tabler.css). 그래서 스타일시트는 늘 같은 두 장이고,
   * 밝기·강조색·바탕 톤·모서리를 바꾸는 것은 `<html>` 의 표시와 변수뿐이다 —
   * 다시 받는 파일이 없다.
   *
   * 고르는 것은 Tabler 의 Customize 판과 같다.
   *
   *   밝기      light · dark · system(기기 설정을 따름)
   *   강조색    Tabler 기본 색 열둘
   *   바탕 톤   slate · gray · zinc · neutral · stone (Tailwind 회색 계열)
   *   모서리    0 · 0.5 · 1 · 1.5 · 2 배
   *
   * 옛 선택(Fluent · Classic · Bootstrap)은 읽을 때 밝기만 살려 옮긴다.
   */
  /**
   * 밝기 세 칸.
   *
   * `system` 은 **고정된 밝기가 아니라 「기기를 따른다」는 뜻**이다. 그래서
   * 저장되는 값도 'light'/'dark' 가 아니라 'system' 그대로이고, 실제 밝기는
   * 볼 때마다 `systemMode()` 가 다시 묻는다 — 밤에 기기가 어두워지면
   * 새로고침 없이 따라간다(아래 `watchSystemMode`).
   *
   * `dark` 는 화면이 그릴 때 쓰던 칸이라 남겨 두지만, 그림은 `icon` 이
   * 정한다 — `system` 은 밝지도 어둡지도 않아 해·달 중 하나를 고를 수 없다.
   */
  var MODES = [
    { id: 'light', name: '밝게', dark: false, icon: 'sun' },
    { id: 'dark', name: '어둡게', dark: true, icon: 'moon' },
    { id: 'system', name: '시스템', dark: false, icon: 'display' },
  ];

  /** Tabler 의 기본 색. 이름과 값은 Tabler 가 정한 그대로다. */
  var COLORS = [
    { id: 'blue', name: 'Blue', swatch: '#066fd1' },
    { id: 'azure', name: 'Azure', swatch: '#4299e1' },
    { id: 'indigo', name: 'Indigo', swatch: '#4263eb' },
    { id: 'purple', name: 'Purple', swatch: '#ae3ec9' },
    { id: 'pink', name: 'Pink', swatch: '#d6336c' },
    { id: 'red', name: 'Red', swatch: '#d63939' },
    { id: 'orange', name: 'Orange', swatch: '#f76707' },
    { id: 'yellow', name: 'Yellow', swatch: '#f59f00' },
    { id: 'lime', name: 'Lime', swatch: '#74b816' },
    { id: 'green', name: 'Green', swatch: '#2fb344' },
    { id: 'teal', name: 'Teal', swatch: '#0ca678' },
    { id: 'cyan', name: 'Cyan', swatch: '#17a2b8' },
  ];

  /** 바탕 톤 (24종류). 색 값은 tabler.css 의 `[data-tb-base]` 에 있다 — 여기는 네모 색만. */
  var BASES = [
    { id: 'neutral', name: 'Neutral', swatch: '#737373' },
    { id: 'stone', name: 'Stone', swatch: '#78716c' },
    { id: 'zinc', name: 'Zinc', swatch: '#71717a' },
    { id: 'gray', name: 'Gray', swatch: '#6b7280' },
    { id: 'slate', name: 'Slate', swatch: '#64748b' },
    { id: 'taupe', name: 'Taupe', swatch: '#7c6d67' },
    { id: 'olive', name: 'Olive', swatch: '#7c7c67' },
    { id: 'red', name: 'Red', swatch: '#ef4444' },
    { id: 'orange', name: 'Orange', swatch: '#f97316' },
    { id: 'amber', name: 'Amber', swatch: '#f59e0b' },
    { id: 'yellow', name: 'Yellow', swatch: '#eab308' },
    { id: 'lime', name: 'Lime', swatch: '#84cc16' },
    { id: 'green', name: 'Green', swatch: '#22c55e' },
    { id: 'emerald', name: 'Emerald', swatch: '#10b981' },
    { id: 'teal', name: 'Teal', swatch: '#14b8a6' },
    { id: 'cyan', name: 'Cyan', swatch: '#06b6d4' },
    { id: 'sky', name: 'Sky', swatch: '#0ea5e9' },
    { id: 'blue', name: 'Blue', swatch: '#3b82f6' },
    { id: 'indigo', name: 'Indigo', swatch: '#6366f1' },
    { id: 'violet', name: 'Violet', swatch: '#8b5cf6' },
    { id: 'purple', name: 'Purple', swatch: '#a855f7' },
    { id: 'fuchsia', name: 'Fuchsia', swatch: '#d946ef' },
    { id: 'pink', name: 'Pink', swatch: '#ec4899' },
    { id: 'rose', name: 'Rose', swatch: '#f43f5e' },
  ];

  /** 모서리 배율 (0 ~ 5). 뿌리 값(6px · 8px)에 곱한다. */
  var RADII = [
    { id: '0', name: '0' },
    { id: '0.5', name: '0.5' },
    { id: '1', name: '1' },
    { id: '1.5', name: '1.5' },
    { id: '2', name: '2' },
    { id: '2.5', name: '2.5' },
    { id: '3', name: '3' },
    { id: '3.5', name: '3.5' },
    { id: '4', name: '4' },
    { id: '4.5', name: '4.5' },
    { id: '5', name: '5' },
  ];

  /**
   * 글꼴. 값은 app.css 의 `[data-tb-font]` 에 있다 — 여기는 이름만.
   *
   * `system` 이 **지금 쓰는 글꼴**이다(tabler.css 의 `--tb-font`, 맑은 고딕 ·
   * Apple SD 고딕 등 기기 글꼴). 그때는 표시를 세우지 않아 원래 값이 그대로 쓰인다.
   */
  var FONTS = [
    { id: 'system', name: '기본 (시스템)' },
    { id: 'scoredream', name: 'S-CoreDream' },
    { id: 'play', name: 'Play' },
  ];

  function find(list, id) {
    for (var i = 0; i < list.length; i++) {
      if (list[i].id === id) return list[i];
    }
    return null;
  }

  /** 기기가 지금 어둡게 쓰고 있나. 못 물으면 밝은 쪽으로 본다. */
  function systemMode() {
    try {
      return window.matchMedia && window.matchMedia('(prefers-color-scheme: dark)').matches
        ? 'dark' : 'light';
    } catch (e) {
      return 'light';
    }
  }

  /**
   * 기본 밝기는 **'system'** 이다 — 한동안 여기서 `systemMode()` 를 한 번
   * 불러 그 결과를 굳혔는데, 그러면 처음 그 순간의 밝기가 그대로 박혀
   * 기기를 바꿔도 따라오지 않았다. 「기기를 따른다」는 뜻 자체를 담는다.
   */
  var DEFAULT = { family: 'tabler', mode: 'system', color: 'blue', base: 'neutral', radius: '1', size: 'medium', font: 'play' };

  // ── 스타일시트 관리 ───────────────────────────────────────

  /** 이미 붙인 <link> 들. 키는 주소. */
  var links = {};

  /**
   * 스타일시트를 꽂을 자리.
   *
   * [왜 순서를 우리가 정해야 하나]
   *
   * 붙이는 차례대로 <head> 뒤에 쌓으면 **고르는 차례에 따라 순서가 달라진다.**
   * Cerulean 을 먼저 고르면 [cerulean][dx-external] 이 되지만, 그 뒤에 Flatly 로
   * 바꾸면 dx-external 은 이미 있으므로 flatly 만 뒤에 붙어
   * [cerulean][dx-external][flatly] 가 된다 — DevExpress 부품이 flatly 색을 못
   * 읽는다. 같은 화면인데 **어떤 차례로 눌렀느냐에 따라** 달라지는 것이라
   * 재현하기도 나쁘다.
   *
   * 그래서 주소마다 자리 번호를 주고 그 자리에 꽂는다. 다 실린 뒤에 옮기는
   * 방법도 있지만, <link> 를 옮기면 잠깐 스타일이 빠져 번쩍인다.
   */
  function priorityOf(href) {
    href = href || '';
    if (href.indexOf(FLUENT) === 0) {
      if (href.indexOf('core') >= 0) return 10;
      if (href.indexOf('global') >= 0) return 11;
      if (href.indexOf('modes/') >= 0) return 12;
      return 13;                                   // accents
    }
    if (href.indexOf(BOOTSTRAP) === 0) return 30;            // Bootstrap 본체가 먼저
    if (href.indexOf('bootstrap-external') >= 0) return 31;  // DevExpress 다리
    return 20;                                               // Classic 한 장짜리
  }

  /**
   * 테마 <link> 는 여기까지다. 이 자리표 뒤는 우리 CSS(app.css · 모듈)다.
   *
   * 이 스크립트는 <head> 안에서 동기로 돌므로, 지금 이 자리가 곧
   * "DevExpress 테마 다음, 우리 CSS 앞" 이다.
   */
  var boundary = document.createElement('meta');
  boundary.setAttribute('name', 'jsini-theme-boundary');

  (function () {
    var script = document.currentScript;

    if (script && script.parentNode) {
      script.parentNode.insertBefore(boundary, script);
    } else {
      document.head.appendChild(boundary);
    }
  })();

  /** 자리 번호에 맞는 곳에 꽂는다. 뒤에 올 것이 없으면 자리표 바로 앞. */
  function insertOrdered(link, href) {
    var priority = priorityOf(href);
    var existing = document.head.querySelectorAll('link[data-jsini-theme]');

    for (var i = 0; i < existing.length; i++) {
      var at = existing[i].getAttribute('data-jsini-theme-src') || existing[i].getAttribute('href');
      if (priorityOf(at) > priority) {
        document.head.insertBefore(link, existing[i]);
        return;
      }
    }

    document.head.insertBefore(link, boundary);
  }

  /**
   * 한 번 실린 스타일시트를 켜고 끈다.
   *
   * 이미 받아 둔 것이라 `disabled` 로 즉시 바뀐다. `media` 를 함께 되돌리는
   * 것은 처음에 `not all` 로 만들어졌을 수 있기 때문이다 — 그대로 두면
   * `disabled = false` 로 켜도 적용되지 않는다.
   */
  function setActive(link, on) {
    link.media = 'all';
    link.disabled = !on;
  }

  /** 다 실렸을 때 부를 것을 걸어 둔다. 이미 실렸으면 바로 부른다. */
  function whenReady(link, callback) {
    if (link.__loaded) {
      callback();
      return;
    }

    link.__waiters = link.__waiters || [];
    link.__waiters.push(callback);
  }

  /** 다 실렸다고 알린다. 두 번 불러도 한 번만 통한다. */
  function settle(link) {
    if (link.__loaded) return;

    link.__loaded = true;

    var waiters = link.__waiters || [];
    link.__waiters = [];

    for (var i = 0; i < waiters.length; i++) {
      waiters[i]();
    }
  }

  /**
   * 스타일시트를 붙인다(이미 있으면 그대로 쓴다).
   * 다 실렸을 때 콜백을 부른다 — 실패해도 부른다(그 테마만 안 예뻐질 뿐이다).
   */
  /**
   * 마크업이 붙박아 둔 <link> 를 받아 쓴다. 파서가 읽은 스타일시트는 이 스크립트보다
   * 먼저 다 받아지므로 대개 `sheet` 가 이미 있다 — 없으면(못 받았거나 아직이면) 기다린다.
   */
  function adopt(href) {
    var found = document.head.querySelectorAll('link[data-jsini-theme-src]');

    for (var i = 0; i < found.length; i++) {
      if (found[i].getAttribute('data-jsini-theme-src') !== href) continue;

      var link = found[i];
      var ready = false;
      try { ready = !!(link.sheet && link.sheet.cssRules); } catch (e) { ready = !!link.sheet; }

      if (ready) {
        link.__loaded = true;
      } else {
        link.addEventListener('load', function () { settle(link); }, { once: true });
        link.addEventListener('error', function () { settle(link); }, { once: true });
        window.setTimeout(function () { settle(link); }, 4000);
      }

      links[href] = link;
      return link;
    }

    return null;
  }

  function ensure(href, onReady, startEnabled) {
    var link = links[href] || adopt(href);

    if (!link) {
      link = document.createElement('link');
      link.rel = 'stylesheet';
      link.href = href;
      link.setAttribute('data-jsini-theme', '');

      // **첫 적용만 켠 채로 만든다.**
      //
      // 처음에는 갈아 끼울 옛 테마가 없으니 켠 채로 만들어도 번쩍일 일이 없고,
      // 그러면 브라우저가 이 파일을 기다렸다가 그린다(맨몸 화면이 안 스친다).
      //
      // 두 번째부터는 꺼서 만든다 — 다 실린 뒤에 옛 것과 한꺼번에 바꿔야
      // 그 사이에 두 테마가 겹쳐 보이지 않는다.
      //
      // [끄는 방법이 `disabled` 면 안 된다 — 실제로 밟았다]
      //
      // `link.disabled = true` 로 만든 <link> 는 브라우저가 **아예 내려받지
      // 않는다.** 요청도, `load` 도, `sheet` 도 없다. 그래서 여기서 기다리는
      // 콜백이 영영 안 불리고 테마가 바뀌지 않았다. 새로고침하면 그때는
      // 첫 적용이라 켠 채로 만들어져 적용된 것처럼 보였다 —
      // **"고르면 아무 일도 없는데 F5 하면 바뀐다"** 가 그 증상이다.
      //
      // `media = 'not all'` 은 다르다. 정상으로 받아 오고 `load` 도 오는데
      // 적용만 안 된다. 다 받은 뒤 `media` 를 되돌리면서 켠다(setActive).
      link.media = startEnabled ? 'all' : 'not all';

      link.addEventListener('load', function () { settle(link); }, { once: true });
      link.addEventListener('error', function () { settle(link); }, { once: true });

      // 못 받아도 넘어간다. 안 그러면 한 장이 막혔을 때 그 테마에서
      // 영영 못 벗어난다 — 안 예쁜 것보다 안 바뀌는 것이 나쁘다.
      window.setTimeout(function () { settle(link); }, 4000);

      insertOrdered(link, href);
      links[href] = link;
    }

    whenReady(link, onReady);
    return link;
  }

  /**
   * 실을 스타일시트. **늘 같은 두 장이다** — Bootstrap 본체가 먼저, DevExpress 의
   * 다리(`bootstrap-external`)가 나중. 뒤집히면 DevExpress 부품만 옛 색으로 남는다
   * (priorityOf 가 지킨다). Tabler 값은 app 쪽 tabler.css 가 `--bs-*` 로 채운다.
   */
  function sheetsFor() {
    return [BOOTSTRAP + 'bootstrap.min.css', CLASSIC + 'bootstrap-external.bs5.min.css'];
  }

  function parseHex(hex) {
    var m = /^#?([0-9a-f]{6})$/i.exec(String(hex).trim());
    if (!m) return null;

    var n = parseInt(m[1], 16);
    return [(n >> 16) & 255, (n >> 8) & 255, n & 255];
  }

  // ── 적용 ──────────────────────────────────────────────────

  var current = null;

  /**
   * 방금 **고른** 것. `current` 와 다르다.
   *
   * `current` 는 스타일시트가 다 실린 뒤에야 채워진다(그 전에는 아직 옛 테마가
   * 화면에 있으니 그게 맞다). 그런데 크기는 스타일시트를 기다리지 않으므로,
   * 그 사이에 크기를 물으면 `current` 는 아직 null 이거나 옛 값이다.
   * 실제로 첫 로드 직후 쿠키를 구울 때 여기에 걸렸다.
   */
  var chosen = null;

  /**
   * 지금 어두운가. **'system' 은 묻는 때마다 기기에 다시 묻는다** —
   * 저장된 값에는 답이 없고, 답은 기기가 들고 있기 때문이다.
   */
  function isDark(spec) {
    if (!spec) return false;
    if (spec.mode === 'system') return systemMode() === 'dark';
    return spec.mode === 'dark';
  }

  /**
   * 표시와 변수를 세운다. **스타일시트를 기다리지 않는다** — 파일은 늘 같고,
   * 바뀌는 것은 이 값들뿐이라 기다리면 첫 그림이 한 번 다른 색으로 스친다.
   */
  function mark(spec) {
    var root = document.documentElement;
    var color = find(COLORS, spec.color) || COLORS[0];
    var rgb = parseHex(color.swatch);

    root.setAttribute('data-theme', isDark(spec) ? 'dark' : 'light');
    root.setAttribute('data-bs-theme', isDark(spec) ? 'dark' : 'light');
    root.setAttribute('data-dx-family', 'tabler');
    root.setAttribute('data-tb-color', color.id);
    root.setAttribute('data-tb-base', spec.base);
    root.setAttribute('data-tb-radius', spec.radius);
    root.style.setProperty('--tb-radius-scale', spec.radius);

    if (spec.font && spec.font !== 'system') root.setAttribute('data-tb-font', spec.font);
    else root.removeAttribute('data-tb-font');
    root.setAttribute('data-dx-size', spec.size);

    root.style.setProperty('--tb-primary', color.swatch);
    if (rgb) root.style.setProperty('--tb-primary-rgb', rgb.join(', '));
    root.style.setProperty('--jsini-theme-primary', color.swatch);

    // 옛 Fluent 테마가 남긴 표시. 남아 있으면 그 테마의 규칙이 걸린다.
    root.classList.remove('dxbl-theme-fluent-mode-light', 'dxbl-theme-fluent-mode-dark');
  }

  function apply(spec, done) {
    var wanted = sheetsFor();
    var pending = wanted.length;
    var initial = current === null;

    chosen = spec;
    mark(spec);

    function ready() {
      if (--pending > 0) return;

      for (var href in links) {
        setActive(links[href], wanted.indexOf(href) >= 0);
      }

      current = spec;
      if (done) done();
    }

    for (var i = 0; i < wanted.length; i++) {
      ensure(wanted[i], ready, initial);
    }
  }

  function stored() {
    try {
      var raw = window.localStorage.getItem(STORAGE_KEY);
      return raw ? JSON.parse(raw) : null;
    } catch (e) {
      // 사생활 보호 창에서는 접근 자체가 던진다. 기본값으로 돌면 된다.
      return null;
    }
  }

  function save(spec) {
    try {
      window.localStorage.setItem(STORAGE_KEY, JSON.stringify(spec));
    } catch (e) {
      /* 저장 못 해도 이번 화면은 정상 동작한다. */
    }

    saveSizeCookie(spec.size);
  }

  /**
   * 크기만 쿠키로도 남긴다 — 서버가 첫 그림을 그릴 때 읽는다(SIZE_COOKIE 주석).
   *
   * `SameSite=Lax` 는 인증 쿠키와 같은 값이다. 여기에 담기는 것은 화면 취향뿐이라
   * 더 조일 이유도 없고, 느슨하게 할 이유는 더 없다.
   */
  function saveSizeCookie(size) {
    try {
      document.cookie =
        SIZE_COOKIE + '=' + size + ';path=/;max-age=31536000;samesite=lax';
    } catch (e) {
      /* 쿠키를 막아 둔 브라우저. 회로가 붙은 뒤에 맞춰진다 — 첫 그림만 기본 크기다. */
    }
  }

  /** 아는 크기면 그대로, 모르면 기본값. */
  function normalizeSize(value) {
    for (var i = 0; i < SIZES.length; i++) {
      if (SIZES[i].id === value) return value;
    }
    return DEFAULT.size;
  }

  /** 0 ~ 5 범위의 모서리 배율 (0.5 단위). */
  function normalizeRadius(value) {
    var num = parseFloat(value);
    if (!isNaN(num) && num >= 0 && num <= 5) {
      var step = Math.round(num * 2) / 2;
      return String(step);
    }
    return DEFAULT.radius;
  }

  /**
   * 저장된 값을 지금 아는 모양으로 좁힌다. 모르는 값은 기본값으로.
   *
   * 옛 선택(Fluent · Classic · Bootstrap)은 **밝기만** 살린다 — 어둡게 쓰던
   * 사람이 하루아침에 흰 화면을 받지 않게.
   */
  function normalize(spec) {
    if (!spec || typeof spec !== 'object') return DEFAULT;

    var mode = find(MODES, spec.mode) ? spec.mode : null;

    if (spec.family && spec.family !== 'tabler') {
      var dark = spec.mode === 'dark'
        || spec.classic === 'blazing-dark'
        || spec.bootstrap === 'default-dark';
      mode = dark ? 'dark' : 'light';
    }

    return {
      family: 'tabler',
      mode: mode || DEFAULT.mode,
      color: find(COLORS, spec.color) ? spec.color : DEFAULT.color,
      base: find(BASES, spec.base) ? spec.base : DEFAULT.base,
      radius: normalizeRadius(spec.radius),
      size: normalizeSize(spec.size),
      font: find(FONTS, spec.font) ? spec.font : DEFAULT.font,
    };
  }

  apply(normalize(stored()));

  // 데스크탑에서 조절해 둔 오른쪽 서랍 너비를 첫 그림 전에 CSS 변수에 먼저 심는다.
  try {
    var savedDrawerW = window.localStorage.getItem('jsini_drawer_width_jsini-quick-ask-drawer')
      || window.localStorage.getItem('jsini_right_drawer_width');
    if (savedDrawerW) {
      var drawerPx = parseInt(savedDrawerW, 10);
      if (drawerPx >= 300 && drawerPx <= 1200) {
        document.documentElement.style.setProperty('--jsini-drawer-width', drawerPx + 'px');
      }
    }
  } catch (e) {}

  /**
   * 기기 밝기가 바뀌는 것을 듣는다. **'system' 을 고른 사람만** 따라간다.
   *
   * [왜 저장하지 않나]
   *
   * 여기서 'light'/'dark' 로 굳혀 저장하면 다음에 기기가 되돌아와도 따라오지
   * 않는다. 고른 값은 'system' 그대로 두고 **표시만** 다시 세운다
   * (`mark`) — 스타일시트는 밝기와 무관하게 늘 같은 두 장이라 다시 받는
   * 파일도 없다.
   *
   * 이미 열려 있는 Monaco 편집기처럼 **처음 그릴 때 한 번만 밝기를 묻는**
   * 자리는 그대로 남는다. 그것은 서랍에서 손으로 바꿔도 마찬가지라
   * 여기서만 따로 손대지 않는다.
   */
  (function watchSystemMode() {
    try {
      var mq = window.matchMedia && window.matchMedia('(prefers-color-scheme: dark)');
      if (!mq) return;

      var follow = function () {
        if (chosen && chosen.mode === 'system') mark(chosen);
      };

      // 사파리 14 아래는 addEventListener 가 없다. 거기서도 따라가게 둘 다 본다.
      if (mq.addEventListener) mq.addEventListener('change', follow);
      else if (mq.addListener) mq.addListener(follow);
    } catch (e) {
      /* 못 들어도 고른 밝기는 그대로다 — 기기를 바꾼 뒤 새로고침하면 따라온다. */
    }
  })();

  // 저장은 했는데 쿠키가 없는 사람이 있다 — 크기를 넣기 전부터 쓰던 사람이다.
  // 서랍을 열어 보지 않아도 다음 새로고침부터는 서버가 알도록 지금 구워 둔다.
  saveSizeCookie(chosen.size);

  /** 지금 고른 것에서 한 값만 바꾼 새 선택. */
  function with1(key, value) {
    var spec = {};

    for (var k in chosen) {
      if (Object.prototype.hasOwnProperty.call(chosen, k)) spec[k] = chosen[k];
    }

    spec[key] = value;
    return commit(spec);
  }

  window.jsiniTheme = {
    /** 고를 수 있는 것들. 테마 서랍이 이 목록을 그린다. */
    catalog: function () {
      return { modes: MODES, colors: COLORS, bases: BASES, radii: RADII, sizes: SIZES, fonts: FONTS };
    },

    /** 지금 고른 것. */
    current: function () {
      return current || chosen;
    },

    /** 지금 어두운가. */
    isDark: function () {
      return isDark(current || chosen);
    },

    setMode: function (id) { return with1('mode', id); },
    setColor: function (id) { return with1('color', id); },
    setBase: function (id) { return with1('base', id); },
    setRadius: function (id) { return with1('radius', id); },
    setFont: function (id) { return with1('font', id); },

    /**
     * 크기를 고른다. 테마는 그대로 두고 크기만 바꾼다.
     * 화면(ThemeToggle)이 이 뒤에 DevExpress 쪽 SizeMode 도 함께 바꾼다.
     */
    setSize: function (id) { return with1('size', id); },
  };

  /** 좁히고 · 적용하고 · 저장한다. */
  function commit(raw) {
    var spec = normalize(raw);
    apply(spec);
    save(spec);
    return spec;
  }

  /**
   * 전체화면 토글.
   *
   * vben 헤더에 있던 기능이다. 상황판에 띄워 두는 화면(빈소현황·SM 모니터링)에서
   * 실제로 쓰인다 — 브라우저 주소줄까지 지워야 글자가 커진다.
   */
  window.jsiniScreen = {
    isFull: function () {
      return document.fullscreenElement !== null;
    },

    toggle: function () {
      if (document.fullscreenElement) {
        document.exitFullscreen();
        return false;
      }

      // 실패해도 화면은 그대로다. 권한이 없거나 iframe 안이면 브라우저가 거절한다.
      var request = document.documentElement.requestFullscreen();
      if (request && request.catch) request.catch(function () {});
      return true;
    },
  };

  /**
   * 클립보드에 글을 적는다. 탭 줄의 「⋯ → URL 복사」가 쓴다.
   *
   * [길이 둘인 이유]
   *
   * `navigator.clipboard` 는 **안전한 문맥**(https 또는 localhost)에만 있다.
   * 사내에서 http 로 여는 자리가 있고, 그때는 그 객체가 아예 없어서
   * 「눌러도 아무 일도 안 일어난다」가 된다. 그래서 없으면 화면 밖에 둔 칸에
   * 글을 넣고 `execCommand('copy')` 로 옮긴다 — 낡았지만 아직 듣는다.
   *
   * [된 것을 돌려준다]
   *
   * 부르는 쪽이 그 값으로 「복사했습니다」와 「복사하지 못했습니다 — <주소>」를
   * 가른다. 실패를 조용히 삼키면 **붙여넣을 때에야** 안 된 것을 안다.
   */
  function copyByTextarea(text) {
    var box = document.createElement('textarea');
    box.value = text;

    // 화면 밖에 둔다. `display:none` 은 안 된다 — 안 그려진 칸은 고를 수 없고,
    // 고르지 못하면 복사할 것도 없다.
    box.setAttribute('readonly', '');
    box.style.position = 'fixed';
    box.style.top = '-1000px';
    box.style.opacity = '0';

    document.body.appendChild(box);

    try {
      box.select();
      return document.execCommand('copy');
    } catch (e) {
      return false;
    } finally {
      box.remove();
    }
  }

  window.jsiniClipboard = {
    copy: function (text) {
      if (!text) return Promise.resolve(false);

      if (window.isSecureContext && navigator.clipboard) {
        return navigator.clipboard.writeText(text).then(
          function () {
            return true;
          },
          function () {
            // 권한을 거절했거나 창이 포커스를 잃었다. 낡은 길로 한 번 더 해 본다.
            return copyByTextarea(text);
          }
        );
      }

      return Promise.resolve(copyByTextarea(text));
    },
  };

  /**
   * 워터마크. 화면 위에 로그인 아이디를 옅게 반복해 깐다.
   *
   * [왜 있나 — 화면 촬영을 막으려는 것이 아니다]
   *
   * 막을 수는 없다. 목적은 **찍힌 사진에서 누구 화면인지 드러나게** 하는 것이다.
   * 고인·상주 정보가 나오는 화면이 있어 옛 포털도 같은 이유로 켜 두었다.
   *
   * `pointer-events: none` 이라 클릭을 가로채지 않는다.
   */
  window.jsiniWatermark = {
    show: function (text) {
      var id = 'jsini-watermark';
      var existing = document.getElementById(id);
      if (existing) existing.remove();

      if (!text) return;

      var svg =
        '<svg xmlns="http://www.w3.org/2000/svg" width="240" height="140">' +
        '<text x="0" y="80" transform="rotate(-24 0 80)" ' +
        'fill="rgba(128,128,128,0.14)" font-size="15" font-family="sans-serif">' +
        String(text).replace(/[<>&"]/g, '') +
        '</text></svg>';

      var layer = document.createElement('div');
      layer.id = id;
      layer.style.cssText =
        'position:fixed;inset:0;z-index:9999;pointer-events:none;' +
        'background-repeat:repeat;background-image:url("data:image/svg+xml;base64,' +
        window.btoa(unescape(encodeURIComponent(svg))) +
        '")';

      document.body.appendChild(layer);
    },

    hide: function () {
      var el = document.getElementById('jsini-watermark');
      if (el) el.remove();
    },
  };

  /**
   * AI 대화창의 스크롤 (D11).
   *
   * 답이 한 글자씩 붙는 동안 늘 맨 아래가 보여야 한다. Blazor Server 는
   * 브라우저의 스크롤 위치를 모르므로 이 한 줄만 JS 로 한다.
   *
   * **사람이 위로 올려 지난 대화를 읽고 있으면 끌어내리지 않는다.**
   * 끌어내리면 읽던 자리를 계속 빼앗긴다. 바닥 근처(48px 안)일 때만 따라간다.
   */
  /** 마지막으로 열어 본 AI쳇 대화. 열쇠 글자는 여기 한 곳에만 둔다. */
  var CHAT_LAST_KEY = 'jsini-chat-last';

  window.jsiniChat = {
    toBottom: function (el) {
      if (!el) return;
      var gap = el.scrollHeight - el.scrollTop - el.clientHeight;
      if (gap > 48) return;
      el.scrollTop = el.scrollHeight;
    },

    /**
     * 마지막 사용자 질문이 채팅 영역 최상단에 설 수 있도록 피드 하단에
     * 필요한 만큼만 임시 여백(padding-bottom)을 맞춘다.
     *
     * 답변이 길어질수록 여백이 자동으로 줄어 0 이 되므로, 짧은 답변에서는
     * 질문이 상단에 유지되고 긴 답변 끝에는 불필요한 빈 공간이 남지 않는다.
     */
    _applyQuestionTail: function (el) {
      if (!el) return null;
      var feed = el.querySelector('.jsini-chat__feed-container');
      if (!feed) return null;

      var userRows = feed.querySelectorAll('.jsini-chat__row--user');
      if (!userRows.length) {
        if (feed.style.paddingBottom) feed.style.paddingBottom = '';
        return null;
      }

      var lastUser = userRows[userRows.length - 1];
      var lastChild = feed.lastElementChild;
      if (!lastChild) {
        if (feed.style.paddingBottom) feed.style.paddingBottom = '';
        return null;
      }

      var cs = window.getComputedStyle(el);
      var padTop = parseFloat(cs.paddingTop) || 0;
      var padBottom = parseFloat(cs.paddingBottom) || 0;
      var logRect = el.getBoundingClientRect();
      var userRect = lastUser.getBoundingClientRect();
      var lastRect = lastChild.getBoundingClientRect();

      var yUser = userRect.top - (logRect.top + el.clientTop) + el.scrollTop;
      var targetTop = Math.max(0, Math.round(yUser - padTop));

      if (targetTop <= 0) {
        if (feed.style.paddingBottom) feed.style.paddingBottom = '';
        return 0;
      }

      var contentFromUser = Math.max(0, lastRect.bottom - userRect.top);
      var neededBelowUser = el.clientHeight - padTop;
      var extra = Math.max(0, Math.ceil(neededBelowUser - contentFromUser - padBottom));
      var nextPad = extra > 0 ? extra + 'px' : '';
      if (feed.style.paddingBottom !== nextPad) {
        feed.style.paddingBottom = nextPad;
      }

      return targetTop;
    },

    /**
     * 새 질문을 보낸 직후, 방금 보낸 질문이 채팅 영역 맨 위에 보이도록 스크롤한다.
     * 모바일 가상 키보드가 닫히며 뷰포트 높이가 바뀌는 직후에도 상단 정렬이 무너지지 않게
     * ResizeObserver 로 임시 여백을 보정한다.
     */
    scrollQuestionToTop: function (el) {
      if (!el) return;
      el.__jsiniTailActive = true;
      el.__jsiniTailAt = Date.now();

      if (!el.__jsiniTailObserver && typeof ResizeObserver !== 'undefined') {
        var ro = new ResizeObserver(function () {
          if (!el.__jsiniTailActive) return;
          var nextTop = window.jsiniChat._applyQuestionTail(el);
          if (nextTop !== null && (Date.now() - (el.__jsiniTailAt || 0)) < 800) {
            var prev = el.style.scrollBehavior;
            el.style.scrollBehavior = 'auto';
            el.scrollTop = nextTop;
            el.style.scrollBehavior = prev;
          }
        });
        ro.observe(el);
        el.__jsiniTailObserver = ro;
      }

      var targetTop = this._applyQuestionTail(el);
      if (targetTop === null) return;

      if (typeof el.scrollTo === 'function') {
        el.scrollTo({ top: targetTop, behavior: 'smooth' });
      } else {
        el.scrollTop = targetTop;
      }
    },

    /**
     * 스트리밍으로 답변이 자라거나 타이핑 표시가 사라질 때
     * 스크롤 위치는 건드리지 않고 하단 임시 여백만 최신 높이에 맞춘다.
     */
    syncQuestionSpacer: function (el) {
      if (!el || !el.__jsiniTailActive) return;
      this._applyQuestionTail(el);
    },

    /**
     * 대화 전환·새 대화 초기화 시 임시 하단 여백을 비우고 스크롤을 맞춘다.
     */
    resetScroll: function (el, toBottom) {
      if (!el) return;
      el.__jsiniTailActive = false;
      var feed = el.querySelector('.jsini-chat__feed-container');
      if (feed && feed.style.paddingBottom) {
        feed.style.paddingBottom = '';
      }
      var prev = el.style.scrollBehavior;
      el.style.scrollBehavior = 'auto';
      el.scrollTop = toBottom ? el.scrollHeight : 0;
      el.style.scrollBehavior = prev;
    },

    /**
     * 채팅 패널이 닫힐 때 스크롤 여백 관찰자를 정리한다.
     */
    disposeLog: function (el) {
      if (!el) return;
      el.__jsiniTailActive = false;
      if (el.__jsiniTailObserver) {
        try { el.__jsiniTailObserver.disconnect(); } catch (e) {}
        delete el.__jsiniTailObserver;
      }
    },

    /**
     * 마지막으로 열어 본 대화를 적어 둔다.
     *
     * **사람의 것이 아니라 이 브라우저의 것**이라 서버에 두지 않는다 —
     * 책상에서 보던 대화와 휴대폰에서 보던 대화가 다를 수 있고 그것이
     * 자연스럽다. 고정 탭·공지 닫힘 표시와 같은 갈래다.
     *
     * 서버의 `updated_at` 으로는 대신할 수 없다. **여는 것만으로는 그 값이
     * 바뀌지 않아서**, 지난 대화를 골라 읽다가 새로고침하면 목록 맨 앞으로
     * 튄다 — 고치려고 여는 것만으로 차례를 바꾸면 목록이 손댈 때마다 뒤집힌다.
     *
     * 저장소를 막아 둔 브라우저에서는 조용히 지나간다. 그때는 맨 앞엣것이 열린다.
     */
    remember: function (id) {
      try {
        if (id) localStorage.setItem(CHAT_LAST_KEY, id);
        else localStorage.removeItem(CHAT_LAST_KEY);
      } catch (e) {
        /* 사생활 보호 모드 등. 적어 두지 못해도 대화는 그대로다. */
      }
    },

    remembered: function () {
      try {
        return localStorage.getItem(CHAT_LAST_KEY);
      } catch (e) {
        return null;
      }
    },

    /**
     * 글상자에서 **Enter 가 줄을 바꾸지 않게** 막는다 (D11).
     *
     * 입력칸이 한 줄짜리(`DxTextBox`)였을 때는 Enter 에 기본 동작이 없어
     * C# 쪽 `@onkeydown` 하나로 끝났다. 여러 줄(`DxMemo` = `textarea`)로
     * 바꾸면 **같은 Enter 가 보내기도 하고 줄도 바꾼다** — 보낸 뒤 빈 칸에
     * 줄바꿈 하나가 남고, 그 칸은 비어 보이는데 비어 있지 않다.
     *
     * 기본 동작을 끄는 것은 누르는 그 순간에 정해야 해서 C# 으로는 못 한다
     * (Blazor 의 `preventDefault` 는 그릴 때 박히는 값이다). 그래서 이 한
     * 가지만 JS 로 한다 — **보낼지 말지는 여전히 C# 이 정한다.**
     *
     * 막는 조건은 C# 쪽 `OnKeyDownAsync` 와 **글자 그대로 같아야 한다.**
     * 어긋나면 둘 중 하나다 — 줄만 바뀌고 안 보내거나, 보내고 줄도 바뀐다.
     *
     * - `shiftKey` 면 지나간다 → 줄바꿈. 그쪽은 C# 도 안 보낸다.
     * - `isComposing` 이면 지나간다 → 한글을 **조합하는 중의 Enter 는 글자를
     *   앉히는 Enter** 다. 이때 브라우저는 `key` 를 `'Process'` 로 주므로
     *   C# 쪽도 보내지 않는다. 여기서 막으면 조합이 깨진다.
     *
     * 글상자는 DevExpress 가 그리므로 직접 잡지 않고 **바깥 칸에 한 번만**
     * 건다. 다시 그려 글상자가 갈려도 이 listener 는 그대로 산다.
     */
    armEnter: function (host) {
      if (!host || host.dataset.jsiniEnterArmed) return;
      host.dataset.jsiniEnterArmed = '1';

      host.addEventListener('keydown', function (e) {
        if (e.key !== 'Enter') return;
        if (e.shiftKey || e.ctrlKey || e.altKey || e.metaKey) return;
        if (e.isComposing || e.keyCode === 229) return;

        e.preventDefault();
      });
    },

    /**
     * AI 채팅 입력칸(네이티브 textarea)을 브라우저 쪽에서 직접 다룬다.
     *
     * 한글 IME 조합 중에 회로 왕복·재렌더가 끼어들면 조합이 끊기고 음성/전송 단추가
     * 깜빡인다. 입력값·높이·단추 전환은 브라우저가 끝내고, 조합 중이 아닌 Enter 만
     * C#(SubmitFromInputAsync)으로 올린다.
     */
    initInput: function (host, dotNetRef) {
      if (!host) return;
      if (host.__jsiniInput) {
        host.__jsiniInput.dotNetRef = dotNetRef;
        host.__jsiniInput.sync();
        return;
      }

      var state = {
        dotNetRef: dotNetRef,
        composing: false,
        sync: null,
        onInput: null,
        onCompStart: null,
        onCompEnd: null,
        onKeyDown: null,
      };

      function getTextarea() {
        return host.querySelector('textarea.jsini-chat__textarea');
      }

      function getCapsule() {
        return host.querySelector('.jsini-chat__capsule');
      }

      function resize(ta, allowShrink) {
        if (!ta) return;
        if (!ta.value) {
          if (ta.style.height) ta.style.height = '';
          if (ta.style.overflowY !== 'hidden') ta.style.overflowY = 'hidden';
          return;
        }

        var cs = window.getComputedStyle(ta);
        var lineH = parseFloat(cs.lineHeight) || 22;
        var padY = (parseFloat(cs.paddingTop) || 0) + (parseFloat(cs.paddingBottom) || 0);
        var maxH = Math.round(lineH * 6 + padY);

        if (allowShrink) {
          ta.style.height = 'auto';
          var next = Math.min(ta.scrollHeight, maxH);
          var px = next + 'px';
          if (next > 0 && ta.style.height !== px) {
            ta.style.height = px;
          }
          var ov = ta.scrollHeight > maxH ? 'auto' : 'hidden';
          if (ta.style.overflowY !== ov) ta.style.overflowY = ov;
        } else if (ta.scrollHeight > ta.clientHeight) {
          var grown = Math.min(ta.scrollHeight, maxH);
          var grownPx = grown + 'px';
          if (grown > 0 && ta.style.height !== grownPx) {
            ta.style.height = grownPx;
          }
          var ovGrow = ta.scrollHeight > maxH ? 'auto' : 'hidden';
          if (ta.style.overflowY !== ovGrow) ta.style.overflowY = ovGrow;
        }
      }

      function sync() {
        var ta = getTextarea();
        var capsule = getCapsule();
        if (!ta || !capsule) return;

        var hasText = ta.value.trim().length > 0;
        if (hasText) {
          if (capsule.getAttribute('data-has-text') !== '1') {
            capsule.setAttribute('data-has-text', '1');
          }
        } else if (capsule.hasAttribute('data-has-text')) {
          capsule.removeAttribute('data-has-text');
        }

        var sendBtn = capsule.querySelector('.jsini-chat__circle-btn--send');
        if (sendBtn && sendBtn.disabled !== !hasText) {
          sendBtn.disabled = !hasText;
        }

        resize(ta, !state.composing);
      }

      state.sync = sync;

      state.onCompStart = function (e) {
        if (e.target === getTextarea()) {
          state.composing = true;
        }
      };

      state.onCompEnd = function (e) {
        if (e.target === getTextarea()) {
          state.composing = false;
          sync();
        }
      };

      state.onInput = function (e) {
        if (e.target === getTextarea()) {
          sync();
        }
      };

      state.onKeyDown = function (e) {
        var ta = getTextarea();
        if (!ta || e.target !== ta) return;
        if (e.key !== 'Enter' && e.code !== 'NumpadEnter') return;
        if (e.shiftKey || e.ctrlKey || e.altKey || e.metaKey) return;
        if (e.isComposing || e.keyCode === 229 || state.composing) return;

        e.preventDefault();

        var text = ta.value;
        if (!text || !text.trim() || ta.disabled) return;

        if (state.dotNetRef) {
          try {
            state.dotNetRef.invokeMethodAsync('SubmitFromInputAsync', text);
          } catch (err) {
            /* 회로가 이미 닫혔다 */
          }
        }
      };

      host.addEventListener('compositionstart', state.onCompStart);
      host.addEventListener('compositionend', state.onCompEnd);
      host.addEventListener('input', state.onInput);
      host.addEventListener('keydown', state.onKeyDown);

      host.__jsiniInput = state;
      sync();
    },

    syncInput: function (host) {
      if (host && host.__jsiniInput) {
        host.__jsiniInput.sync();
      }
    },

    getInputValue: function (host) {
      if (!host) return '';
      var ta = host.querySelector('textarea.jsini-chat__textarea');
      return ta ? ta.value : '';
    },

    setInputValue: function (host, value) {
      if (!host) return;
      var ta = host.querySelector('textarea.jsini-chat__textarea');
      if (!ta) return;
      ta.value = value || '';
      if (host.__jsiniInput) {
        host.__jsiniInput.composing = false;
        host.__jsiniInput.sync();
      }
    },

    disposeInput: function (host) {
      if (!host || !host.__jsiniInput) return;
      var s = host.__jsiniInput;
      host.removeEventListener('compositionstart', s.onCompStart);
      host.removeEventListener('compositionend', s.onCompEnd);
      host.removeEventListener('input', s.onInput);
      host.removeEventListener('keydown', s.onKeyDown);
      s.dotNetRef = null;
      delete host.__jsiniInput;
    },
  };

  /**
   * 사이드바에서 **방금 고른 메뉴를 보이는 자리로 굴린다.**
   *
   * 헤더의 브레드크럼을 누르면 트리가 그 가지를 펴고 고르는데(C# 쪽
   * `SidebarMenu.RevealAsync`), 메뉴가 179개라 **펴 놓아도 화면 밖일 때가
   * 많다.** 그러면 눌러도 아무 일이 없는 것처럼 보인다.
   *
   * 스크롤 위치는 브라우저만 아는 값이라 이 한 줄만 JS 로 한다.
   * 고른 자리는 DevExpress 가 `aria-selected` 로 표시해 준다(26.1 에서 확인) —
   * 우리 클래스를 붙일 자리가 없어 그 표준 속성을 쓴다.
   *
   * `block: 'nearest'` 다. 화면 안에 이미 있으면 굴리지 않고, 밖이면 가장
   * 가까운 가장자리까지만 온다 — 가운데로 끌어오면 위쪽 가지들이 시야에서
   * 밀려나 방금 편 자리가 어디에 붙은 것인지 알 수 없다.
   */
  window.jsiniSidebar = {
    reveal: function () {
      var node = document.querySelector(
        '.jsini-sidebar__tree [role="treeitem"][aria-selected="true"]');

      if (!node) return;

      node.scrollIntoView({ block: 'nearest', inline: 'nearest' });
    },
  };

  /**
   * ── 구분선을 끄는 동안 사이드바를 미리 접어 보인다 ──────────
   *
   * [왜 JS 가 하나]
   *
   * DevExpress 는 **끌기를 놓는 순간에만** 서버에 알린다(`separator-dragged`).
   * 그래서 C# 만으로는 「놓고 나서 접히는」 것이 되고, 끌던 손이 되돌아와도
   * 접힐지 말지를 미리 알 수 없다. 끄는 중의 그림은 브라우저만 그릴 수 있다.
   *
   * [하는 일은 표시 하나뿐이다]
   *
   * 문턱을 넘으면 셸에 `jsini-shell--snap` 을 붙인다. 판 폭을 0 으로 만드는
   * 일은 CSS 가 하고(app.css 의 같은 이름), **부품의 상태는 건드리지 않는다** —
   * 끄는 도중에 판을 접어 버리면 DevExpress 가 처음에 재 둔 치수로 셈하던
   * 끌기가 어긋나 놓는 순간의 폭이 엉뚱해진다.
   *
   * 진짜 접힘은 놓을 때 C# 이 한다(`MainLayout.OnSidebarResizedAsync`,
   * 문턱 `SidebarSnapPx`). **두 문턱이 같은 값이라야** 미리 접어 보인 것과
   * 놓은 뒤가 어긋나지 않는다.
   *
   * [폭은 판이 아니라 셈으로 안다]
   *
   * 미리 접어 보이는 동안 판은 이미 0 이라, 판을 재면 끌고 있는 폭을 알 수
   * 없다. 그래서 **잡은 순간의 폭 + 마우스가 간 거리**로 셈한다 —
   * DevExpress 가 쓰는 셈과 같다(처음 치수 + 이동량). 90~640px 로 붙잡는
   * 것은 넘겨도 된다. 어느 쪽으로 붙잡히든 문턱 판정은 같기 때문이다.
   */
  var SIDEBAR_SNAP_PX = 100;

  (function () {
    var SNAP_CLASS = 'jsini-shell--snap';

    /** 끌기 한 번 동안 쓰는 것들. 놓으면 비운다. */
    var drag = null;

    function pane(shell) {
      return shell.querySelector('.jsini-shell__split > .dxbl-splitter-pane');
    }

    /** 표시를 붙이고 뗀다. 접히고 펴지는 모습은 CSS 가 그린다. */
    function snap(on) {
      if (!drag || drag.snapped === on) return;

      drag.snapped = on;
      drag.shell.classList.toggle(SNAP_CLASS, on);
    }

    function move(e) {
      if (!drag) return;

      snap(drag.width0 + (e.clientX - drag.x0) <= SIDEBAR_SNAP_PX);
    }

    /** 끌기 중에만 걸어 두는 것들을 함께 붙이고 뗀다. */
    function listen(on) {
      var f = on ? 'addEventListener' : 'removeEventListener';

      document[f]('pointermove', move, true);
      document[f]('pointerup', stop, true);
      document[f]('pointercancel', cancel, true);
      document[f]('keydown', onKey, true);
    }

    /**
     * 끌기를 무른다(ESC · 창 밖으로 나간 포인터). **표시를 곧바로 뗀다** —
     * 무른 끌기는 서버에 알리지 않으므로 기다릴 접힘이 없다.
     */
    function cancel() {
      listen(false);

      if (!drag) return;

      drag.shell.classList.remove(SNAP_CLASS);
      drag = null;
    }

    function onKey(e) {
      if (e.key === 'Escape') cancel();
    }

    /**
     * 놓았다. **미리 접어 보이던 중이면 표시를 바로 떼지 않는다** —
     * 여기서 떼면 C# 의 접힘이 회로를 타고 돌아올 때까지(운영에서 수십 ms)
     * 사이드바가 한 번 번쩍 펴졌다 접힌다. 접힘이 도착하면 그때 뗀다.
     */
    function stop() {
      listen(false);

      if (!drag) return;

      var shell = drag.shell;
      var snapped = drag.snapped;

      drag = null;

      if (!snapped) return;

      var done = function () {
        window.clearTimeout(timer);
        watch.disconnect();
        shell.classList.remove(SNAP_CLASS);
      };

      var watch = new MutationObserver(function () {
        if (shell.classList.contains('jsini-shell--collapsed')) done();
      });

      // 접힘이 영영 안 오는 경우(회로가 끊겼거나 부품이 끌기를 물렸다)에도
      // 표시를 남기지 않는다. 남으면 사이드바가 사라진 채로 굳는다.
      // 회로 한 바퀴는 운영에서 수십 ms 라 넉넉한 값이다.
      var timer = window.setTimeout(done, 800);

      watch.observe(shell, { attributes: true, attributeFilter: ['class'] });
    }

    document.addEventListener('pointerdown', function (e) {
      if (drag || e.button !== 0) return;

      var sep = e.target.closest && e.target.closest('dxbl-splitter-separator');

      if (!sep) return;

      // **셸 자신의 구분선일 때에만 우리 일이다.**
      //
      // 화면 안에도 분할판이 산다 — 할일 목록(`pm-splitpane`)·권한 지도
      // (`ad-vsplit`)·처리 결과 같은 마스터-디테일 화면들이 다 `DxSplitter` 다.
      // 그것들도 같은 `dxbl-splitter-separator` 를 그리므로, 구분선만 보고
      // 셸을 거슬러 올라가면(`sep.closest('.jsini-shell')`) **화면 안의 판을
      // 끄는 동안 사이드바가 접혀 보였다.**
      //
      // 증상이 고약한 것은 그 뒤다. 미리 접어 보인 것을 거두는 일은 진짜
      // 접힘이 오면 하는데(`stop`), 진짜 접힘은 셸의 판에서만 온다. 그래서
      // 사이드바가 접힌 채로 0.8 초를 있다가 저 혼자 다시 펴진다.
      //
      // 가장 가까운 분할판이 셸의 것인지로 가른다. `.jsini-shell__split` 를
      // 함께 적어 두는 것은 셸의 뿌리에 `.dxbl-splitter` 가 안 붙는 날에도
      // (부품이 바뀌면 그럴 수 있다) 미리 접어 보이기가 죽지 않게 하기
      // 위해서다 — 둘 중 먼저 만나는 쪽이 셸의 것이면 통과다.
      var split = sep.closest('.jsini-shell__split, .dxbl-splitter');

      if (!split || !split.classList.contains('jsini-shell__split')) return;

      var shell = sep.closest('.jsini-shell');
      var el = shell && pane(shell);

      // 접기 화살표를 누른 것은 끌기가 아니다 — 그쪽은 부품이 알아서 한다.
      if (!el || e.target.closest('.dxbl-btn')) return;

      // **이미 접혀 있으면 아무것도 하지 않는다.** 접힌 판을 끄는 것은
      // 펴는 일이라 미리 접어 보일 것이 없고, 잡은 폭이 0 이라 셈도 어긋난다.
      if (shell.classList.contains('jsini-shell--collapsed')) return;

      drag = {
        shell: shell,
        x0: e.clientX,
        width0: el.getBoundingClientRect().width,
        snapped: false,
      };

      listen(true);
    }, true);
  })();

  /**
   * **뒤로 가기가 몇 번 눌렸나.** 눌릴 때마다 하나씩 오른다.
   *
   * [무엇에 쓰나]
   *
   * 휴대폰에서 사이드바는 본문을 덮는다. 덮개가 떠 있을 때 뒤로 가기는
   * **화면을 옮기기 전에 덮개부터 걷는 것**이 안드로이드의 오래된 약속이고,
   * 포털은 홈 화면에 설치되어 기기의 뒤로 가기 단추를 그대로 받는다.
   *
   * 레이아웃(`MainLayout`)은 이동을 가로챌 수 있다
   * (`RegisterLocationChangingHandler`). 그런데 **그 자리에서는 이 이동이
   * 뒤로 가기인지 메뉴를 누른 것인지 가릴 수 없다** — 둘이 같은 모습으로
   * 온다. 그래서 뒤로 가기만 여기서 세어 두고, 레이아웃은 메뉴를 펼 때
   * 그 수를 적어 두었다가 이동할 때 다시 묻는다. **늘었으면 뒤로 가기다.**
   *
   * [히스토리에 되돌림 자리를 밀어 넣지 않는 이유]
   *
   * 흔한 방법은 메뉴를 펴면서 `pushState` 로 자리를 하나 만들어 두고 그것이
   * 빠지는 것을 보는 것이다. 여기서는 둘 다 안 된다.
   *
   *   · JS 로 직접 밀어 넣으면 **Blazor 의 셈이 어긋난다.** 프레임워크는
   *     제가 만든 자리에 번호(`_index`)를 매겨 두고 뒤로 가기가 오면 그
   *     차이만큼 `history.go()` 로 되돌린다. 우리 자리에는 번호가 없어
   *     차이가 0 이 되고, `history.go(0)` 은 **새로고침**이다.
   *   · `NavigationManager` 로 밀어 넣으면 번호는 맞지만 **같은 주소로 한 번
   *     옮겨 간 것**이 되어 라우터가 화면을 다시 그린다. 메뉴를 여닫을
   *     때마다 목록을 다시 읽는 화면이 생긴다.
   *
   * 세기만 하면 히스토리를 건드리지 않는다. 대신 그 뒤로 가기 한 번은
   * **삼켜진다** — 메뉴만 닫히고 화면은 그대로다. 한 번 더 누르면 옮겨 간다.
   * 안드로이드의 서랍이 그렇게 움직인다.
   *
   * [프레임워크가 되돌리는 것까지 세어도 된다]
   *
   * Blazor 는 뒤로 가기를 받으면 서버에 묻기 전에 `history.go(1)` 로 **한 번
   * 되돌려 놓는다**(막을 수 있어야 하므로). 그래서 한 번 누르면 이 수가 둘씩
   * 오른다 — 우리는 늘었는지만 보므로 상관없다.
   */
  var pops = 0;

  window.addEventListener('popstate', function () { pops += 1; });

  window.jsiniHistory = {
    pops: function () { return pops; },
  };

  /**
   * 감춰 둔 폼을 제출한다.
   *
   * [이것이 없어서 로그아웃이 조용히 안 되고 있었다]
   *
   * 세 곳이 이렇게 부르고 있었다.
   *
   *     Js.InvokeVoidAsync("document.getElementById('jsini-logout-form').submit")
   *
   * **Blazor 는 그 글자를 `.` 으로 쪼개 이름을 하나씩 찾는다.** 그래서
   * `document` 에서 `getElementById('jsini-logout-form')` 라는 **이름의 속성**을
   * 찾고, 없으니 던진다 —
   * `Could not find '…' ('getElementById('…')' was undefined)`.
   *
   * 증상이 나쁜 이유는 **예외가 화면에 안 보인다**는 것이다. 브라우저 콘솔에만
   * 찍히고 화면은 아무 일도 일어나지 않는다. 그래서 헤더의 「로그아웃」과
   * 비밀번호를 바꾼 뒤의 로그아웃이 **누르면 아무 반응이 없는 상태**로
   * 남아 있었다.
   *
   * 인자를 받는 함수로 두면 그 쪼개기에 걸릴 것이 없다.
   *
   * [왜 폼이어야 하나]
   *
   * 쿠키를 지우는 것은 서버 일이라 회로 안에서 주소를 옮기는 것으로는 안 되고,
   * 위조방지 토큰도 함께 가야 한다. 그리고 셸은 로그아웃을 GET 으로 받지
   * 않는다 — GET 이면 이미지 태그 하나로 남을 로그아웃시킬 수 있다.
   */
  window.jsiniForm = {
    submit: function (id) {
      var form = document.getElementById(id);

      if (!form) {
        // 던지지 않는다. 회로가 죽을 뿐 사용자는 아무것도 알 수 없다.
        // 콘솔에 남기면 다음 사람이 찾을 수 있다.
        if (window.console) console.warn('[jsini] 제출할 폼을 찾지 못했다: ' + id);
        return false;
      }

      form.submit();
      return true;
    },
  };

  /**
   * 회로가 붙을 때 브라우저에서 읽어 올 것을 **한 번에** 읽는다.
   *
   * [무엇을 고친 것인가]
   *
   * 레이아웃이 뜰 때 부품 다섯이 저마다 저장소를 읽었다 — 잠금 표시,
   * 공지 닫힘 표시, 「오늘 하루 보지 않기」, 고정 탭, 지금 테마. 게다가
   * 워터마크를 거는 호출이 하나 더 있었다.
   *
   * Blazor Server 에서 이 호출 하나하나가 **브라우저까지 갔다 오는 왕복
   * 하나**다. 여섯이 직렬로 나가면 왕복 50ms 환경에서 300ms 가 그냥 붙는다.
   * 그리고 포털은 **업무를 넘나들 때마다 레이아웃을 새로 만들기 때문에**
   * (Piral 모듈 컨테이너가 갈린다) 그 여섯이 화면 전환마다 다시 났다.
   *
   * [왜 값마다 함수를 두지 않았나]
   *
   * `locked()` `pinnedTabs()` 처럼 이름 있는 함수를 두면 읽는 자리가 는다.
   * 그러면 부품이 늘 때마다 왕복도 함께 늘고, 지금 고친 것이 되돌아온다.
   * 열쇠 목록을 받아 **사전 하나로** 돌려주면 부품이 몇이든 왕복은 하나다.
   *
   * [열쇠를 여기 적어 두지 않는다]
   *
   * 열쇠는 서버 쪽(`PortalBoot`)이 들고 있고 이 함수는 받은 것만 읽는다.
   * 양쪽에 적어 두면 한쪽만 고치는 날이 오고, 그때 증상은 「그 표시가
   * 조용히 안 읽힌다」다 — 오류가 아니라 기능이 하나 사라지는 쪽이다.
   *
   * @param {{watermark?: string|null, session?: string[], local?: string[]}} req
   * @returns {{session: Object, local: Object, theme: Object}}
   */
  window.jsiniBoot = {
    read: function (req) {
      req = req || {};

      // 워터마크. **읽기와 같은 왕복에 태우려고 여기 있다.** 이 함수가 하는
      // 일 중 유일하게 화면을 바꾸는 것이라, 이름에 담지 못한 대신 적어 둔다.
      //
      // **거는 것만 한다.** 걷는 일(`jsiniWatermark.hide`)을 여기 태우면
      // 이름이 안 실려 온 왕복 하나가 방금 걸어 둔 워터마크를 지운다 —
      // 읽는 순서를 우리가 정하지 못하므로 그 왕복은 실제로 생긴다.
      if (req.watermark) {
        window.jsiniWatermark.show(req.watermark);
      }

      // 한동안 이 왕복에 「지울 열쇠」도 태웠다(`req.forget`). 로그인 화면이
      // 로그인 뒤 공지의 닫힘 표시를 지우던 자리인데, 그 화면이 회로를 쓰지
      // 않게 되면서 `jsiniNotice` 가 직접 지운다 — 태울 것이 없어졌다.

      return {
        session: readAll(readSession, req.session),
        local: readAll(readLocal, req.local),

        // 테마는 저장소가 아니라 위쪽 `jsiniTheme` 가 좁혀 둔 값이다.
        // 함께 실어 주는 이유는 그것 하나 때문에 왕복을 또 하지 않으려는 것뿐이다.
        theme: window.jsiniTheme.current(),
      };
    },
  };

  // ── 잠금화면의 표시를 지운다 ────────────────────────────────
  //
  // 잠금 표시는 **기기에 남는다**(`PortalBoot.ScreenLockedKey` 머리말).
  // 그래야 PWA 앱을 껐다 켜도 덮개가 그대로인데, 대신 걷어 줄 길목이
  // 하나 필요하다 — 그 길목이 **로그인 화면**이다.
  //
  // 로그인 화면을 본다는 것은 지금 잠겨 있지 않다는 뜻이고(쿠키가 없거나
  // 방금 로그아웃했다) 곧 비밀번호를 칠 참이다. 안 지우면 잠금화면에서
  // 로그아웃한 사람이 같은 비밀번호를 연달아 두 번 치게 된다.
  //
  // **열쇠를 여기 적지 않는다.** 정본은 서버(`PortalBoot`)이고 로그인
  // 화면이 마크업으로 넘겨 준다 — `jsiniNotice` 가 닫힘 표시 열쇠를
  // 받는 것과 같다. 양쪽에 적으면 한쪽만 고치는 날이 오고, 그때 증상은
  // 「로그인했는데 잠금화면이 뜬다」다.
  window.jsiniLock = {
    /**
     * 잠금 표시를 지운다. **못 지워도 던지지 않는다** — 사생활 보호
     * 모드에서는 저장소에 손대는 것만으로 던지는데, 그 자리에서 던지면
     * 같은 인라인 <script> 의 뒷줄(소셜 링크 처리)이 함께 죽는다.
     *
     * @param {string} key `PortalBoot.ScreenLockedKey`
     */
    forget: function (key) {
      if (!key) return;

      try { window.localStorage.removeItem(key); } catch (e) { /* 위와 같다 */ }

      // 옛 자리(세션)에 남은 것도 함께 지운다. 안 지우면 옮기기 전에
      // 잠가 둔 탭이 그 표시를 계속 들고 있는데, 읽는 쪽은 이제 로컬만
      // 보므로 **지우지 않아도 증상은 없다** — 쓰레기를 안 남기려는 것뿐이다.
      try { window.sessionStorage.removeItem(key); } catch (e) { /* 〃 */ }
    },
  };

  // ── 로그인 화면의 공개 공지 팝업 ────────────────────────────
  //
  // [왜 여기 순수 JS 로 있나]
  //
  // 이 팝업은 **회로를 기다리지 않는다.** 로그인 화면은 정적 SSR 이라
  // (쿠키를 구워야 한다) 팝업을 대화형 섬으로 올려 두었더니, 뜨기까지
  // blazor.web.js → DevExpress 모듈 1.4MB 해석 → initializers → negotiate →
  // 웹소켓 → 회로 시작 → 저장소 왕복 → 공지 조회를 모두 지나야 했다.
  // 캐시가 다 찬 개발 장비에서도 로그인 폼보다 460ms 늦었다.
  //
  // 지금은 서버가 공지를 첫 HTML 에 함께 실어 보내고(`PublicNoticePopup`),
  // 넘기기·닫기·「오늘 하루 보지 않기」만 이 코드가 받는다. theme.js 는
  // <head> 에서 동기로 도므로 그 마크업이 파싱될 때 이미 여기 있다.
  //
  // [열쇠와 날짜를 여기 적지 않는다]
  //
  // 저장소 열쇠의 정본은 서버(`PortalBoot`)이고, 「오늘」의 기준도 서버다
  // (로그인 뒤 팝업이 같은 값을 서버 날짜로 읽고 쓴다). 둘 다 마크업의
  // data- 속성으로 받는다 — 양쪽에 적으면 한쪽만 고치는 날이 오고, 그때
  // 증상은 「그 표시가 조용히 안 읽힌다」다.
  window.jsiniNotice = {
    /**
     * 팝업 하나를 살린다. **두 번 불러도 한 번만 듣는다** — 인라인
     * <script> 와 아래 훑기가 같은 요소를 함께 가리킬 수 있다.
     *
     * @param {HTMLElement} root `[data-jsini-notice]`
     */
    init: function (root) {
      if (!root || root.dataset.jsiniNoticeReady) return;
      root.dataset.jsiniNoticeReady = '1';

      // **공지가 없어도 이것은 한다.** 로그인 화면을 본다는 것은 곧
      // 로그인한다는 뜻이라, 로그인 뒤 공지를 닫아 둔 표시를 지워야
      // 다시 로그인할 때 그 공지가 또 뜬다.
      if (root.dataset.forgetKey) forget([root.dataset.forgetKey]);

      var pages = toArray(root.querySelectorAll('[data-notice-id]'));

      if (!pages.length) return;

      // 이 탭에서 방금 닫았으면 아무것도 하지 않는다. 마크업은 `hidden`
      // 으로 나갔으므로 그대로 두면 된다.
      if (closedRecently(root.dataset.closedKey)) return;

      var today = root.dataset.today || '';
      var dismissed = readDismissed(root.dataset.dismissedKey, today);

      // 오늘 안 보기로 해 둔 것을 뺀다. 지운 것이 아니라 감춘 것이다 —
      // 점과 「공지 2 / 3」이 산 것만 세도록 아래에서 다시 매긴다.
      var live = [];

      for (var i = 0; i < pages.length; i++) {
        if (dismissed[pages[i].getAttribute('data-notice-id')]) continue;
        live.push(pages[i]);
      }

      if (!live.length) return;

      show(root, pages, live, today);
    },
  };

  /**
   * 팝업을 띄우고 단추를 잇는다.
   *
   * 자리(`at`)와 체크해 둔 것(`picked`)만이 이 창의 상태다. DOM 을 상태로
   * 쓰지 않는다 — 「지금 몇 번째인가」를 보이는 요소로 되짚기 시작하면
   * 감춰 둔 공지가 그 계산에 섞인다.
   */
  function show(root, pages, live, today) {
    var at = 0;
    var picked = {};
    var dots = toArray(root.querySelectorAll('[data-act="goto"]'));
    var dotBox = root.querySelector('[data-dots]');
    var prev = root.querySelector('[data-act="prev"]');
    var next = root.querySelector('[data-act="next"]');
    var check = root.querySelector('[data-act="dismiss"]');
    var card = root.querySelector('.jsini-snotice__card') || root;

    // 점은 **공지 수만큼** 나와 있다(서버는 무엇이 걸러질지 모른다).
    // 점 i 는 공지 i 의 것이라, 산 것만 남기고 번호를 다시 매긴다.
    var liveDots = [];

    for (var i = 0; i < dots.length; i++) {
      var alive = i < pages.length && live.indexOf(pages[i]) >= 0;

      dots[i].hidden = !alive;

      if (!alive) continue;

      liveDots.push(dots[i]);
      dots[i].setAttribute('aria-label', liveDots.length + '번째 공지');
      dots[i].dataset.at = String(liveDots.length - 1);
    }

    // 한 건만 남았으면 넘길 것이 없다.
    if (live.length < 2) {
      if (dotBox) dotBox.hidden = true;
      if (prev) prev.hidden = true;
    }

    root.addEventListener('click', function (e) {
      var act = e.target.closest ? e.target.closest('[data-act]') : null;

      if (!act || act === check) return;

      var name = act.getAttribute('data-act');

      if (name === 'close') close();
      else if (name === 'prev') go(at - 1);
      else if (name === 'goto') go(Number(act.dataset.at));
      else if (name === 'next') at < live.length - 1 ? go(at + 1) : close();
    });

    if (check) {
      check.addEventListener('change', function () {
        picked[live[at].getAttribute('data-notice-id')] = check.checked;

        if (check.checked) close();
      });
    }

    // Esc 로 닫고, Tab 은 창 안에서만 돈다.
    //
    // [초점을 묶는 이유 — DevExpress 팝업이 하던 일이다]
    //
    // 그 부품은 창 앞뒤에 초점 울타리(`dxbl-focus-guard`)를 세워 둔다.
    // 골격을 다시 세우면서 그것까지 따라오지 않아서, **팝업이 떠 있는데
    // Tab 이 뒤의 로그인 폼으로 새어 나갔다.** 화면을 못 보는 사람에게는
    // 「공지가 떴다」가 아니라 「아이디 칸이 사라졌다」로 읽힌다.
    root.__keys = function (e) {
      if (e.key === 'Escape') { close(); return; }
      if (e.key !== 'Tab') return;

      var stops = focusables(card);

      if (!stops.length) return;

      var edge = e.shiftKey ? stops[0] : stops[stops.length - 1];

      // 울타리 안이 아니면(뒤의 폼에 있다) 무조건 끌어온다.
      if (!card.contains(document.activeElement)) {
        e.preventDefault();
        stops[0].focus();
        return;
      }

      if (document.activeElement !== edge) return;

      e.preventDefault();
      (e.shiftKey ? stops[stops.length - 1] : stops[0]).focus();
    };

    document.addEventListener('keydown', root.__keys);

    dragByHead(root, card);

    go(0);
    root.hidden = false;

    // 창이 떴으니 초점도 창에 있어야 한다. **단추가 아니라 창에 둔다.**
    //
    // 한동안 「다음/닫기」에 두었다 — 공지를 읽고 나서 가장 먼저 누를
    // 것이라 생각해서다. 그런데 로그인 화면에서 **Enter 한 번이 공지를
    // 닫아 버렸다.** 아이디를 치려고 온 사람이 습관으로 Enter 를 누르거나
    // 비밀번호 관리자가 채운 뒤 Enter 가 들어가면, 읽지도 않은 공지가
    // 닫히고 **그 탭에서는 다시 뜨지 않았다.**
    //
    // 창에 초점을 두면 Enter 가 아무것도 누르지 않는다. 읽는 프로그램에는
    // 여전히 「대화창 안」으로 들리고, Tab 을 누르면 아래 울타리가 받는다.
    card.setAttribute('tabindex', '-1');
    card.focus();

    /** 다른 공지로. 체크는 공지마다 따로라 옮길 때 지금 것을 기억해 둔다. */
    function go(target) {
      if (target < 0 || target >= live.length) return;

      if (check) picked[live[at].getAttribute('data-notice-id')] = check.checked;

      at = target;

      for (var i = 0; i < live.length; i++) {
        live[i].hidden = i !== at;

        var count = live[i].querySelector('[data-count]');

        if (count) {
          count.textContent = live.length > 1
            ? ' · 공지 ' + (i + 1) + ' / ' + live.length
            : '';
        }
      }

      for (var d = 0; d < liveDots.length; d++) {
        liveDots[d].className = 'jsini-notice-popup__dot' + (d === at ? ' is-on' : '');
      }

      if (prev) prev.disabled = at === 0;
      if (next) next.textContent = at < live.length - 1 ? '다음' : '닫기';
      if (check) check.checked = !!picked[live[at].getAttribute('data-notice-id')];
    }

    /**
     * 닫는다. **× 로 닫아도 체크해 둔 것은 기억한다** — × 는 「더 보지
     * 않겠다」는 뜻이라 무시하면 다음에 또 뜬다.
     */
    function close() {
      if (check) picked[live[at].getAttribute('data-notice-id')] = check.checked;

      root.hidden = true;
      document.removeEventListener('keydown', root.__keys);

      // 초점을 로그인 폼으로 넘긴다. 창을 닫은 사람이 다음에 할 일이
      // 아이디를 치는 것이라, 그대로 두면 초점이 사라진 단추에 남는다.
      var back = document.getElementById('username');

      if (back) back.focus();

      // 닫은 **시각**을 적어 둔다. `'1'` 이 아닌 이유는 `closedRecently` 에.
      try {
        window.sessionStorage.setItem(root.dataset.closedKey, String(Date.now()));
      } catch (e) {
        // 못 적어도 이번 탭에서 한 번 더 뜨는 것이 전부다.
      }

      saveDismissed(root.dataset.dismissedKey, today, picked);
    }
  }

  /**
   * 머리를 잡아 창을 옮긴다. `CommPopup` 의
   * `AllowDrag` + `AllowDragByHeaderOnly` 를 회로 없이 한 것이다.
   *
   * [머리로만 잡는다]
   *
   * 본문까지 잡히면 글을 끌어 고르려는 동작이 창 옮기기로 먹혀서 **공지를
   * 복사할 수 없다.** 그래서 `.jsini-drag-head` 안에서 시작한 것만 받는다 —
   * 그 클래스는 `CommPopup` 이 붙이는 것과 같은 것이고, 마우스 모양과 글자
   * 선택 막기는 app.css 가 정한다.
   *
   * [가운데 정렬을 기준으로 얹는다]
   *
   * 창은 flex 가운데 정렬로 앉아 있다. `left`/`top` 을 주면 그 정렬을 걷어내야
   * 해서 창 크기가 바뀔 때(공지를 넘겨 본문 길이가 달라질 때) 자리가 튄다.
   * `transform` 으로 **옮긴 거리만** 얹으면 정렬은 그대로 남는다.
   *
   * [화면 밖으로 내보내지 않는다]
   *
   * 머리를 화면 위로 끌어 올려 버리면 다시 잡을 수 없다 — 닫을 X 도 함께
   * 나간다. 창이 사방으로 조금씩은 남게 묶는다(`EDGE`).
   *
   * 포인터 이벤트로 받으므로 마우스와 손가락이 같은 길을 탄다.
   * `setPointerCapture` 를 걸어 두면 포인터가 창을 벗어나도 계속 따라온다 —
   * 걸지 않으면 빠르게 끌 때 창이 손에서 떨어진다.
   */
  function dragByHead(root, card) {
    var EDGE = 40;
    var dx = 0;
    var dy = 0;
    var fromX = 0;
    var fromY = 0;
    var moving = false;

    card.addEventListener('pointerdown', function (e) {
      // 단추는 누르는 자리다. 머리 안이라도 끌기로 먹지 않는다.
      if (e.button !== 0 || !e.target.closest) return;
      if (!e.target.closest('.jsini-drag-head')) return;
      if (e.target.closest('button, a, input, label')) return;

      moving = true;
      fromX = e.clientX - dx;
      fromY = e.clientY - dy;

      root.classList.add('jsini-snotice--dragging');

      try {
        card.setPointerCapture(e.pointerId);
      } catch (err) {
        // 못 걸어도 아래 pointermove 가 온다. 빠르게 끌 때만 놓친다.
      }

      e.preventDefault();
    });

    card.addEventListener('pointermove', function (e) {
      if (!moving) return;

      var box = card.getBoundingClientRect();

      // 지금 놓인 자리에서 얼마나 더 갈 수 있는지로 묶는다. 창 크기가
      // 공지마다 달라서 고정 한계로는 잡을 수 없다.
      var minX = dx - (box.right - EDGE);
      var maxX = dx + (window.innerWidth - box.left - EDGE);
      var minY = dy - box.top;
      var maxY = dy + (window.innerHeight - box.top - EDGE);

      dx = clamp(e.clientX - fromX, minX, maxX);
      dy = clamp(e.clientY - fromY, minY, maxY);

      card.style.transform = 'translate(' + dx + 'px, ' + dy + 'px)';
    });

    card.addEventListener('pointerup', stop);
    card.addEventListener('pointercancel', stop);

    function stop() {
      moving = false;
      root.classList.remove('jsini-snotice--dragging');
    }
  }

  function clamp(v, lo, hi) {
    return v < lo ? lo : (v > hi ? hi : v);
  }

  /**
   * 이 탭에서 **방금** 닫았는가.
   *
   * [왜 「닫았다/안 닫았다」가 아니라 시한인가]
   *
   * 이 표시가 막으려는 것은 하나뿐이다 — 비밀번호를 틀려 폼이 다시 올라올
   * 때(정적 SSR 이라 문서가 새로 로드된다) 방금 닫은 공지가 또 뜨는 것.
   * 그런데 값을 `'1'` 로 두었더니 **탭을 닫을 때까지** 안 떴다. 브라우저를
   * 새로 열면 뜨고 그 탭에서는 안 뜨니, 증상이 「공지가 안 나온다」로만
   * 보인다 — 실제로 그렇게 신고를 받았다.
   *
   * 그래서 닫은 시각을 적고 <b>몇 분만</b> 인정한다. 폼을 다시 올리는 것은
   * 초 단위 안에 일어나므로 막으려던 것은 그대로 막고, 로그아웃하고 한참
   * 뒤에 돌아온 사람은 공지를 다시 본다(로그인 뒤 공지도 그렇게 다시
   * 뜬다 — `:user` 를 로그인 화면이 지운다).
   *
   * 옛 `'1'` 이 남아 있는 탭은 <b>저절로 풀린다</b> — 1 은 1970년이라
   * 언제 보아도 시한이 지난 값이다.
   */
  function closedRecently(key) {
    var at = Number(readSession(key));

    return at > 0 && Date.now() - at < CLOSED_FOR;
  }

  /** 닫은 것을 인정하는 시간. 위 주석 참고. */
  var CLOSED_FOR = 5 * 60 * 1000;

  /**
   * 「오늘 하루 보지 않기」로 적어 둔 것. 날짜가 지났으면 없던 일로 본다.
   *
   * 값이 깨져 있으면 없는 것으로 본다 — 공지를 한 번 더 보는 쪽이 안 보이는
   * 쪽보다 낫다.
   */
  function readDismissed(key, today) {
    var out = {};

    if (!key) return out;

    try {
      var raw = readLocal(key);

      if (!raw) return out;

      var rec = JSON.parse(raw);

      // 칸 이름은 서버(`NoticeAutoPopup.DismissRecord`)가 정한다. 옛 값이
      // 소문자로 남아 있을 수 있어 둘 다 본다.
      if ((rec.Until || rec.until) !== today) return out;

      var ids = rec.Ids || rec.ids || [];

      for (var i = 0; i < ids.length; i++) out[ids[i]] = true;
    } catch (e) {
      /* 위 주석과 같다 */
    }

    return out;
  }

  /**
   * 체크해 둔 것을 적어 둔다. **이미 적혀 있던 것과 합친다** — 덮어쓰면
   * 이 탭에서 안 본 공지가 오늘 다시 뜬다.
   *
   * 칸 이름은 대문자로 적는다. 로그인 뒤 팝업이 그 이름으로 읽기 때문이다.
   */
  function saveDismissed(key, today, picked) {
    if (!key) return;

    var ids = readDismissed(key, today);
    var any = false;

    for (var id in picked) {
      if (picked[id]) { ids[id] = true; any = true; }
    }

    if (!any) return;

    try {
      window.localStorage.setItem(key, JSON.stringify({
        Until: today,
        Ids: Object.keys(ids),
      }));
    } catch (e) {
      // 사생활 보호 모드에서는 setItem 이 던진다. 이번 창에서만 안 보이고
      // 끝날 뿐이라 사용자에게 말할 일이 아니다.
    }
  }

  // ── 비밀번호 칸의 눈 단추(`[data-pw-toggle="칸 id"]`) ──────────
  //
  // 로그인 화면에는 회로가 없어 순수 JS 로 받는다. 문서에 한 번만 걸어 두므로
  // 향상된 이동으로 마크업이 갈려도 다시 걸 일이 없다.
  // 제출할 때는 칸을 password 로 되돌린다 — text 인 채로 나가면 브라우저가
  // 비밀번호로 알아보지 못해 저장 제안을 건너뛴다.
  (function () {
    function setShown(button, input, shown) {
      input.type = shown ? 'text' : 'password';
      button.setAttribute('aria-pressed', shown ? 'true' : 'false');
      var label = shown ? '비밀번호 숨기기' : '비밀번호 보기';
      button.setAttribute('aria-label', label);
      button.setAttribute('title', label);
      var icon = button.querySelector('[class*="jsini-icon-"]');
      if (icon) icon.className = shown ? 'jsini-icon-eye-off' : 'jsini-icon-eye';
    }

    document.addEventListener('click', function (e) {
      var button = e.target && e.target.closest ? e.target.closest('[data-pw-toggle]') : null;
      if (!button) return;
      var input = document.getElementById(button.getAttribute('data-pw-toggle'));
      if (!input) return;
      e.preventDefault();
      setShown(button, input, input.type === 'password');
      // 칸에 초점을 돌려 이어서 칠 수 있게 하고, 커서는 끝에 둔다.
      input.focus();
      try { var n = input.value.length; input.setSelectionRange(n, n); } catch (_) { }
    });

    document.addEventListener('submit', function (e) {
      var buttons = e.target.querySelectorAll ? e.target.querySelectorAll('[data-pw-toggle]') : [];
      for (var i = 0; i < buttons.length; i++) {
        var input = document.getElementById(buttons[i].getAttribute('data-pw-toggle'));
        if (input && input.type !== 'password') setShown(buttons[i], input, false);
      }
    }, true);
  })();

  // ── 로그인 화면의 「아이디 기억하기」 ──────────────────────
  //
  // [왜 여기 순수 JS 인가]
  //
  // 로그인 화면에는 **회로가 없다**(`PublicNoticePopup` 머리말). 옛 Vue
  // 화면은 vben 의 로그인 부품이 localStorage 에 아이디를 남겼는데, 그 일을
  // 회로 없이 해야 해서 이리로 왔다.
  //
  // 열쇠 모양도 옛 화면과 같다 — `REMEMBER_ME_USERNAME_<호스트>`.
  // **호스트마다 따로 두는 이유**는 개발·운영을 같은 브라우저로 오가기
  // 때문이다. 하나로 두면 개발에서 친 아이디가 운영 화면에 채워진다.
  window.jsiniLogin = {
    /**
     * 로그인 폼을 살린다. 두 번 불러도 한 번만 듣는다.
     *
     * @param {HTMLFormElement} form `[data-jsini-login]`
     */
    init: function (form) {
      if (!form || form.dataset.jsiniLoginReady) return;
      form.dataset.jsiniLoginReady = '1';

      var id = form.querySelector('#username');
      var check = form.querySelector('[data-remember]');

      if (!id || !check) return;

      var key = 'REMEMBER_ME_USERNAME_' + location.hostname;
      var saved = readLocal(key);

      // **서버가 채워 둔 값을 덮지 않는다.** 개발 자동 로그인이 아이디를
      // 미리 넣어 두는데, 저장된 값으로 덮으면 그 장비에서 남의 아이디로
      // 로그인을 시도하게 된다. 비어 있을 때만 채운다.
      if (saved) {
        check.checked = true;

        if (!id.value) {
          id.value = saved;

          // **사람이 친 값과 갈라 둔다.** 지문 단추는 이 값을 쓰지 않는다 —
          // 이것은 지난번에 *비밀번호로* 들어온 사람의 아이디라, 다른 사람이
          // 잠깐 로그인하고 나간 브라우저에서는 **내 지문이 아니라 그 사람의
          // 열쇠**를 찾게 되고 그 사람에게 패스키가 없으면 반드시 실패한다
          // (passkey.js 의 `typedUsername`).
          id.dataset.jsiniAutofilled = '1';
        }
      }

      // 칸을 건드리는 순간 그 값은 사람이 고른 값이다. 지우고 다시 쳐도,
      // 브라우저 자동완성으로 채워도 이 사건이 온다.
      id.addEventListener('input', function () {
        delete id.dataset.jsiniAutofilled;
      });

      // ── 로그인 유지 ──────────────────────────────────────────
      //
      // 위 칸과 **하는 일이 다르다.** 아이디 기억하기는 여기서 끝나지만
      // 이 값은 폼에 실려 서버로 가서 **인증 쿠키의 수명**을 정한다
      // (Login.razor 머리말의 표). 브라우저가 하는 일은 「지난번에 켜
      // 두었다」를 기억해 다시 켜 주는 것뿐이다.
      //
      // 한 번 켠 사람에게 매번 다시 켜게 하면 켜 둔 뜻이 없다 — 홈 화면
      // 앱으로 쓰는 사람이 이 칸의 진짜 손님이라 더욱 그렇다.
      var keep = form.querySelector('[data-keep-signed-in]');
      var keepKey = 'KEEP_SIGNED_IN_' + location.hostname;

      if (keep && readLocal(keepKey) === '1') {
        keep.checked = true;
      }

      // 제출을 막지 않는다 — 적어 두기만 하고 폼은 그대로 나간다.
      form.addEventListener('submit', function () {
        try {
          if (check.checked && id.value) {
            window.localStorage.setItem(key, id.value);
          } else {
            window.localStorage.removeItem(key);
          }

          if (keep && keep.checked) {
            window.localStorage.setItem(keepKey, '1');
          } else {
            window.localStorage.removeItem(keepKey);
          }
        } catch (e) {
          // 사생활 보호 모드다. 기억하지 못할 뿐 로그인은 그대로 된다.
        }
      });
    },
  };

  // ── 소셜 단추를 누른 뒤 ─────────────────────────────────
  //
  // 누르면 서버가 게이트웨이에서 인가 주소를 받아 공급자로 보내기까지
  // 화면이 그대로라, 사람이 다시 누르거나 새로고침한다. 누른 단추는
  // 「…으로 이동하는 중」과 도는 표시로 바꾸고 나머지는 잠근다.
  //
  // 문서에서 한 번만 듣는다 — 로그인·가입 신청 두 화면에 다 있고,
  // 향상된 이동으로 들어와도 따로 붙일 것이 없다. 표시는 class 와 글자뿐이라
  // 향상된 이동으로 로그인 화면에 되돌아오면 서버 마크업으로 저절로 걷힌다.
  var SOCIAL_RETRY_MS = 15000;

  window.jsiniSocial = {
    /** 단추 하나를 「이동하는 중」으로. 이미 그렇다면 거짓. */
    start: function (btn) {
      var group = btn.closest('.jsini-social');

      if (!group || group.classList.contains('is-busy')) return false;

      var label = btn.querySelector('.jsini-social__label');

      group.classList.add('is-busy');
      group.setAttribute('aria-busy', 'true');
      btn.classList.add('is-busy');

      if (label) {
        label.dataset.socialIdle = label.textContent;
        label.textContent = btn.getAttribute('data-social-busy') || label.textContent;
      }

      // 공급자가 끝내 답하지 않으면 다시 누를 길은 열어 준다.
      group.socialTimer = setTimeout(function () {
        window.jsiniSocial.reset(group);
      }, SOCIAL_RETRY_MS);

      return true;
    },

    /** 문서의 소셜 단추를 처음 모양으로. */
    reset: function (group) {
      var groups = group ? [group] : document.querySelectorAll('.jsini-social.is-busy');

      for (var i = 0; i < groups.length; i++) {
        var g = groups[i];
        var busy = g.querySelectorAll('.jsini-social__btn.is-busy');

        clearTimeout(g.socialTimer);
        g.classList.remove('is-busy');
        g.removeAttribute('aria-busy');

        for (var j = 0; j < busy.length; j++) {
          var label = busy[j].querySelector('.jsini-social__label');

          busy[j].classList.remove('is-busy');

          if (label && label.dataset.socialIdle !== undefined) {
            label.textContent = label.dataset.socialIdle;
            delete label.dataset.socialIdle;
          }
        }
      }
    },
  };

  document.addEventListener('click', function (e) {
    var btn = e.target.closest && e.target.closest('a.jsini-social__btn[data-social-busy]');

    if (!btn) return;

    // 새 탭으로 여는 누름은 이 화면이 떠나지 않는다.
    if (e.button !== 0 || e.ctrlKey || e.metaKey || e.shiftKey || e.altKey) return;

    // 두 번째 누름은 삼킨다. 먼저 보낸 state 쿠키를 새것이 덮어 앞의 왕복이 실패한다.
    if (!window.jsiniSocial.start(btn)) e.preventDefault();
  });

  // 공급자 화면에서 [뒤로] 오면 브라우저가 떠날 때의 화면(bfcache)을 그대로 보인다.
  window.addEventListener('pageshow', function (e) {
    if (e.persisted) window.jsiniSocial.reset();
  });

  /**
   * 문서에 있는 공지 팝업을 모두 살린다.
   *
   * [인라인 <script> 가 있는데 왜 또 훑나]
   *
   * 그 스크립트는 **문서가 파싱될 때만** 돈다. Blazor 의 향상된 이동
   * (enhanced navigation)으로 로그인 화면에 들어오면 문서가 새로 파싱되지
   * 않아 그 길이 없다. 그때는 이 훑기가 받는다. `init` 이 두 번 불려도
   * 한 번만 듣는다.
   */
  function scanNotices() {
    var nodes = document.querySelectorAll('[data-jsini-notice]');

    for (var i = 0; i < nodes.length; i++) window.jsiniNotice.init(nodes[i]);

    // 로그인 폼도 같은 길로 받는다. 인라인 <script> 가 먼저 살리지만,
    // 향상된 이동으로 들어오면 그 줄이 돌지 않는다.
    var forms = document.querySelectorAll('[data-jsini-login]');

    for (var f = 0; f < forms.length; f++) window.jsiniLogin.init(forms[f]);
  }

  if (document.readyState === 'loading') {
    document.addEventListener('DOMContentLoaded', hookNotices);
  } else {
    hookNotices();
  }

  function hookNotices() {
    scanNotices();

    // `Blazor` 는 blazor.web.js 가 실린 뒤에 생긴다 — 이 파일은 <head> 에서
    // 그보다 먼저 도므로 여기서 붙인다.
    if (window.Blazor && window.Blazor.addEventListener) {
      window.Blazor.addEventListener('enhancedload', scanNotices);
    }
  }

  /**
   * 토스트를 옆으로 쓸면 **기다리지 않고 바로 걷힌다.**
   *
   * [왜 필요한가]
   *
   * 알림은 5초, 실패는 60초를 머문다(`Toasts`). 다 읽은 뒤의 남은 시간은
   * 쓸모가 없는데 치우려면 오른쪽 위 닫기 단추를 정확히 눌러야 하고,
   * 그 단추가 손가락보다 작아 휴대폰에서는 두어 번 빗나간다. 그래서 대개
   * 그냥 기다리게 되고, 넷까지 쌓이면(`MaxToastCount`) 아래 것이 가린다.
   *
   * [치우는 일은 우리가 하지 않는다]
   *
   * 다 쓸고 나서 부르는 것은 **그 닫기 단추**다. DOM 에서 직접 지우면
   * DevExpress 의 목록에는 그대로 남아 상한(`MaxToastCount`)이 어긋나고,
   * 그쪽 타이머가 나중에 없는 것을 지우려 든다. 그래서 닫기 단추가 없는
   * 토스트는 **아예 끌리지 않게** 한다 — 끌 수는 있는데 안 없어지는 것이
   * 제일 나쁘다.
   *
   * [손가락과 펜만 받는다]
   *
   * 실패 문구는 끌어서 고르고 복사하는 것이 쓰임새다(`Toasts` 머리말).
   * 마우스 끌기까지 가로채면 그것이 막힌다.
   *
   * [끌고 난 뒤의 click 은 삼킨다]
   *
   * 쓸고 손을 떼면 브라우저가 click 을 하나 더 준다. 그대로 두면 눌린 것으로
   * 보여 DevExpress 가 그 토스트를 **영영 붙들고**(`FreezeOnClick`) 아래
   * 표시도 멈춘다 — 되돌아온 토스트가 다시는 안 걷히는 것이다. 문서에서
   * 잡기(capture)로 먼저 받아 끊는다.
   */

  /** 누름과 끌기를 가르는 거리. 이보다 적게 움직인 것은 누름이다. */
  var SWIPE_START = 8;

  /** 손을 뗐을 때 치우는 거리. 모자라면 제자리로 돌아간다. */
  var SWIPE_AWAY = 56;

  /** 다 흐려지는 거리. 얼마나 갔는지를 투명도로도 보여 준다. */
  var SWIPE_FADE = 160;

  /** 되돌아가거나 날아가는 데 걸리는 밀리초. app.css 의 transition 과 같다. */
  var SWIPE_SETTLE = 180;

  /** 지금 끌고 있는 것. `{ el, id, x, y, dx, moved }` 또는 `null`. */
  var swiping = null;

  /** 끌고 난 뒤 따라오는 click 하나를 삼킬 차례인가. */
  var swallowClick = false;

  /** 그 토스트를 닫는 단추. 없으면 `null` — 그러면 끌지 않는다. */
  function toastCloseButton(toast) {
    return toast.querySelector('.dxbl-toast-close-btn')
        || toast.querySelector('.dxbl-toast-close button');
  }

  /**
   * 손가락을 따라간다. 그리는 것은 여기서만 한다.
   *
   * 받는 `dx` 는 <b>눈에 보이는 거리</b>다(아래 `swipeAt`). 확대한
   * 동안에는 판이 `1/배율` 로 줄어 있어서, 그 안쪽에서 1px 을 옮기면
   * 화면에서도 꼭 1px 이 움직인다 — 그래서 여기서 다시 고칠 것이 없다.
   */
  function swipeDraw(el, dx) {
    el.style.transform = 'translateX(' + dx + 'px)';
    el.style.opacity = String(Math.max(0, 1 - Math.abs(dx) / SWIPE_FADE));
  }

  /**
   * 누름이 시작한 자리에서 <b>눈에 보이는 거리</b>로 얼마나 갔나.
   *
   * `clientX` 는 레이아웃 뷰포트의 CSS px 이라, 확대한 동안에는 같은
   * 손가락 거리가 <b>배율만큼 작은 수</b>로 온다. 그대로 재면 2.5 배로
   * 키워 놓은 화면에서는 치우는 데 손가락이 2.5 배 멀리 가야 한다.
   */
  function swipeAt(now, from) {
    return (now - from) * toastScale;
  }

  /** 우리가 적은 것을 걷는다. 판이 그리던 그림으로 돌아간다. */
  function swipeClear(el) {
    el.classList.remove('jsini-toast-swipe--dragging');
    el.classList.remove('jsini-toast-swipe--settling');
    el.style.transform = '';
    el.style.opacity = '';
  }

  /** 모자라게 갔다 — 제자리로 돌려놓는다. */
  function swipeSettle(el) {
    el.classList.remove('jsini-toast-swipe--dragging');
    el.classList.add('jsini-toast-swipe--settling');
    swipeDraw(el, 0);

    window.setTimeout(function () { swipeClear(el); }, SWIPE_SETTLE);
  }

  /** 충분히 갔다 — 마저 날려 보내고 나서 닫기 단추를 누른다. */
  function swipeAway(el, dx) {
    var out = (dx < 0 ? -1 : 1) * (el.offsetWidth + 32);

    el.classList.remove('jsini-toast-swipe--dragging');
    el.classList.add('jsini-toast-swipe--settling');
    el.style.transform = 'translateX(' + out + 'px)';
    el.style.opacity = '0';

    window.setTimeout(function () {
      var close = toastCloseButton(el);

      // 우리가 누르는 것은 삼키지 않는다. 쓸고 난 뒤 진짜 click 이 오지
      // 않는 경우(손가락이 창 밖에서 떨어지는 등)에 표가 남아 있을 수 있다.
      swallowClick = false;

      if (close) close.click();
    }, SWIPE_SETTLE);
  }

  document.addEventListener('pointerdown', function (e) {
    // 마우스는 그대로 둔다(머리말). 두 번째 손가락도 받지 않는다.
    if (e.pointerType === 'mouse' || !e.isPrimary) return;

    var toast = e.target && e.target.closest
      ? e.target.closest('.dxbl-toast')
      : null;

    if (!toast || !toastCloseButton(toast)) return;

    // 닫기 단추 위에서 시작한 것은 그 단추의 일이다.
    if (e.target.closest('.dxbl-toast-close')) return;

    swiping = { el: toast, id: e.pointerId, x: e.clientX, y: e.clientY, dx: 0, moved: false };
  }, true);

  document.addEventListener('pointermove', function (e) {
    if (!swiping || e.pointerId !== swiping.id) return;

    var dx = swipeAt(e.clientX, swiping.x);
    var dy = swipeAt(e.clientY, swiping.y);

    if (!swiping.moved) {
      // 세로로 먼저 갔으면 스크롤이다 — 이번 누름은 놓아 준다.
      if (Math.abs(dy) >= SWIPE_START && Math.abs(dy) > Math.abs(dx)) {
        swiping = null;
        return;
      }

      if (Math.abs(dx) < SWIPE_START) return;

      swiping.moved = true;
      swiping.el.classList.add('jsini-toast-swipe--dragging');
    }

    swiping.dx = dx;
    swipeDraw(swiping.el, dx);
  }, true);

  document.addEventListener('pointerup', function (e) {
    if (!swiping || e.pointerId !== swiping.id) return;

    var held = swiping;

    swiping = null;

    // 안 움직였으면 그냥 누른 것이다. 붙들어 두는 것은 그쪽 일이다.
    if (!held.moved) return;

    swallowClick = true;

    if (Math.abs(held.dx) >= SWIPE_AWAY) swipeAway(held.el, held.dx);
    else swipeSettle(held.el);
  }, true);

  // 브라우저가 가져간 경우(세로 스크롤로 넘어감 · 전화가 옴). 그림만 되돌린다.
  document.addEventListener('pointercancel', function (e) {
    if (!swiping || e.pointerId !== swiping.id) return;

    var held = swiping;

    swiping = null;

    if (held.moved) swipeSettle(held.el);
  }, true);

  // 끌고 난 뒤의 click 하나. **아래 「멈춘다」 보다 먼저 등록되어 있어야**
  // 그쪽까지 함께 끊긴다(`stopImmediatePropagation`).
  document.addEventListener('click', function (e) {
    if (!swallowClick) return;

    swallowClick = false;

    var toast = e.target && e.target.closest
      ? e.target.closest('.dxbl-toast')
      : null;

    if (!toast) return;

    e.preventDefault();
    e.stopImmediatePropagation();
    e.stopPropagation();
  }, true);

  /**
   * 토스트를 누르면 **남은 시간 표시도 함께 멈춘다.**
   *
   * [왜 필요한가]
   *
   * 토스트는 저절로 걷히고(알림 5초 · 실패 60초) 그때까지 남은 시간을
   * 막대와 초로 보여 준다(app.css 의 「토스트의 남은 시간」). 그런데
   * DevExpress 는 **한 번 눌린 토스트를 닫지 않는다**(`FreezeOnClick`) —
   * 더 봐야 할 때 붙들어 두라고 있는 장치다. 그림만 계속 줄면 0 초가 된
   * 뒤에도 토스트가 그대로 있어 **화면이 거짓말을 한다.**
   *
   * [잡는 자리]
   *
   * 토스트는 회로가 그때그때 만들어 넣으므로 **문서에서 받는다.** 붙이는
   * 일은 클래스 하나뿐이고, 멈추는 것은 CSS 가 한다. 잡기(capture)로 듣는
   * 것은 부품이 도중에 사건을 삼켜도 이 표시는 붙어야 하기 때문이다.
   */
  document.addEventListener('click', function (e) {
    var toast = e.target && e.target.closest
      ? e.target.closest('.jsini-toast-time')
      : null;

    if (toast) toast.classList.add('jsini-toast-time--held');
  }, true);

  /**
   * 토스트를 <b>보이는 화면 안</b>에 세운다.
   *
   * [무엇이 안 보였나]
   *
   * 판은 화면에 붙어 있다(`MainLayout` 의 `StickToViewport` → `position:
   * fixed`). 그런데 `fixed` 가 붙잡는 것은 **레이아웃 뷰포트**고 사람이
   * 보고 있는 것은 **비주얼 뷰포트**다. 손가락으로 확대했을 때 ·
   * 휴대폰 주소창이 드나들 때 · 화면 자판이 올라왔을 때 둘이 갈라지고,
   * 그때 「오른쪽 아래」 토스트는 보이는 자리 **밖**에 뜬다. 스크롤해서
   * 찾아가야 보이므로 사람에게는 **아무 일도 안 일어난 것**으로 보인다.
   *
   * [하는 일은 칸 넷을 적는 것뿐이다]
   *
   * 보이는 자리가 레이아웃 뷰포트 안쪽으로 얼마나 들어와 있는지를 네
   * 방향으로 재어 `--jsini-toast-inset-*` 에 적는다. 그것을 읽어 판을
   * 옮기는 일은 app.css 가 한다(「토스트는 「보이는 화면」 안에 선다」).
   * **사람이 고른 자리는 건드리지 않는다** — 그 자리를 재는 기준만
   * 「창」에서 「보이는 곳」으로 바뀐다.
   *
   * 확대한 동안에는 배율도 함께 적고 표(`jsini-toast-zoomed`)를 붙인다.
   * 300px 짜리 토스트가 2.5 배 화면에서 750px 를 먹어 가로로 넘치기
   * 때문이다.
   *
   * [판을 직접 찾지 않는다]
   *
   * 토스트 판은 회로가 그때그때 만들어 넣고 화면을 옮길 때 갈릴 수 있다.
   * 뿌리(`<html>`)에 적어 두면 **그다음에 생기는 판도 그대로 읽는다** —
   * 요소를 붙들어 두면 갈린 뒤로는 옛 것에만 적히고, 오류는 나지 않는데
   * 자리만 안 맞는 상태가 된다.
   */

  /** 판이 읽는 칸 넷. 이름은 app.css 와 짝이다. */
  var TOAST_INSETS = ['top', 'right', 'bottom', 'left'];

  /** 확대한 동안에만 붙이는 표. app.css 가 이것으로 크기를 되돌린다. */
  var TOAST_ZOOMED = 'jsini-toast-zoomed';

  /** 지금 판이 줄어 있는 배율(1 이면 그대로). 쓸어 치우기가 읽는다. */
  var toastScale = 1;

  /** 다음 그림에 한 번만 다시 잰다 — 확대·밀기는 초당 수십 번 온다. */
  var toastFitPending = false;

  function toastFit() {
    toastFitPending = false;

    var vv = window.visualViewport;
    var root = document.documentElement;

    // 비주얼 뷰포트를 모르는 브라우저는 그냥 둔다. 칸이 비어 있으면
    // app.css 의 기본값(0)이 살아나 고치기 전과 똑같이 움직인다.
    if (!vv || !root) return;

    // **스크롤막대를 뺀 크기**여야 한다. 보이는 자리(`visualViewport`)도 그것을
    // 빼고 세므로, `innerWidth` 로 재면 막대 두께만큼이 늘 어긋남으로 잡혀
    // 확대하지 않았는데도 토스트가 10px 옆으로 선다(재어 확인했다).
    var layoutW = root.clientWidth;
    var layoutH = root.clientHeight;

    // `<head>` 에서 처음 돌 때는 아직 0 이다. 그때 적으면 그 어긋남이 그대로
    // 굳는다 — 다시 잴 일이 없기 때문이다. 아래 `DOMContentLoaded` 가 곧 부른다.
    if (layoutW <= 0 || layoutH <= 0) {
      return;
    }

    var inset = {
      top: vv.offsetTop,
      left: vv.offsetLeft,
      right: layoutW - vv.offsetLeft - vv.width,
      bottom: layoutH - vv.offsetTop - vv.height
    };

    for (var i = 0; i < TOAST_INSETS.length; i++) {
      var side = TOAST_INSETS[i];

      // 음수는 적지 않는다. 브라우저마다 반올림이 조금씩 달라 1px 쯤
      // 넘치는 값이 오는데, 그대로 적으면 토스트가 오히려 밖으로 나간다.
      root.style.setProperty(
        '--jsini-toast-inset-' + side,
        Math.max(0, Math.round(inset[side])) + 'px');
    }

    toastScale = vv.scale > 0 ? vv.scale : 1;

    root.style.setProperty('--jsini-toast-scale', String(1 / toastScale));

    // 0.01 은 반올림 여유다. 확대하지 않았는데 1.0000001 이 오는 브라우저가
    // 있고, 그때 표를 붙이면 확대한 적도 없는 화면이 래스터 층으로 올라간다.
    root.classList.toggle(TOAST_ZOOMED, Math.abs(toastScale - 1) > 0.01);
  }

  function toastFitSoon() {
    if (toastFitPending) return;

    toastFitPending = true;

    window.requestAnimationFrame(toastFit);
  }

  if (window.visualViewport) {
    // 확대·밀기는 `scroll`, 주소창과 화면 자판은 `resize` 로 온다.
    window.visualViewport.addEventListener('resize', toastFitSoon);
    window.visualViewport.addEventListener('scroll', toastFitSoon);
  }

  // 창 크기가 바뀌면 레이아웃 뷰포트도 바뀐다 — 칸은 그 둘의 차이다.
  window.addEventListener('resize', toastFitSoon);
  window.addEventListener('orientationchange', toastFitSoon);

  // **첫 셈은 여기서 끝난다.** 이 파일은 `<head>` 에서 도는데 그때는 `<html>`
  // 의 크기가 아직 0 이라 위에서 되돌아 나간다.
  document.addEventListener('DOMContentLoaded', toastFitSoon);
  window.addEventListener('load', toastFitSoon);

  toastFitSoon();

  /**
   * 창 안에서 초점이 갈 수 있는 것들. 감춰 둔 공지의 첨부 링크는 뺀다 —
   * 넣으면 Tab 이 보이지 않는 링크를 지나간다.
   */
  function focusables(card) {
    var all = card.querySelectorAll(
      'a[href], button:not([disabled]), input:not([disabled]), [tabindex]:not([tabindex="-1"])');
    var out = [];

    for (var i = 0; i < all.length; i++) {
      if (all[i].hidden || all[i].offsetParent === null) continue;

      out.push(all[i]);
    }

    return out;
  }

  /** `NodeList` 를 배열로. `Array.from` 은 옛 브라우저에 없다. */
  function toArray(nodes) {
    var out = [];

    for (var i = 0; i < nodes.length; i++) out.push(nodes[i]);

    return out;
  }

  /**
   * 열쇠 목록을 사전으로 읽는다. 없는 열쇠는 `null` 로 담는다 —
   * 칸을 빼면 받는 쪽이 「없다」와 「안 읽었다」를 구분할 수 없다.
   */
  function readAll(read, keys) {
    var out = {};

    if (!keys) return out;

    for (var i = 0; i < keys.length; i++) {
      out[keys[i]] = read(keys[i]);
    }

    return out;
  }

  /**
   * 저장소를 읽는다. **못 읽어도 던지지 않는다.**
   *
   * 사생활 보호 모드나 서드파티 차단 설정에서는 `sessionStorage` 에
   * 손대는 것만으로 던진다. 한 열쇠 때문에 나머지 넷까지 잃으면 안 되므로
   * 열쇠마다 각자 막는다. 못 읽은 것은 `null` 이고, 그 뜻은 받는 쪽이 정한다.
   */
  function readSession(key) {
    try { return window.sessionStorage.getItem(key); } catch (e) { return null; }
  }

  function readLocal(key) {
    try { return window.localStorage.getItem(key); } catch (e) { return null; }
  }

  /**
   * 세션 저장소에서 지운다. 못 지워도 넘어간다 — 위와 같은 이유다.
   * 쓰는 곳은 `jsiniNotice.init`(로그인 뒤 공지의 닫힘 표시 지우기) 하나다.
   */
  function forget(keys) {
    if (!keys) return;

    for (var i = 0; i < keys.length; i++) {
      try { window.sessionStorage.removeItem(keys[i]); } catch (e) { /* 위와 같다 */ }
    }
  }
})();

/**
 * 본문을 내려 읽는 동안 뜨는 「위로 가기」 단추.
 *
 * [이 파일은 <head> 에서 동기로 돈다]
 *
 * 그래서 **여기서 `document.body` 를 만지면 안 된다** — 아직 없다(`null`).
 * 한동안 이 자리에서 `MutationObserver.observe(document.body, …)` 를 불렀고,
 * 그것이 쪽을 열 때마다 `TypeError` 로 던졌다. 던진 자리가 파일 맨 끝이라
 * 겉으로는 아무 일도 없어 보였는데, **다시 거는 그물이 통째로 죽어 있었다** —
 * 걸리는 길이 `DOMContentLoaded` 하나로 줄고, 그 순간 본문이 아직 없는
 * 화면(로그인 — `BareLayout` 이라 `.jsini-shell__content` 가 없다)에서는
 * 단추가 영영 안 떴다.
 *
 * [그래서 요소를 찾아 걸지 않는다]
 *
 * 구르기(`scroll`)는 거품이 일지 않지만 **잡기 단계(capture)는 탄다.**
 * 문서에 한 번 걸어 두면 본문이 언제 생기든, Blazor 가 그것을 몇 번
 * 갈아 끼우든 그대로 받는다 — 걸 때를 고를 일도, 다시 걸 일도 없다.
 *
 * 누름도 같은 수로 받는다. 단추에 `onclick` 글자를 적어 두는 길도 있었지만,
 * 그쪽은 내용보안정책(CSP)을 조이는 날 조용히 죽는다.
 *
 * [구르는 것이 본문 하나가 아니다 — 책상에서 안 뜨던 까닭 (2026-10-11)]
 *
 * 한동안 `.jsini-shell__content` 가 구를 때만 뜨게 두었다. 그런데 업무 화면의
 * 기본 꼴(`CommCont`)에서 **그 상자는 아예 안 구른다** — app.css 가
 * `overflow: hidden` 으로 묶어 두고, 조건 줄은 위에 붙박이고 **자료 판만
 * 제 안에서 구르기** 때문이다(DevExpress 의 `.dxbl-scroll-viewer-content`).
 * 휴대폰에서는 카드 목록이 그 셈을 뒤집어 쪽이 구르므로 단추가 떴고,
 * 책상에서는 **같은 화면이 한 번도 안 떴다.** 재어 확인한 값: 표 안을 900px
 * 내려도 `content.scrollTop` 은 0 이고 `scrollHeight` 가 `clientHeight` 와 같다.
 *
 * 그래서 **본문 안에서 구른 상자를 그대로 받는다.** 본문 자신이든 그 안의
 * 판이든, 마지막으로 구른 것 하나를 들고 있다가 그것을 맨 위로 올린다.
 *
 * 다만 아무 상자나 받지는 않는다 — 본문 높이의 **절반은 되어야** 한다
 * (`MIN_RATIO`). 긴 글 옆의 작은 기록 칸처럼 한 뼘짜리 상자가 구른 것으로
 * 단추가 뜨면, 눌렀을 때 **화면은 그대로이고 보이지도 않는 칸만 올라간다.**
 *
 * [화면을 옮기면 들고 있던 상자를 놓는다]
 *
 * 그 판은 다음 화면에서 DOM 에 없다(`isConnected === false`). 그대로 두면
 * 단추가 뜬 채 남아 **아무 일도 안 하는 단추**가 되므로, 본문의 자식이
 * 바뀌는 것을 보고 놓는다 — 지켜보는 범위는 본문의 **바로 아래 한 겹**뿐이라
 * (`childList`, `subtree` 없음) 표가 제 안을 다시 그리는 것에는 안 걸린다.
 * 거는 때도 **처음 구른 뒤**다 — 이 파일이 도는 시점에 본문은 아직 없다.
 */
(function () {
  var BOX = '.jsini-shell__content';
  var BTN = 'jsiniScrollToTop';

  /** 이만큼 내려왔을 때부터 뜬다. 한 화면 남짓이라, 조금 구른 것으로는 안 뜬다. */
  var THRESHOLD = 300;

  /** 본문 높이의 이만큼은 되어야 「화면을 구르는 상자」로 친다. */
  var MIN_RATIO = 0.5;

  /** 본문을 두 번 지켜보지 않으려고 그 요소에 적어 두는 표시. */
  var WATCHED = '__jsiniScrollTopWatched';

  /** 마지막으로 구른 상자. 본문 자신일 수도, 그 안의 자료 판일 수도 있다. */
  var box = null;

  function sync() {
    var btn = document.getElementById(BTN);
    if (!btn) return;

    // AI 에이전트 대화(/site/ai/chat) 화면에서는 위로 가기 단추를 띄우지 않는다.
    if (document.querySelector('.site-ai-chat')) {
      btn.classList.remove('is-visible');
      return;
    }

    // 떠난 「화면 유지」 화면의 상자는 DOM 에 남아 있다 — 그것을 들고 있으면 안 보이는 화면을 올리는 단추가 뜬다.
    var live = !!box && box.isConnected && !box.closest('.jsini-shell__content--parked');
    btn.classList.toggle('is-visible', live && box.scrollTop > THRESHOLD);
  }

  /** 본문 안의 판이 **화면을 대신 구르는** 그 판인가. */
  function isMainScroller(el, content) {
    return el.clientHeight >= content.clientHeight * MIN_RATIO;
  }

  /** 화면이 바뀌는 것을 본다(위 머리말 「화면을 옮기면」). */
  function watch(content) {
    if (!content || content[WATCHED] || typeof MutationObserver !== 'function') return;

    content[WATCHED] = true;

    new MutationObserver(function () {
      if (box && !box.isConnected) box = null;

      sync();
    }).observe(content, { childList: true, attributes: true, attributeFilter: ['class'] });
  }

  document.addEventListener('scroll', function (e) {
    var el = e.target;
    if (!el || el.nodeType !== 1 || !el.closest) return;

    // 본문 자신도 `closest` 에 걸린다 — 쪽이 구르는 화면(휴대폰의 카드 목록 ·
    // 아직 안 옮긴 화면)이 그쪽이다.
    var content = el.closest(BOX);
    if (!content) return;

    // AI 에이전트 대화 화면이거나 그 안의 스크롤은 단추를 띄우지 않는다.
    if (content.querySelector('.site-ai-chat') || el.closest('.site-ai-chat')) return;

    if (el !== content && !isMainScroller(el, content)) return;

    watch(content);
    box = el;
    sync();
  }, { capture: true, passive: true });

  document.addEventListener('click', function (e) {
    // 그림(`<span>`)이 눌리므로 단추 자신까지 거슬러 올라간다.
    var btn = e.target && e.target.closest ? e.target.closest('#' + BTN) : null;
    if (!btn) return;

    var target = box && box.isConnected ? box : document.querySelector(BOX);
    if (!target) return;

    // **움직임을 줄여 달라고 한 사람에게는 미끄러뜨리지 않는다.** 그 설정은
    // 멀미·어지럼 때문에 켜는 것이고, 화면 몇 쪽이 한꺼번에 흐르는 것이
    // 이 포털에서 가장 크게 움직이는 자리다.
    var still = window.matchMedia && window.matchMedia('(prefers-reduced-motion: reduce)').matches;

    target.scrollTo({ top: 0, behavior: still ? 'auto' : 'smooth' });
  });
})();


/**
 * ── 스크롤에 따른 상단 헤더 자동 숨김 / 복원 ────────────────────
 *
 * 내리면 헤더(.jsini-header)와 그 아래 탭 줄(.jsini-tabs)을 함께 숨겨 세로 공간을
 * 내주고, 올리면 되돌린다(접는 일은 app.css 의 jsini-shell--header-hidden 이 한다).
 *
 * **사람이 굴린 것에만 반응한다.** `scrollTop` 은 사람 손 말고도 바뀐다 —
 * 로그처럼 아래로 자라는 내용, 스크롤 고정(scroll anchoring), 바닥에서 상자가
 * 커질 때의 끌어당김(clamp), 그리고 **헤더를 숨기고 꺼내는 일 자체**가 본문
 * 높이를 (헤더 + 탭 줄만큼) 바꾼다. 그것까지 받으면 숨김 → 본문이 커져 위치가 당겨짐 →
 * 「올렸다」로 읽혀 복원 → … 으로 헤더가 깜빡이며 끝없이 오르내린다.
 * 그래서 세 겹으로 거른다.
 *   1) 휠·터치·키·스크롤 막대 누름이 막 있었을 때만 방향을 읽는다.
 *   2) 상자의 `scrollHeight`·`clientHeight` 가 지난번과 다르면 내용이 바뀐
 *      것이므로 기준만 새로 잡고 넘어간다.
 *   3) 헤더를 바꾼 직후 전환(0.25s) 동안은 방향을 읽지 않는다.
 *
 * **휴대폰에서는 문서 자체도 구른다.** 셸이 100vh 인데 주소창이 펴져 있으면
 * 보이는 높이가 그보다 작아 문서가 주소창만큼(60px 남짓) 구르고, 그 위치는
 * 늘 「상단 근처」라 본문을 내릴 때마다 헤더를 되살렸다. 셸이 있으면 문서
 * 스크롤은 보지 않는다. 휴대폰 폭에서 사용자가 이 기능을 끄면 셸에
 * jsini-shell--autohide-mobile-off 가 붙는다(환경설정 · MainLayout.ShellCss).
 *
 * **본문 상자(`.jsini-shell__content`) 자신이 구를 때만 반응한다.** 그 안의 표처럼
 * 높이를 남은 자리에 맞춰 받는 상자를 함께 받으면, 숨김 → 본문이 커짐 → 표가
 * 길어져 위치가 당겨짐 → 다시 보임 → 표가 줄어듦 … 으로 헤더가 오르내린다.
 */
(function () {
  var SHELL = '.jsini-shell';
  var BOX = '.jsini-shell__content';
  var HIDDEN_CLASS = 'jsini-shell--header-hidden';
  var MOBILE_OFF_CLASS = 'jsini-shell--autohide-mobile-off';
  var MOBILE_QUERY = '(max-width: 767px)';

  /** 헤더 높이 남짓 내려왔을 때부터 숨김을 허용한다. 상단 근처에서는 늘 보인다. */
  var SCROLL_THRESHOLD = 60;

  /** 미세한 손떨림이나 터치 떨림으로 헤더가 깜빡이지 않게 하는 최소 이동 거리 (px). */
  var DELTA_THRESHOLD = 5;

  /** 휠·키 입력 뒤 이만큼은 사람이 굴린 것으로 친다 (ms). 부드러운 굴림이 이어지는 시간. */
  var INPUT_WINDOW = 400;

  /** 손을 뗀 뒤에도 관성으로 구르는 시간 (ms). */
  var MOMENTUM_WINDOW = 1200;

  /** 헤더를 바꾼 뒤 격자 전환(app.css 0.25s)이 끝날 때까지 방향을 읽지 않는다 (ms). */
  var TOGGLE_SETTLE = 350;

  /** 상자마다 지난번 위치와 크기를 적어 두는 자리. */
  var STATE = '__jsiniHeaderScrollState';

  /** 다음 그림에서 살필 상자들. 같은 그림에 둘이 구르면 앞엣것만 받던 것을 둘 다 받는다. */
  var pending = [];
  var inputUntil = 0;
  var pointerDown = false;
  var touching = false;
  var settleUntil = 0;

  function now() {
    return (window.performance && performance.now) ? performance.now() : Date.now();
  }

  function markInput(ms) {
    var t = now() + ms;
    if (t > inputUntil) inputUntil = t;
  }

  function isUserScrolling() {
    return pointerDown || touching || now() < inputUntil;
  }

  var SCROLL_KEYS = {
    ArrowUp: 1, ArrowDown: 1, PageUp: 1, PageDown: 1, Home: 1, End: 1, ' ': 1, Spacebar: 1
  };

  window.addEventListener('wheel', function () { markInput(INPUT_WINDOW); }, { capture: true, passive: true });
  window.addEventListener('keydown', function (e) {
    if (SCROLL_KEYS[e.key]) markInput(INPUT_WINDOW);
  }, { capture: true, passive: true });
  window.addEventListener('touchstart', function () { touching = true; }, { capture: true, passive: true });
  window.addEventListener('touchend', function () { touching = false; markInput(MOMENTUM_WINDOW); }, { capture: true, passive: true });
  window.addEventListener('touchcancel', function () { touching = false; markInput(MOMENTUM_WINDOW); }, { capture: true, passive: true });
  // 스크롤 막대 끌기. 터치에서 오는 pointer 는 위 touch 쪽이 맡는다.
  window.addEventListener('pointerdown', function (e) {
    if (e.pointerType === 'mouse' || e.pointerType === 'pen') pointerDown = true;
  }, { capture: true, passive: true });
  window.addEventListener('pointerup', function () { pointerDown = false; markInput(INPUT_WINDOW); }, { capture: true, passive: true });
  window.addEventListener('pointercancel', function () { pointerDown = false; }, { capture: true, passive: true });

  function isDrawerOrMenuOpen() {
    if (document.querySelector('.jsini-user__menu')) return true;
    if (document.querySelector('.jsini-user__face.is-on')) return true;
    if (document.querySelector('.jsini-shell--nav-open')) return true;
    if (document.querySelector('.jsini-note-scrim--on')) return true;
    if (document.querySelector('.jsini-theme-drawer--on')) return true;
    if (document.querySelector('.jsini-right-drawer--open')) return true;
    if (document.querySelector('.jsini-ai-drawer--open')) return true;
    if (document.querySelector('.jsini-quick-drawer--open')) return true;
    return false;
  }

  function setHidden(shell, hidden) {
    if (!shell) shell = document.querySelector(SHELL);
    if (!shell || shell.classList.contains(HIDDEN_CLASS) === hidden) return;

    shell.classList.toggle(HIDDEN_CLASS, hidden);
    settleUntil = now() + TOGGLE_SETTLE;
  }

  function isOffOnThisScreen(shell) {
    return shell.classList.contains(MOBILE_OFF_CLASS)
      && !!window.matchMedia && window.matchMedia(MOBILE_QUERY).matches;
  }

  function handleScroll(scroller) {
    if (!scroller) return;

    var shell = document.querySelector(SHELL);
    if (!shell) return;

    var top = Math.max(0, scroller.scrollTop || 0);
    var sh = scroller.scrollHeight;
    var ch = scroller.clientHeight;

    var prev = scroller[STATE];
    scroller[STATE] = { top: top, sh: sh, ch: ch };

    // AI 에이전트 대화 화면 · 메뉴/서랍이 열려 있는 동안 · 휴대폰에서 이 기능을 끈 사람에게는 헤더를 숨기지 않는다.
    if (document.querySelector('.site-ai-chat') || isDrawerOrMenuOpen() || isOffOnThisScreen(shell)) {
      setHidden(shell, false);
      return;
    }

    // 상단 근처에서는 누가 굴렸든 늘 보인다 — 보이는 쪽으로는 되먹임이 생기지 않는다.
    if (top <= SCROLL_THRESHOLD) {
      setHidden(shell, false);
      return;
    }

    // 아래부터는 방향을 읽는 일이라 위 머리말의 세 겹을 지난 것만 받는다.
    if (!prev) return;
    if (prev.sh !== sh || prev.ch !== ch) return;
    if (now() < settleUntil) return;
    if (!isUserScrolling()) return;

    // 숨겨서 본문이 커지면 굴릴 것이 없어질 수 있다 — 그때 꺼내면 다시 굴릴 것이
    // 생겨 오르내리므로, 이 판정은 숨김을 꺼내는 데 쓰지 않는다.
    if (sh <= ch + 20) return;

    var delta = top - prev.top;
    if (Math.abs(delta) < DELTA_THRESHOLD) {
      // 기준을 잃지 않도록 조금씩 움직인 것은 누적해서 본다.
      scroller[STATE].top = prev.top;
      return;
    }

    setHidden(shell, delta > 0);
  }

  function schedule(scroller) {
    if (pending.indexOf(scroller) >= 0) return;
    pending.push(scroller);
    if (pending.length > 1) return;
    window.requestAnimationFrame(function () {
      var list = pending;
      pending = [];
      for (var i = 0; i < list.length; i++) handleScroll(list[i]);
    });
  }

  document.addEventListener('scroll', function (e) {
    var el = e.target;
    if (!el || el.nodeType !== 1 || !el.closest) return;

    // 본문 상자 자신만 받는다 — 안쪽 표·판의 굴림은 헤더를 건드리지 않는다.
    if (!el.matches || !el.matches(BOX)) return;
    var content = el;

    if (content.querySelector('.site-ai-chat')) return;

    watchContent(content);
    schedule(el);
  }, { capture: true, passive: true });

  window.addEventListener('scroll', function () {
    // 셸이 있으면 문서는 화면을 구르는 상자가 아니다(머리말의 휴대폰 주소창 이야기).
    if (document.querySelector(BOX)) return;
    schedule(document.scrollingElement || document.documentElement || document.body);
  }, { passive: true });

  // 화면을 옮기면 헤더를 기본 표시 상태로 되돌린다.
  var WATCHED_KEY = '__jsiniHeaderScrollWatched';
  function watchContent(content) {
    if (!content || content[WATCHED_KEY] || typeof MutationObserver !== 'function') return;
    content[WATCHED_KEY] = true;

    new MutationObserver(function () {
      setHidden(null, false);
    }).observe(content, { childList: true });
  }

  function initObserver() {
    var content = document.querySelector(BOX);
    if (content) watchContent(content);
  }

  if (document.readyState === 'loading') {
    document.addEventListener('DOMContentLoaded', initObserver);
  } else {
    initObserver();
  }

  // 날짜/연월 편집기(jsini-dateedit--click-open, hd-maintenance-period):
  // 모바일 환경에서는 입력부를 클릭했을 때 키보드가 활성화되지 않고 달력 다이얼로그만 나타나도록 한다.
  function isMobileDateEditDevice() {
    return (window.matchMedia && (window.matchMedia('(max-width: 767px)').matches || window.matchMedia('(pointer: coarse)').matches))
      || ('ontouchstart' in window)
      || (navigator.maxTouchPoints > 0);
  }

  function applyDateEditMobileReadOnly() {
    if (!isMobileDateEditDevice()) return;
    var inputs = document.querySelectorAll('.jsini-dateedit--click-open input, .hd-maintenance-period input');
    for (var i = 0; i < inputs.length; i++) {
      var inp = inputs[i];
      if (inp.getAttribute('inputmode') !== 'none') {
        inp.setAttribute('inputmode', 'none');
      }
      if (!inp.readOnly) {
        inp.setAttribute('readonly', 'readonly');
        inp.readOnly = true;
      }
    }
  }

  document.addEventListener('pointerdown', function (e) {
    var input = e.target && e.target.closest && e.target.closest('.jsini-dateedit--click-open input, .hd-maintenance-period input');
    if (input && isMobileDateEditDevice()) {
      input.setAttribute('inputmode', 'none');
      input.setAttribute('readonly', 'readonly');
      input.readOnly = true;
    }
  }, { capture: true, passive: true });

  document.addEventListener('focusin', function (e) {
    var input = e.target && e.target.closest && e.target.closest('.jsini-dateedit--click-open input, .hd-maintenance-period input');
    if (input && isMobileDateEditDevice()) {
      input.setAttribute('inputmode', 'none');
      input.setAttribute('readonly', 'readonly');
      input.readOnly = true;
    }
  }, true);

  document.addEventListener('click', function (e) {
    var input = e.target && e.target.closest && e.target.closest('.jsini-dateedit--click-open input, .hd-maintenance-period input');
    if (input) {
      if (isMobileDateEditDevice()) {
        input.setAttribute('inputmode', 'none');
        input.setAttribute('readonly', 'readonly');
        input.readOnly = true;
      }
      var edit = input.closest('.jsini-dateedit--click-open, .hd-maintenance-period');
      if (edit) {
        var btn = edit.querySelector('button');
        if (btn && e.target !== btn && !btn.contains(e.target)) {
          btn.click();
        }
      }
    }
  });

  if (document.readyState === 'loading') {
    document.addEventListener('DOMContentLoaded', function () {
      applyDateEditMobileReadOnly();
      if (typeof MutationObserver === 'function' && document.body) {
        new MutationObserver(applyDateEditMobileReadOnly).observe(document.body, { childList: true, subtree: true });
      }
    });
  } else {
    applyDateEditMobileReadOnly();
    if (typeof MutationObserver === 'function' && document.body) {
      new MutationObserver(applyDateEditMobileReadOnly).observe(document.body, { childList: true, subtree: true });
    }
  }
})();
