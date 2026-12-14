/*
    운영 제어판. 빌드 도구도 프레임워크도 쓰지 않는다 — 이 화면이 필요한 때가 「다른 것이
    다 죽었을 때」라, 받아 올 것이 적을수록 좋다.

    상태는 서버가 들고 있고 이 파일은 그린다. 눌린 단추를 「눌렀으니 켜졌겠지」로 미리
    그리지 않는다 — 실제로 안 켜진 서비스를 켜진 것으로 보여 주는 쪽이 훨씬 나쁘다.
*/
(() => {
    'use strict';

    const $ = (id) => document.getElementById(id);

    const el = {
        gate: $('gate'), board: $('board'), grid: $('grid'),
        loginForm: $('loginForm'), loginError: $('loginError'), loginBtn: $('loginBtn'),
        username: $('username'), password: $('password'),
        who: $('who'), logout: $('logout'), reload: $('reload'),
        stamp: $('stamp'), project: $('project'), offline: $('offline'), feedback: $('feedback'),
        tally: $('tally'), countUp: $('countUp'), countDown: $('countDown'), countAll: $('countAll'),
        sheet: $('sheet'), sheetTitle: $('sheetTitle'), sheetLog: $('sheetLog'),
        sheetClose: $('sheetClose'), sheetReload: $('sheetReload'),
    };

    /** 자동 조회 간격(ms). 끄고 켜는 것이 몇 초 걸리므로 그보다 짧게 둔다. */
    const REFRESH_MS = 5000;

    let timer = null;
    let busy = new Set();      // 지금 명령이 나가 있는 서비스. 같은 단추 두 번 누르기를 막는다.
    let logService = null;

    // ── 서버와 말하기 ────────────────────────────────────────

    async function call(url, options) {
        const res = await fetch(url, { credentials: 'same-origin', ...options });

        if (res.status === 401) { showGate(); throw new Error('다시 로그인해 주세요.'); }

        // 본문이 없는 응답(204)도 온다.
        const text = await res.text();
        const body = text ? JSON.parse(text) : {};

        if (!res.ok) throw new Error(body.error || `요청이 실패했습니다 (${res.status}).`);
        return body;
    }

    // ── 화면 가르기 ──────────────────────────────────────────

    function showGate() {
        stopTimer();
        el.gate.hidden = false;
        el.board.hidden = true;
        el.who.hidden = true;
        el.logout.hidden = true;
        el.reload.hidden = true;
        el.stamp.textContent = '';
        closeLog();
    }

    function showBoard(user) {
        el.gate.hidden = true;
        el.board.hidden = false;
        el.who.hidden = false;
        el.logout.hidden = false;
        el.reload.hidden = false;
        el.who.textContent = user ? `${user} 님` : '';
        startTimer();
    }

    function startTimer() {
        stopTimer();
        timer = setInterval(() => { if (!document.hidden) load(); }, REFRESH_MS);
    }

    function stopTimer() {
        if (timer) { clearInterval(timer); timer = null; }
    }

    function say(text, tone) {
        if (!text) { el.feedback.hidden = true; return; }
        el.feedback.hidden = false;
        el.feedback.textContent = text;
        el.feedback.className = 'notice' + (tone ? ` notice--${tone}` : '');
    }

    // ── 목록 ─────────────────────────────────────────────────

    async function load() {
        let data;
        try {
            data = await call('/api/services');
        } catch (err) {
            // 자동 조회가 실패한 것뿐이라 그려 둔 것을 지우지 않는다 — 지우면 제어판 자신이
            // 잠깐 끊긴 것이 「서비스가 전부 사라졌다」로 보인다.
            el.stamp.textContent = '읽지 못했습니다';
            return;
        }

        el.project.textContent = `compose 프로젝트 ${data.project}`;
        el.stamp.textContent = `${new Date(data.at).toLocaleTimeString('ko-KR')} 기준 · ${REFRESH_MS / 1000}초마다`;

        if (!data.available) {
            el.offline.hidden = false;
            el.offline.textContent = data.reason;
        } else {
            el.offline.hidden = true;
        }

        render(data.services || []);
    }

    /**
     * 그린 것과 같으면 다시 그리지 않는다.
     *
     * 5초마다 카드를 통째로 갈아 끼우면 **마우스가 올라가 있던 단추가 손가락 밑에서
     * 새것으로 바뀐다** — 누르는 순간 갈리면 그 누름이 어디에도 안 닿는다. 대개는
     * 아무것도 안 바뀌므로, 바뀐 때만 그린다.
     */
    let drawn = null;

    function render(services) {
        // 명령이 나가 있는 동안(busy)은 단추가 잠기므로 그것도 그림의 일부다 — 빼면
        // 「눌렀는데 아무 표시가 없다」가 된다(서버가 주는 상태는 아직 그대로다).
        const shape = JSON.stringify([services, [...busy].sort()]);
        if (shape === drawn) return;
        drawn = shape;

        el.tally.hidden = services.length === 0;
        el.countUp.textContent = services.filter((s) => s.up).length;
        el.countDown.textContent = services.filter((s) => !s.up).length;
        el.countAll.textContent = services.length;

        el.grid.replaceChildren(...services.map(card));
    }

    function card(s) {
        const box = document.createElement('div');
        box.className = `svc ${s.up ? 'svc--up' : 'svc--down'}${busy.has(s.service) ? ' svc--busy' : ''}`;

        const head = document.createElement('div');
        head.className = 'svc__head';

        const name = document.createElement('span');
        name.className = 'svc__name';
        name.textContent = s.name;

        const badge = document.createElement('span');
        badge.className = `badge ${s.up ? 'badge--up' : 'badge--down'}`;
        badge.textContent = stateWord(s.state);

        head.append(name, badge);

        const role = document.createElement('div');
        role.className = 'svc__role';
        role.textContent = s.role || s.service;

        const facts = document.createElement('div');
        facts.className = 'svc__facts';
        facts.append(
            fact(s.status || '-'),
            fact(short(s.tag), 'svc__tag', `이미지 ${s.image}`),
        );

        const acts = document.createElement('div');
        acts.className = 'svc__acts';

        if (s.self) {
            // **이 제어판 자신이다.** 끄기·다시 시작을 두지 않는 까닭을 그 자리에 적는다 —
            // 잠긴 단추만 두면 「왜 안 눌리나」가 화면 어디에도 없다.
            const mark = document.createElement('span');
            mark.className = 'svc__locked';
            mark.textContent = '이 제어판 — 여기서는 못 끈다';
            acts.append(mark, button('로그', () => openLog(s.service, s.name), false, 'btn--ghost', 'log'));
        } else {
            acts.append(
                button('켜기', () => act(s, 'start'), s.up || busy.has(s.service), 'btn--go', 'start'),
                button('다시 시작', () => act(s, 'restart'), busy.has(s.service), 'btn--danger', 'restart'),
                button('끄기', () => act(s, 'stop'), !s.up || busy.has(s.service), 'btn--danger', 'stop'),
                button('로그', () => openLog(s.service, s.name), false, 'btn--ghost', 'log'),
            );
        }

        box.append(head, role, facts, acts);
        return box;
    }

    function fact(text, cls, title) {
        const span = document.createElement('span');
        if (cls) span.className = cls;
        if (title) span.title = title;
        span.textContent = text;
        return span;
    }

    /*
        그림 단추에 쓰는 획들. 24×24 자리에 그리고 **끝을 모나게 자른다**(square) —
        둥근 끝은 화면의 각진 말투와 어긋난다.

        그림을 파일 안에 그려 넣는 까닭은 받아 오는 것을 0 개로 두기 위해서다.
        아이콘 글꼴 한 벌이면 이 화면이 떠야 하는 바로 그때 단추가 네모로 뜬다.
    */
    const ICONS = {
        // 켜기 — 꽉 찬 세모. 멈춰 있는 것을 민다.
        start: { fill: true, d: 'M7 4.5 20 12 7 19.5Z' },
        // 끄기 — 꽉 찬 네모. 세모와 생김새가 멀어 손가락 밑에서 안 헷갈린다.
        stop: { fill: true, d: 'M6.5 6.5h11v11h-11Z' },
        // 다시 시작 — 한 바퀴 돌아 제자리.
        restart: { d: 'M20.5 12a8.5 8.5 0 1 1-2.49-6.01M20.5 4v5h-5' },
        // 로그 — 쌓인 줄.
        log: { d: 'M4 6h16M4 11h16M4 16h11M4 21h7' },
        // 다시 읽기 — 머리띠의 「다시 읽기」. 돌아오는 화살.
        reload: { d: 'M3.5 12a8.5 8.5 0 1 0 2.49-6.01M3.5 4v5h5' },
        // 로그아웃 — 문 밖으로.
        logout: { d: 'M15 4h4v16h-4M10 8l-4 4 4 4M6 12h10' },
        // 닫기
        close: { d: 'M6 6l12 12M18 6L6 18' },
    };

    const SVG_NS = 'http://www.w3.org/2000/svg';

    function icon(name) {
        const spec = ICONS[name];
        const svg = document.createElementNS(SVG_NS, 'svg');
        svg.setAttribute('viewBox', '0 0 24 24');
        svg.setAttribute('aria-hidden', 'true');
        svg.setAttribute('focusable', 'false');

        const path = document.createElementNS(SVG_NS, 'path');
        path.setAttribute('d', spec.d);
        if (spec.fill) {
            path.setAttribute('fill', 'currentColor');
        } else {
            path.setAttribute('fill', 'none');
            path.setAttribute('stroke', 'currentColor');
            path.setAttribute('stroke-width', '2');
            path.setAttribute('stroke-linecap', 'square');
            path.setAttribute('stroke-linejoin', 'miter');
        }
        svg.append(path);
        return svg;
    }

    /**
     * 단추 하나. `name` 을 주면 글자 대신 그림이 서고, **그때도 이름은 `title` 과
     * `aria-label` 로 남는다** — 그림만으로는 네모가 「끄기」인지 「다시 시작」인지
     * 갈리지 않고, 운영 서비스를 멈추는 자리에서 눌러 보고 알게 둘 수는 없다.
     */
    function button(text, onClick, disabled, cls, name) {
        const b = document.createElement('button');
        b.type = 'button';
        b.className = `btn${name ? ' btn--icon' : ''}${cls ? ' ' + cls : ''}`;
        b.disabled = !!disabled;
        b.title = text;

        if (name) {
            b.setAttribute('aria-label', text);
            b.append(icon(name));
        } else {
            b.textContent = text;
        }

        b.addEventListener('click', onClick);
        return b;
    }

    /**
     * 도커가 주는 상태 글자를 한국말로. 모르는 값은 **그대로 보여 준다** —
     * 「멈춤」으로 뭉개면 도커가 상태를 하나 더 만들었을 때 그것이 조용히 사라진다.
     */
    const STATE_WORD = {
        running: '도는 중',
        exited: '멈춤',
        created: '안 떴음',
        restarting: '다시 시작 중',
        paused: '멎음',
        removing: '지우는 중',
        dead: '죽음',
    };

    function stateWord(state) {
        return STATE_WORD[state] || state || '알 수 없음';
    }

    /** 커밋 SHA 태그는 40 글자다. 카드에서는 앞 일곱만 — 전체는 title 에 남는다. */
    function short(tag) {
        return tag && tag.length > 12 ? tag.slice(0, 7) : (tag || '-');
    }

    // ── 제어 ─────────────────────────────────────────────────

    const WORD = { start: '켭니다', stop: '끕니다', restart: '다시 시작합니다' };

    async function act(s, action) {
        // 끄기·다시 시작은 운영 서비스를 멈추는 일이라 반드시 한 번 묻는다. 켜기는 묻지 않는다 —
        // 되돌릴 일이 없고, 급한 때에 확인 창 하나가 더 있는 것이 손해다.
        if (action !== 'start') {
            const extra = action === 'stop' ? '\n\n끄면 이 서비스를 쓰는 화면이 곧바로 멈춥니다.' : '';
            if (!confirm(`${s.name} 를 ${WORD[action]}.${extra}`)) return;
        }

        busy.add(s.service);
        say(`${s.name} — ${WORD[action]}…`);
        await load();

        try {
            const res = await call(`/api/services/${encodeURIComponent(s.service)}/${action}`, { method: 'POST' });
            say(res.changed
                ? `${s.name} — ${WORD[action]}. 지금 상태: ${res.status || res.state}`
                : `${s.name} — 이미 그 상태였습니다.`, 'ok');
        } catch (err) {
            say(`${s.name} — ${err.message}`, 'bad');
        } finally {
            busy.delete(s.service);
            await load();
        }
    }

    // ── 로그 ─────────────────────────────────────────────────

    async function openLog(service, name) {
        logService = service;
        el.sheet.hidden = false;
        el.sheetTitle.textContent = `${name} 로그 (끝 200줄)`;
        el.sheetLog.textContent = '읽는 중…';
        await loadLog();
    }

    async function loadLog() {
        if (!logService) return;
        try {
            const res = await call(`/api/services/${encodeURIComponent(logService)}/logs?tail=200`);
            el.sheetLog.textContent = res.log || '(비어 있습니다)';
            el.sheetLog.scrollTop = el.sheetLog.scrollHeight;
        } catch (err) {
            el.sheetLog.textContent = err.message;
        }
    }

    function closeLog() {
        logService = null;
        el.sheet.hidden = true;
    }

    // ── 걸기 ─────────────────────────────────────────────────

    el.loginForm.addEventListener('submit', async (e) => {
        e.preventDefault();
        el.loginError.hidden = true;
        el.loginBtn.disabled = true;
        try {
            const res = await call('/api/session', {
                method: 'POST',
                headers: { 'Content-Type': 'application/json' },
                body: JSON.stringify({ username: el.username.value, password: el.password.value }),
            });
            el.password.value = '';
            showBoard(res.user);
            await load();
        } catch (err) {
            el.loginError.hidden = false;
            el.loginError.textContent = err.message;
        } finally {
            el.loginBtn.disabled = false;
        }
    });

    el.logout.addEventListener('click', async () => {
        try { await call('/api/session', { method: 'DELETE' }); } catch { /* 이미 끊겼으면 그대로 */ }
        showGate();
    });

    el.reload.addEventListener('click', () => load());
    el.sheetClose.addEventListener('click', closeLog);
    el.sheetReload.addEventListener('click', loadLog);

    // 창 밖을 눌러도 닫는다. 읽기만 하는 창이라 잃을 것이 없다.
    el.sheet.addEventListener('click', (e) => { if (e.target === el.sheet) closeLog(); });
    document.addEventListener('keydown', (e) => { if (e.key === 'Escape') closeLog(); });

    // 안 보이는 탭에서는 쉬다가 돌아오는 순간 한 번 읽는다.
    document.addEventListener('visibilitychange', () => { if (!document.hidden && !el.board.hidden) load(); });

    // ── 첫 그림 ──────────────────────────────────────────────
    (async () => {
        try {
            const me = await call('/api/session');
            if (me.signedIn) { showBoard(me.user); await load(); }
            else showGate();
        } catch {
            showGate();
        }
    })();
})();
