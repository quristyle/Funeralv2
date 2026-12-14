// 표(CommGrd)의 엑셀 내려받기를 거드는 손 — 칸 너비 재기 · 그림 받아 줄이기 · 파일 넘기기.
//
// 그림은 서버가 아니라 여기서 받는다. 화면의 <img> 주소는 포털이 쿠키로 중계하는 주소라
// 브라우저만 그 신원을 들고 있다. 받은 그림은 엑셀 칸 크기로 줄여(JPEG) 넘긴다 —
// 원본을 그대로 넘기면 회로의 수신 한도를 넘고, 엑셀 파일도 그만큼 커진다.

const SCALE = 2;          // 엑셀에서 확대해도 덜 뭉개지게 두 배로 그린다
const QUALITY = 0.85;

/** 머리 줄의 칸 너비(px), 보이는 칸 차례대로. 맨 끝의 빈 칸(dxbl-grid-empty-cell)은 뺀다. */
export function measure(root) {
    const grid = root?.querySelector(':scope > .dxbl-grid') ?? root;
    const rows = grid?.querySelectorAll('thead > tr.dxbl-grid-header-row');
    if (!rows || !rows.length) return [];

    const row = rows[rows.length - 1];
    return [...row.children]
        .filter(c => c.tagName === 'TH' && !c.classList.contains('dxbl-grid-empty-cell'))
        .map(c => Math.round(c.getBoundingClientRect().width));
}

function load(src) {
    return new Promise((resolve, reject) => {
        const img = new Image();
        img.onload = () => resolve(img);
        img.onerror = () => reject(new Error('image'));
        img.src = src;
    });
}

async function one(url, boxW, boxH) {
    try {
        const res = await fetch(url, { credentials: 'same-origin' });
        if (!res.ok) return null;

        const blobUrl = URL.createObjectURL(await res.blob());
        try {
            const img = await load(blobUrl);
            const iw = img.naturalWidth || img.width;
            const ih = img.naturalHeight || img.height;
            if (!iw || !ih) return null;

            // 칸 너비에 맞추고, 너무 길면 높이 상한에 맞춘다(비율은 그대로).
            const ratio = Math.min(boxW / iw, boxH / ih);
            const w = Math.max(1, Math.round(iw * ratio));
            const h = Math.max(1, Math.round(ih * ratio));

            const canvas = document.createElement('canvas');
            canvas.width = w * SCALE;
            canvas.height = h * SCALE;
            const g = canvas.getContext('2d');
            // JPEG 은 투명이 없다 — 깔지 않으면 투명한 곳이 검게 나온다.
            g.fillStyle = '#ffffff';
            g.fillRect(0, 0, canvas.width, canvas.height);
            g.imageSmoothingQuality = 'high';
            g.drawImage(img, 0, 0, canvas.width, canvas.height);

            const data = canvas.toDataURL('image/jpeg', QUALITY).split(',')[1];
            return data ? { data, width: w, height: h } : null;
        } finally {
            URL.revokeObjectURL(blobUrl);
        }
    } catch {
        return null;
    }
}

/** 주소마다 {data(base64 JPEG), width, height} 또는 null(못 받음). 차례는 받은 주소 그대로다. */
export function images(urls, boxW, boxH) {
    return Promise.all((urls ?? []).map(u => one(u, boxW, boxH)));
}

/** 서버가 만든 xlsx 를 파일로 내려받게 한다. */
export async function save(name, streamRef) {
    const buffer = await streamRef.arrayBuffer();
    const blob = new Blob([buffer], { type: 'application/vnd.openxmlformats-officedocument.spreadsheetml.sheet' });
    const url = URL.createObjectURL(blob);
    const a = document.createElement('a');
    a.href = url;
    a.download = name;
    a.style.display = 'none';
    document.body.appendChild(a);
    a.click();
    a.remove();
    setTimeout(() => URL.revokeObjectURL(url), 10000);
}
