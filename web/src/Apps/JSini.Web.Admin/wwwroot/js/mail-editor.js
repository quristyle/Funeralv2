// 메일 본문 편집기에서 **지금 화면에 있는 글**을 그대로 읽는다. `DxHtmlEditor` 는 값을 파라미터로 돌려주지 않는다 — `MarkupChanged` 로 알려 줄
// 뿐이고, 그 알림은 **친 다음 잠깐 뒤에** 온다(`InputDelay`, 기본 500ms).
export function readMarkup(selector) {
    const box = document.querySelector(selector);
    if (!box) return null;

    const area = box.querySelector('[contenteditable="true"]');
    if (!area) return null;

    const html = area.innerHTML;

    // 빈 편집기는 브라우저마다 `<p><br></p>` 같은 뼈대를 남긴다. 그것을 본문으로 넘기면 **서버의 「본문이 필요합니다」를 지나쳐** 빈 메일이 나간다.
    return area.innerText.trim() === '' ? '' : html;
}

// 편집기 안의 마지막 커서 자리. 추천 문구의 「넣기」를 누르면 초점이 단추로 가서 선택이 사라지므로, 편집기 안에서 바뀔 때마다 적어 둔다.
let caret = null;

document.addEventListener('selectionchange', () => {
    const sel = document.getSelection();
    if (!sel || sel.rangeCount === 0) return;

    const range = sel.getRangeAt(0);
    const node = range.startContainer;
    const area = (node.nodeType === 1 ? node : node.parentElement)?.closest('.ad-mailsend-editor [contenteditable="true"]');

    if (area) caret = range.cloneRange();
});

// 적어 둔 커서 자리에 글을 넣고 바뀐 본문을 돌려준다. 자리가 없거나(편집기를 다시 세웠다 · 한 번도 안 눌렀다) 넣지 못하면 null — 부르는 쪽이 끝에 붙인다.
// 편집기(Quill)가 사람이 친 것처럼 받도록 insertText 로 넣는다 — DOM 을 직접 고치면 편집기 모형과 어긋난다.
export function insertAtCaret(selector, text) {
    const area = document.querySelector(selector)?.querySelector('[contenteditable="true"]');
    if (!area || !caret || !area.contains(caret.startContainer)) return null;
    if (area.innerText.trim() === '') return null;

    area.focus();

    const sel = document.getSelection();
    sel.removeAllRanges();
    sel.addRange(caret);

    if (!document.execCommand('insertText', false, text)) return null;

    return area.innerHTML;
}
