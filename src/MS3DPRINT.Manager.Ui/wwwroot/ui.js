// Small helpers the Blazor components call (window.ms3d) and the keyboard rule of the dialogs.
window.ms3d = {
    // Native modal dialog: focus trapped inside, Échap raises "cancel", focus back to the trigger on close.
    modal: el => { if (el && !el.open) el.showModal(); },
    close: el => { if (el?.open) el.close(); },
    copy: text => navigator.clipboard.writeText(text),
    // The picture on the clipboard (a screenshot) as base64 PNG, or null.
    clipboardImage: async () => {
        try {
            for (const item of await navigator.clipboard.read()) {
                const type = item.types.find(t => t.startsWith('image/'));
                if (!type) continue;
                const bytes = new Uint8Array(await (await item.getType(type)).arrayBuffer());
                let text = ''; for (let i = 0; i < bytes.length; i += 0x8000) text += String.fromCharCode(...bytes.subarray(i, i + 0x8000));
                return btoa(text);
            }
        } catch { }
        return null;
    }
};
// Entrée confirms a non-destructive dialog from a field; on a button it activates that button (Annuler stays Annuler).
document.addEventListener("keydown", e => {
    if (e.key !== "Enter" || e.target instanceof HTMLButtonElement || e.target instanceof HTMLTextAreaElement) return;
    const dialog = e.target instanceof Element ? e.target.closest('dialog[data-enter-confirms="true"]') : null;
    if (!dialog) return;
    e.preventDefault();
    dialog.querySelector("[data-primary]")?.click();
});

// Popovers (menus, date and project pickers): one per page, placed under the button that opened it (CSS anchor), closed
// by a click outside or Échap (popover="auto").
window.ms3d.popover = (el, anchorId) => {
    const anchor = document.getElementById(anchorId);
    if (!el || !anchor) return;
    document.querySelectorAll("[data-anchor]").forEach(a => { a.style.anchorName = ""; delete a.dataset.anchor; });
    anchor.style.anchorName = "--pop";
    anchor.dataset.anchor = "";
    if (!el.matches(":popover-open")) el.showPopover();
    // Opened by a right click (ms3d.pointAt, set just before): at the pointer rather than under its « ⋯ ».
    const at = window.ms3d.pointAt;
    window.ms3d.pointAt = null;
    if (at && Date.now() < at.until) {
        window.ms3d.placeAt(el, at.x, at.y);
        el.addEventListener("toggle", ev => { if (ev.newState === "closed") for (const p of ["left", "top", "right", "bottom", "margin", "positionTryFallbacks"]) el.style[p] = ""; }, { once: true });
    }
    (el.querySelector("[autofocus]") ?? el.querySelector("[role=menu] .on") ?? el.querySelector("input, button"))?.focus();
};
// Tabs (role=tablist): ← → move to the next tab and choose it, as a tab list does.
document.addEventListener("keydown", e => {
    const tab = e.target instanceof Element ? e.target.closest("[role=tablist] [role=tab]") : null;
    if (!tab || (e.key !== "ArrowLeft" && e.key !== "ArrowRight")) return;
    e.preventDefault();
    const tabs = [...tab.parentElement.querySelectorAll("[role=tab]")], i = tabs.indexOf(tab);
    const next = tabs[(i + (e.key === "ArrowRight" ? 1 : tabs.length - 1)) % tabs.length];
    next.focus(); next.click();
});
// Menus of the popovers: ↑ ↓ go from one entry to the next (round), Début/Fin to the first and last.
document.addEventListener("keydown", e => {
    const menu = e.target instanceof Element ? e.target.closest(".pop [role=menu]") : null;
    if (!menu || !["ArrowDown", "ArrowUp", "Home", "End"].includes(e.key)) return;
    e.preventDefault();
    const items = [...menu.querySelectorAll("[role=menuitem]:not([disabled])")], i = items.indexOf(document.activeElement);
    const to = e.key === "Home" ? 0 : e.key === "End" ? items.length - 1 : (i + (e.key === "ArrowDown" ? 1 : items.length - 1)) % items.length;
    items[to]?.focus();
});
// A popover open, put at a point of the window, kept inside it (flipped above the point near the bottom).
window.ms3d.placeAt = (el, x, y) => {
    Object.assign(el.style, { right: "auto", bottom: "auto", margin: "0", positionTryFallbacks: "none" });
    el.style.left = Math.max(8, Math.min(x, innerWidth - el.offsetWidth - 8)) + "px";
    el.style.top = Math.max(8, y + el.offsetHeight + 8 > innerHeight ? y - el.offsetHeight : y) + "px";
};
window.ms3d.hidePopover = el => { if (el?.matches(":popover-open")) el.hidePopover(); };
window.ms3d.reveal = id => document.getElementById(id)?.scrollIntoView({ block: "center", behavior: "smooth" });
// A card reached from the Surveillance banner: brought to the middle, briefly framed so the eye finds it.
// Home lists: count the lines that wrapped into the hidden column (the list never cuts a line), show « + N de plus »,
// and hide a heading (« Aujourd'hui ») left alone without its first line. Again whenever the window is resized.
window.ms3d.fitLists = page => {
    if (!page) return;
    if (!page._fitLater) {
        let frame = 0;
        const fit = () => { frame = 0; page.querySelectorAll('.block').forEach(block => {
            const list = block.querySelector('.list'), more = block.querySelector('[data-more]');
            if (!list) return;
            const right = list.getBoundingClientRect().left + 4, past = el => el.getBoundingClientRect().left > right;
            // Not one line fits beside its heading (a short window, a long title): the headings give way to the first line.
            list.classList.remove('squeeze');
            if (list.querySelector('.task-group') && ![...list.children].some(c => c.matches('.li') && !past(c))) list.classList.add('squeeze');
            list.querySelectorAll('.task-group').forEach(g => g.style.visibility = g.nextElementSibling && past(g.nextElementSibling) ? 'hidden' : '');
            if (!more) return;
            const hidden = [...list.children].filter(c => c.matches('.li') && past(c)).length;
            const text = `+ ${hidden} ${more.dataset.more}${hidden > 1 ? 's' : ''} de plus`;
            more.hidden = hidden === 0;
            // Written only when it changes: the lists are watched for changes, this one must not wake them again.
            if (more.textContent !== text) more.textContent = text;
        }); };
        // Measuring every list costs a layout of the page: once a frame at most, and only when a list changed (its
        // lines, their text) or its size did — not on every render (the printers' news, once a second).
        page._fitLater = () => { if (!frame) frame = requestAnimationFrame(fit); };
        page._fitSizes = new ResizeObserver(page._fitLater);
        page._fitLines = new MutationObserver(page._fitLater);
        page._fitLater();
    }
    // A list Blazor has just put in the page (an empty block that fills): watched too. observe() twice is harmless.
    page.querySelectorAll('.block .list').forEach(list => {
        if (list._fitWatched) return;
        list._fitWatched = true;
        page._fitSizes.observe(list);
        page._fitLines.observe(list, { childList: true, subtree: true, characterData: true });
        page._fitLater();
    });
};
// Home layout editor (« Disposer »), on the 3 × 6 grid of the home page. A box keeps to the sizes drawn for it
// (data-sizes). Dragged, it lifts and follows the pointer while a footprint shows where it will land: dropped on a box,
// the two swap places; elsewhere, the boxes in the way move down. Then every box rises, and one above a gap at the foot of a
// column grows into it, so the page keeps no holes. Its corner steps through its sizes. Keyboard: arrows move, Shift + arrows change size. A layout that
// would not fit the grid is refused (red footprint). The page checks each layout again before keeping it.
window.ms3d.dashEdit = (board, page) => {
    board?._dashOff?.();
    if (!board || !page) return;
    const C = 3, R = 6, calm = matchMedia('(prefers-reduced-motion: reduce)').matches;
    const read = el => ({ el, id: el.dataset.tile, c: +el.dataset.c, r: +el.dataset.r, w: +el.dataset.w, h: +el.dataset.h,
        sizes: el.dataset.sizes.split(' ').map(s => s.split('x').map(Number)) });
    const boxes = () => [...board.children].filter(el => el.classList.contains('tile')).map(read);
    const over = (a, b) => a.c < b.c + b.w && b.c < a.c + a.w && a.r < b.r + b.h && b.r < a.r + a.h;
    const area = b => `${b.r} / ${b.c} / span ${b.h} / span ${b.w}`;
    const inside = b => b.c >= 1 && b.r >= 1 && b.c + b.w - 1 <= C && b.r + b.h - 1 <= R;
    // The fixed boxes stay; each other box, from the top, moves down below what it meets; then all rise as far as they can.
    const settle = (all, fixed) => {
        const placed = fixed.map(b => ({ ...b }));
        for (const b of all.filter(b => !fixed.some(f => f.id === b.id)).map(b => ({ ...b })).sort((a, b) => a.r - b.r || a.c - b.c)) {
            let hit;
            while ((hit = placed.filter(p => over(b, p))).length) b.r = Math.max(...hit.map(p => p.r + p.h));
            placed.push(b);
        }
        const done = [];
        for (const b of placed.sort((a, b) => a.r - b.r || a.c - b.c)) {
            while (b.r > 1 && !done.some(p => over({ ...b, r: b.r - 1 }, p))) b.r--;
            done.push(b);
        }
        if (!done.every(inside)) return null;
        // A gap left at the foot of a column: the box above it grows into it, if a size drawn for it allows (never the
        // box just moved or resized: its size is the one asked for).
        for (const b of [...done].sort((a, b) => b.r + b.h - a.r - a.h)) {
            if (fixed.some(f => f.id === b.id)) continue;
            while (b.r + b.h <= R && b.sizes.some(([w, h]) => w === b.w && h === b.h + 1) && !done.some(p => p !== b && over({ ...b, h: b.h + 1 }, p))) b.h++;
        }
        return done;
    };
    // Where `t` goes at (c, r): onto a box, the two swap places (each keeps its size); otherwise the others make room.
    const plan = (all, t, c, r) => {
        const m = { ...t, c, r };
        if (!inside(m)) return null;
        const under = all.find(o => o.id !== t.id && over(m, o) && c >= o.c && c < o.c + o.w && r >= o.r && r < o.r + o.h);
        if (under) {
            const swapped = settle(all, [m, { ...under, c: t.c, r: t.r }].filter(inside));
            if (swapped && swapped.length === all.length) return swapped;
        }
        return settle(all, [m]) ?? columns(all, t, c);
    };
    // Last resort for a box one third wide that fits nowhere in another column: over the bands it covers, the two
    // columns trade what they hold (only boxes one third wide, none sticking out above or below), so a tall box can
    // still go from one side to the other.
    const columns = (all, t, c) => {
        if (t.w !== 1 || c === t.c) return null;
        const band = b => b.r <= t.r + t.h - 1 && b.r + b.h - 1 >= t.r;
        const trade = all.filter(b => band(b) && [t.c, c].some(x => b.c <= x && x <= b.c + b.w - 1));
        if (trade.some(b => b.w !== 1 || b.r < t.r || b.r + b.h > t.r + t.h)) return null;
        return settle(all, trade.map(b => ({ ...b, c: b.c === t.c ? c : t.c })));
    };
    // Shows a layout; the boxes that move glide to their place (FLIP), the one being dragged stays under the pointer.
    const show = (all, layout, still) => {
        const before = new Map(all.map(b => [b.el, b.el.getBoundingClientRect()]));
        for (const b of layout ?? all) all.find(x => x.id === b.id).el.style.gridArea = area(b);
        if (calm) return;
        for (const b of all) {
            if (b.el === still) continue;
            const a = before.get(b.el), n = b.el.getBoundingClientRect();
            if (Math.abs(a.left - n.left) + Math.abs(a.top - n.top) > 1)
                b.el.animate([{ transform: `translate(${a.left - n.left}px, ${a.top - n.top}px)` }, { transform: 'none' }], { duration: 220, easing: 'cubic-bezier(.2,.8,.2,1)' });
        }
    };
    const cell = (x, y) => {
        const r = board.getBoundingClientRect(), cs = getComputedStyle(board);
        const gx = parseFloat(cs.columnGap) || 0, gy = parseFloat(cs.rowGap) || 0;
        const clamp = (v, n) => Math.min(n, Math.max(1, v));
        return { c: clamp(Math.floor((x - r.left + gx / 2) / ((r.width + gx) / C)) + 1, C), r: clamp(Math.floor((y - r.top + gy / 2) / ((r.height + gy) / R)) + 1, R) };
    };
    const send = layout => page.invokeMethodAsync('Place', layout.map(({ id, c, r, w, h }) => ({ id, c, r, w, h })))
        .then(ok => { if (!ok) { const all = boxes(); show(all, null); } }, () => { const all = boxes(); show(all, null); });
    const ghost = document.createElement('div');
    ghost.className = 'tile-ghost';
    let drag = null;
    const down = e => {
        const el = e.target.closest('.tile');
        if (!el || el.parentElement !== board || e.button !== 0) return;
        // No focus on a click: it would leave the box framed after the drop. The keyboard reaches it with Tab.
        e.preventDefault();
        const all = boxes(), t = all.find(b => b.el === el), p = cell(e.clientX, e.clientY);
        drag = { all, t, resize: !!e.target.closest('.tile-size'), dc: p.c - t.c, dr: p.r - t.r, x: e.clientX, y: e.clientY, layout: null, id: e.pointerId };
        el.setPointerCapture(e.pointerId);
        el.classList.add('dragging');
        ghost.style.gridArea = area(t);
        ghost.classList.remove('bad');
        board.append(ghost);
    };
    const move = e => {
        if (!drag || e.pointerId !== drag.id) return;
        const { all, t } = drag, p = cell(e.clientX, e.clientY);
        let target;
        if (drag.resize) {
            // The size drawn for this box nearest to the pointer, among those that fit where it starts.
            const want = [p.c - t.c + 1, p.r - t.r + 1];
            const [w, h] = t.sizes.filter(([w, h]) => inside({ ...t, w, h }))
                .sort((a, b) => Math.abs(a[0] - want[0]) + Math.abs(a[1] - want[1]) - Math.abs(b[0] - want[0]) - Math.abs(b[1] - want[1]))[0] ?? [t.w, t.h];
            target = { ...t, w, h };
            drag.layout = settle(all, [target]);
        } else {
            target = { ...t, c: Math.min(C - t.w + 1, Math.max(1, p.c - drag.dc)), r: Math.min(R - t.h + 1, Math.max(1, p.r - drag.dr)) };
            drag.layout = plan(all, t, target.c, target.r);
            t.el.style.transform = `translate(${e.clientX - drag.x}px, ${e.clientY - drag.y}px)`;
        }
        const landing = drag.layout?.find(b => b.id === t.id) ?? target;
        ghost.style.gridArea = area(landing);
        ghost.classList.toggle('bad', !drag.layout);
        show(all, drag.layout ?? all, drag.resize ? null : t.el);
        if (drag.resize) t.el.style.gridArea = area(drag.layout ? landing : t);
    };
    const up = e => {
        if (!drag || e.pointerId !== drag.id) return;
        const { all, t, layout } = drag;
        drag = null;
        ghost.remove();
        // The box glides from under the pointer to its slot.
        const from = t.el.getBoundingClientRect();
        t.el.style.transform = '';
        t.el.classList.remove('dragging');
        show(all, layout ?? all, t.el);
        const to = t.el.getBoundingClientRect();
        if (!calm) t.el.animate([{ transform: `translate(${from.left - to.left}px, ${from.top - to.top}px)` }, { transform: 'none' }], { duration: 220, easing: 'cubic-bezier(.2,.8,.2,1)' });
        if (layout) send(layout);
    };
    const key = e => {
        const el = e.target;
        if (!el.classList?.contains('tile') || el.parentElement !== board) return;
        const d = { ArrowLeft: [-1, 0], ArrowRight: [1, 0], ArrowUp: [0, -1], ArrowDown: [0, 1] }[e.key];
        if (!d) return;
        e.preventDefault();
        const all = boxes(), t = all.find(b => b.el === el);
        let layout;
        if (e.shiftKey) {
            // The next size drawn for it in that direction: wider, narrower, taller or shorter, the other side as close as can be.
            const [w, h] = t.sizes.filter(([w, h]) => (d[0] ? Math.sign(w - t.w) === d[0] : Math.sign(h - t.h) === d[1]) && inside({ ...t, w, h }))
                .sort((a, b) => (d[0] ? Math.abs(a[0] - t.w) - Math.abs(b[0] - t.w) || Math.abs(a[1] - t.h) - Math.abs(b[1] - t.h)
                                      : Math.abs(a[1] - t.h) - Math.abs(b[1] - t.h) || Math.abs(a[0] - t.w) - Math.abs(b[0] - t.w)))[0] ?? [];
            layout = w && settle(all, [{ ...t, w, h }]);
        } else {
            // One step that way; down or right lands on the box beside it, so the two swap.
            const c = d[0] > 0 ? t.c + t.w : t.c + d[0], r = d[1] > 0 ? t.r + t.h : t.r + d[1];
            layout = plan(all, t, d[0] > 0 ? Math.min(c, C - t.w + 1) : c, d[1] > 0 ? Math.min(r, R - t.h + 1) : r);
        }
        if (!layout) return;
        show(all, layout, null);
        send(layout);
    };
    board.addEventListener('pointerdown', down);
    board.addEventListener('pointermove', move);
    board.addEventListener('pointerup', up);
    board.addEventListener('pointercancel', up);
    board.addEventListener('keydown', key);
    board._dashOff = () => {
        board.removeEventListener('pointerdown', down);
        board.removeEventListener('pointermove', move);
        board.removeEventListener('pointerup', up);
        board.removeEventListener('pointercancel', up);
        board.removeEventListener('keydown', key);
        ghost.remove();
        board._dashOff = null;
    };
};

window.ms3d.spot = id => {
    const el = document.getElementById(id);
    if (!el) return;
    el.scrollIntoView({ block: "center", behavior: "smooth" });
    el.classList.remove("found"); void el.offsetWidth; el.classList.add("found");
};
// The photo strip of the preview: the current picture's thumbnail brought into view, without moving the page.
window.ms3d.stripTo = id => document.getElementById(id)?.scrollIntoView({ inline: "center", block: "nearest", behavior: "smooth" });
// top: the page scrolled back to its start first (a sheet that replaces its list), the focus not moving it again.
window.ms3d.focus = (selector, top) => {
    if (top) document.querySelector(".content")?.scrollTo(0, 0);
    document.querySelector(selector)?.focus({ preventScroll: !!top });
};
// Discussions: an HTML message takes the height of its content (frame of the same origin, without scripts).
// A received mail: as tall as its content (no scrollbar of its own) and, when it is laid out wider than the bubble (signatures
// in fixed-width tables), scaled down to fit it.
const fitFrame = frame => {
    try {
        const doc = frame.contentDocument;
        if (!doc?.body) return;
        if (frame.classList.contains("plain")) {
            const page = getComputedStyle(frame), root = getComputedStyle(document.documentElement);
            doc.documentElement.style.colorScheme = page.colorScheme;
            doc.documentElement.style.setProperty("--text", page.color);
            doc.documentElement.style.setProperty("--link", root.getPropertyValue("--accent").trim() || "#2563eb");
        }
        doc.body.style.zoom = "";
        const wide = Math.max(doc.documentElement.scrollWidth, doc.body.scrollWidth), room = frame.clientWidth;
        if (room > 0 && wide > room + 2) doc.body.style.zoom = Math.max(room / wide, .5);
        // A scaled-down mail is shorter than its layout: its box gives the height seen. Never the root's scrollHeight: it is at
        // least the frame's own height, so each fitting (one per render of Email, so per key typed in a reply) added 2 px.
        const body = doc.body, tall = body.style.zoom ? Math.ceil(body.getBoundingClientRect().bottom) : Math.max(Math.ceil(body.getBoundingClientRect().bottom), body.scrollHeight);
        frame.style.height = Math.min(tall + 2, 6000) + "px";
    } catch { }
};
// Mouse side buttons: WebView2 does not tie them to the page history as a browser does. Back (3) and forward (4)
// go through history like the header's arrows; the browser's own handling, if any, is cancelled so as not to go twice.
const sideButtons = target => {
    target.addEventListener("mousedown", e => { if (e.button === 3 || e.button === 4) e.preventDefault(); });
    target.addEventListener("mouseup", e => {
        if (e.button !== 3 && e.button !== 4) return;
        e.preventDefault();
        if (e.button === 3) window.ms3d.back(); else history.forward();
    });
};
sideButtons(window);
window.ms3d.fitFrames = () => document.querySelectorAll("iframe.mail-html").forEach(frame => {
    const ready = () => {
        // A mail shown is a page of its own: its clicks do not reach the window.
        const doc = frame.contentDocument;
        if (doc && !doc.sideButtons) { doc.sideButtons = true; sideButtons(doc); }
        fitFrame(frame); frame.contentDocument?.querySelectorAll("img").forEach(img => img.complete || img.addEventListener("load", () => fitFrame(frame))); };
    if (!frame.dataset.fit) {
        frame.dataset.fit = "1";
        frame.addEventListener("load", ready);
        // Distant images can hold the load event a long time: fit what is already laid out.
        [300, 1200, 3000].forEach(delay => setTimeout(() => fitFrame(frame), delay));
    }
    // srcdoc is often loaded before this runs: its load event is already gone.
    // Waiting images (interactive) do not hold the fitting: their load fits again.
    if (frame.contentDocument && frame.contentDocument.readyState !== "loading" && frame.contentDocument.body?.childNodes.length) ready();
});
window.addEventListener("resize", () => document.querySelectorAll("iframe.mail-html").forEach(fitFrame));
// Discussions: the formatted message being written. Whatever comes in (draft, template, paste) is cleaned to a few harmless
// tags, no style, no script, no attribute but a link's address and a cell's span; a table typed in Markdown (ChatGPT) becomes
// a table. Checked by tests/web/rich-paste.test.cjs.
window.ms3d.rich = (() => {
    const allowed = new Set(["B", "STRONG", "I", "EM", "U", "A", "BR", "P", "DIV", "UL", "OL", "LI", "BLOCKQUOTE", "SPAN",
        "TABLE", "THEAD", "TBODY", "TR", "TH", "TD", "H1", "H2", "H3", "CODE", "PRE"]);
    const kept = (tag, a) => tag === "A" ? a.name === "href" && /^(https?:|mailto:)/i.test(a.value.trim())
        : (tag === "TD" || tag === "TH") && (a.name === "colspan" || a.name === "rowspan") && /^\d{1,2}$/.test(a.value.trim());
    const dropped = /^(SCRIPT|STYLE|HEAD|TITLE|META|LINK|BASE|IFRAME|FRAME|OBJECT|EMBED|SVG|MATH|TEMPLATE|NOSCRIPT|FORM|INPUT|BUTTON|SELECT|TEXTAREA|IMG|PICTURE|VIDEO|AUDIO|SOURCE|CANVAS)$/;
    const clean = node => {
        for (const child of [...node.childNodes]) {
            if (child.nodeType === 1) {
                if (dropped.test(child.tagName)) { child.remove(); continue; }
                clean(child);
                if (!allowed.has(child.tagName)) { child.replaceWith(...child.childNodes); continue; }
                for (const a of [...child.attributes]) if (!kept(child.tagName, a)) child.removeAttribute(a.name);
            } else if (child.nodeType !== 3) child.remove();
        }
    };
    const sanitize = html => { const doc = new DOMParser().parseFromString(html || "", "text/html"); clean(doc.body); return doc.body.innerHTML; };
    const escape = t => t.replace(/[&<>"]/g, c => ({ "&": "&amp;", "<": "&lt;", ">": "&gt;", '"': "&quot;" })[c]);
    const row = line => /^\s*\|.*\|\s*$/.test(line);
    const rule = line => /^\s*\|?\s*:?-{3,}:?\s*(\|\s*:?-{3,}:?\s*)*\|?\s*$/.test(line || "");
    const cells = (line, tag) => line.trim().replace(/^\||\|$/g, "").split("|").map(c => `<${tag}>${escape(c.trim())}</${tag}>`).join("");
    /** Text with at least one Markdown table (a row of | cells |, then | --- |) as HTML; null when it holds none. */
    const markdown = text => {
        const lines = (text || "").replace(/\r\n?/g, "\n").split("\n"), out = [];
        let found = false;
        for (let i = 0; i < lines.length;) {
            if (row(lines[i]) && rule(lines[i + 1])) {
                let table = `<table><thead><tr>${cells(lines[i], "th")}</tr></thead><tbody>`;
                for (i += 2; i < lines.length && row(lines[i]); i++) table += `<tr>${cells(lines[i], "td")}</tr>`;
                // A line after it, so what is typed next goes below the table, not in its last cell.
                out.push(table + "</tbody></table><br>");
                found = true;
            } else out.push(escape(lines[i++]) + "<br>");
        }
        return found ? out.join("") : null;
    };
    /** What a paste brings, as clean HTML: a page's own tables first, else Markdown tables of its text, else its HTML; null for plain text. */
    const pasted = (html, text) => {
        if (html && /<table/i.test(html)) return sanitize(html);
        const md = markdown(text);
        return md !== null ? sanitize(md) : html && html.trim() ? sanitize(html) : null;
    };
    const state = new WeakMap();
    const notify = el => { const s = state.get(el); if (s) s.ref.invokeMethodAsync("Changed", el.innerHTML); };
    return {
        sanitize,
        pasted,
        attach(el, ref) {
            const onInput = () => { notify(el); remember(); };
            // Where the caret was last in the editor: a model chosen from a menu goes there.
            const remember = () => { const sel = getSelection(), s = state.get(el); if (s && sel.rangeCount && el.contains(sel.anchorNode)) s.caret = sel.getRangeAt(0).cloneRange(); };
            el.addEventListener("keyup", remember);
            el.addEventListener("mouseup", remember);
            const onPaste = e => {
                e.preventDefault();
                const text = e.clipboardData.getData("text/plain"), html = pasted(e.clipboardData.getData("text/html"), text);
                if (html === null) { document.execCommand("insertText", false, text); return; }
                document.execCommand("insertHTML", false, html);
                // Chromium copies computed styles onto what it inserts: cleaned again, then told to Blazor.
                clean(el);
                notify(el);
            };
            el.addEventListener("input", onInput);
            el.addEventListener("paste", onPaste);
            state.set(el, { ref, onInput, onPaste, range: null });
        },
        detach(el) { const s = state.get(el); if (!s) return; el.removeEventListener("input", s.onInput); el.removeEventListener("paste", s.onPaste); state.delete(el); },
        set(el, html) { el.innerHTML = sanitize(html); },
        insert(el, html) {
            const s = state.get(el); el.focus();
            const sel = getSelection();
            if (s?.caret && el.contains(s.caret.startContainer)) { sel.removeAllRanges(); sel.addRange(s.caret); }
            else { const r = document.createRange(); r.selectNodeContents(el); r.collapse(false); sel.removeAllRanges(); sel.addRange(r); }
            document.execCommand("insertHTML", false, sanitize(html));
            clean(el);
            if (s && sel.rangeCount) s.caret = sel.getRangeAt(0).cloneRange();
            notify(el);
        },
        exec(el, command, value) { el.focus(); document.execCommand(command, false, value); notify(el); },
        // The selection is kept while the address of a link is typed elsewhere.
        keep(el) { const s = state.get(el), sel = getSelection(); if (s) s.range = sel.rangeCount && el.contains(sel.anchorNode) ? sel.getRangeAt(0).cloneRange() : null; },
        link(el, url) {
            const s = state.get(el); el.focus();
            const sel = getSelection();
            if (s?.range) { sel.removeAllRanges(); sel.addRange(s.range); }
            if (!s?.range || s.range.collapsed) {
                const a = document.createElement("a"); a.href = url; a.textContent = url.replace(/^mailto:/i, "");
                if (s?.range) s.range.insertNode(a); else el.appendChild(a);
            } else document.execCommand("createLink", false, url);
            notify(el);
        }
    };
})();
window.ms3d.scrollEnd = selector => { const el = document.querySelector(selector); if (el) el.scrollTop = el.scrollHeight; };
window.ms3d.select = el => { if (typeof el === "string") el = document.querySelector(el); el?.focus(); el?.select?.(); };

// Page shortcuts, outside text fields: N → [data-key="n"], Maj+R → [data-key="shift+r"], Ctrl+F → [data-key="ctrl+f"],
// Échap → [data-key="escape"]. A button is pressed, a field gets the focus.
document.addEventListener("keydown", e => {
    const t = e.target;
    if (t instanceof HTMLInputElement && t.type !== "checkbox" || t instanceof HTMLTextAreaElement || t instanceof HTMLSelectElement || t?.isContentEditable) return;
    if (e.altKey || e.metaKey || document.querySelector("dialog[open]") || document.querySelector(":popover-open")) return;
    const key = (e.ctrlKey ? "ctrl+" : "") + (e.shiftKey && e.key.length === 1 ? "shift+" : "") + e.key.toLowerCase();
    const target = document.querySelector(`[data-key="${key}"]:not([disabled])`);
    if (!target) return;
    e.preventDefault();
    if (target instanceof HTMLButtonElement) target.click(); else target.focus();
});

// A PDF shown in a frame: Chromium's viewer opens a local copy (blob) of the bytes served by the host.
window.ms3d.pdf = async (frame, url) => {
    const blob = new Blob([await (await fetch(url)).arrayBuffer()], { type: "application/pdf" });
    if (frame.dataset.blob) URL.revokeObjectURL(frame.dataset.blob);
    frame.dataset.blob = URL.createObjectURL(blob);
    frame.src = frame.dataset.blob;
};

// Full screen of the Surveillance window's board (never the main window); the host fills the screen with the window while it lasts.
window.ms3d.fullscreen = el => document.fullscreenElement ? document.exitFullscreen() : el?.requestFullscreen();
document.addEventListener("keydown", e => {
    if (e.key !== "F11") return;
    const board = document.querySelector(".board.separate");
    if (!board) return;
    e.preventDefault();
    window.ms3d.fullscreen(board);
});

// Ctrl+K reaches the global search from anywhere, even from a field.
document.addEventListener("keydown", e => {
    if (!e.ctrlKey || e.key.toLowerCase() !== "k" || document.querySelector("dialog[open]")) return;
    const box = document.querySelector('[data-key="ctrl+k"]');
    if (!box) return;
    e.preventDefault();
    box.focus(); box.select?.();
});

// Paramètres search: the words found are highlighted in the cards shown, the first one scrolled into view.
window.ms3d.highlight = (container, query) => {
    if (!window.CSS?.highlights) return 0;
    CSS.highlights.delete("settings-search");
    const words = (query || "").normalize("NFD").replace(/[̀-ͯ]/g, "").toLowerCase().split(/\s+/).filter(w => w.length > 1);
    if (!container || words.length === 0) return 0;
    const ranges = [];
    const walker = document.createTreeWalker(container, NodeFilter.SHOW_TEXT);
    for (let node = walker.nextNode(); node; node = walker.nextNode()) {
        const text = node.textContent.normalize("NFD").replace(/[̀-ͯ]/g, "").toLowerCase();
        // Accents removed one by one keep the same length only for precomposed letters: skip a text whose length changed.
        if (text.length !== node.textContent.length) continue;
        for (const word of words) {
            for (let at = text.indexOf(word); at >= 0; at = text.indexOf(word, at + word.length)) {
                const range = new Range();
                range.setStart(node, at); range.setEnd(node, at + word.length);
                ranges.push(range);
            }
        }
    }
    if (ranges.length) {
        CSS.highlights.set("settings-search", new Highlight(...ranges));
        ranges[0].startContainer.parentElement?.scrollIntoView({ block: "center", behavior: "smooth" });
    }
    return ranges.length;
};

// Side menu marker: one surface under the active link that travels when the page changes (first placement without travel).
(() => {
    let marker, last = null;
    const place = () => {
        const sidebar = document.querySelector(".sidebar");
        const active = sidebar?.querySelector(".nav.on");
        if (!sidebar) return;
        if (!marker || !sidebar.contains(marker)) {
            marker = document.createElement("span");
            marker.className = "nav-marker";
            marker.setAttribute("aria-hidden", "true");
            sidebar.prepend(marker);
            last = null;
        }
        // toggle only on change: classList.add of a present class still notifies the observer below, which looped every frame.
        if (!active) { marker.style.opacity = "0"; if (sidebar.classList.contains("marked")) sidebar.classList.remove("marked"); return; }
        const y = active.offsetTop;
        if (last === null) { marker.style.transition = "none"; requestAnimationFrame(() => marker.style.transition = ""); }
        marker.style.transform = `translateY(${y}px)`;
        marker.style.height = active.offsetHeight + "px";
        marker.style.opacity = "1";
        if (!sidebar.classList.contains("marked")) sidebar.classList.add("marked");
        last = y;
    };
    let queued = false;
    // Blazor re-renders often: one placement per frame at most.
    new MutationObserver(() => { if (queued) return; queued = true; requestAnimationFrame(() => { queued = false; place(); }); }).observe(document.documentElement, { subtree: true, attributes: true, attributeFilter: ["class"], childList: true });
    window.addEventListener("resize", place);
})();

// Surveillance on a screen: the number of columns and the card width that let every card fit in the visible area, the
// size setting (data-max) as a maximum. A card's height follows its width (camera 16:9, text sized from the card), so the
// ratio measured on the first card holds for any width. Below 260 px the cards would be unreadable: they wrap and scroll.
window.ms3d.fitCards = grid => {
    if (!grid || grid._fit) return;
    let frame = 0;
    const fit = () => {
        frame = 0;
        const cards = grid.children, n = cards.length;
        if (!n || !cards[0].offsetWidth) return;
        const style = getComputedStyle(grid);
        const gapX = parseFloat(style.columnGap) || 0, gapY = parseFloat(style.rowGap) || 0;
        const width = grid.clientWidth, height = grid.clientHeight, max = +grid.dataset.max || 9999;
        const ratio = cards[0].offsetHeight / cards[0].offsetWidth;
        let best = 0, columns = 1;
        for (let c = 1; c <= n; c++) {
            const rows = Math.ceil(n / c);
            const w = Math.min((width - gapX * (c - 1)) / c, (height - gapY * (rows - 1)) / rows / ratio, max);
            if (w > best + 0.5) { best = w; columns = c; }
        }
        // A few pixels either way are not worth a new layout: a card that wraps its file name onto another line, or a
        // scrollbar that comes and goes, would otherwise resize the cards back and forth and the window would tremble.
        if (best >= 260 && grid._fitted && grid._fitted.columns === columns && Math.abs(grid._fitted.width - best) < 6) return;
        grid._fitted = best >= 260 ? { columns, width: best } : null;
        const value = best >= 260 ? `repeat(${columns}, ${Math.floor(best)}px)` : `repeat(auto-fill, minmax(min(100%, 260px), 1fr))`;
        if (grid.style.gridTemplateColumns !== value) grid.style.gridTemplateColumns = value;
        // The Surveillance banner takes the width the cards really use, so the two read as one block.
        if (best >= 260) grid.parentElement.style.setProperty('--grid-w', `${columns * Math.floor(best) + gapX * (columns - 1)}px`);
        else grid.parentElement.style.removeProperty('--grid-w');
    };
    const later = () => { if (!frame) frame = requestAnimationFrame(fit); };
    const sizes = new ResizeObserver(later);
    const watch = () => { sizes.disconnect(); sizes.observe(grid); for (const card of grid.children) sizes.observe(card); later(); };
    new MutationObserver(watch).observe(grid, { childList: true, attributes: true, attributeFilter: ['data-max', 'style'] });
    grid._fit = true;
    watch();
};

// Floating windows (new message): dragged by their [data-drag-handle] bar, kept inside the window; a button in the bar does not drag.
document.addEventListener("pointerdown", e => {
    const handle = e.target instanceof Element ? e.target.closest("[data-drag-handle]") : null;
    if (!handle || e.button !== 0 || e.target.closest("button")) return;
    const win = handle.parentElement;
    if (!win || win.classList.contains("max")) return;
    const box = win.getBoundingClientRect(), dx = e.clientX - box.left, dy = e.clientY - box.top;
    win.classList.add("dragging");
    handle.setPointerCapture(e.pointerId);
    const move = m => {
        const left = Math.min(Math.max(m.clientX - dx, 0), innerWidth - Math.min(box.width, 120));
        const top = Math.min(Math.max(m.clientY - dy, 0), innerHeight - 40);
        Object.assign(win.style, { left: left + "px", top: top + "px", right: "auto", bottom: "auto" });
    };
    const up = () => { win.classList.remove("dragging"); handle.removeEventListener("pointermove", move); handle.removeEventListener("pointerup", up); handle.removeEventListener("pointercancel", up); };
    handle.addEventListener("pointermove", move);
    handle.addEventListener("pointerup", up);
    handle.addEventListener("pointercancel", up);
});

// Email: the two borders between the columns. Widths go on the root (they outlive a change of page or a new render) and are
// kept on this PC; the reading column always keeps 360 px. Arrows move a focused border, a double-click goes back to the default.
(() => {
    const key = "ms3d.mailColumns", root = document.documentElement.style;
    const apply = cols => ["1", "2"].forEach(n => cols?.[n] ? root.setProperty("--mail-col" + n, cols[n] + "px") : root.removeProperty("--mail-col" + n));
    const saved = () => { try { return JSON.parse(localStorage.getItem(key) || "{}") || {}; } catch { return {}; } };
    apply(saved());
    const widths = layout => ({ "1": layout.querySelector(".mail-folders")?.getBoundingClientRect().width || 0, "2": layout.querySelector(".mail-list")?.getBoundingClientRect().width || 0 });
    const set = (layout, n, width) => {
        const cols = widths(layout), other = n === "1" ? cols["2"] : cols["1"];
        const [min, max] = n === "1" ? [150, 380] : [240, 720];
        cols[n] = Math.round(Math.max(min, Math.min(width, max, layout.clientWidth - other - 360)));
        apply(cols);
        try { localStorage.setItem(key, JSON.stringify(cols)); } catch { /* the width still applies to this session */ }
    };
    document.addEventListener("pointerdown", e => {
        const bar = e.button === 0 && e.target instanceof Element ? e.target.closest(".mail-splitter") : null;
        const layout = bar?.closest(".mail-layout");
        if (!layout) return;
        e.preventDefault();
        const n = bar.dataset.col, start = widths(layout)[n], x0 = e.clientX;
        bar.classList.add("dragging");
        bar.setPointerCapture(e.pointerId);
        const move = m => set(layout, n, start + m.clientX - x0);
        const up = () => { bar.classList.remove("dragging"); ["pointermove", "pointerup", "pointercancel", "lostpointercapture"].forEach((t, i) => bar.removeEventListener(t, i ? up : move)); };
        bar.addEventListener("pointermove", move);
        ["pointerup", "pointercancel", "lostpointercapture"].forEach(t => bar.addEventListener(t, up));
    });
    document.addEventListener("keydown", e => {
        const bar = e.target instanceof Element ? e.target.closest(".mail-splitter") : null;
        if (!bar || (e.key !== "ArrowLeft" && e.key !== "ArrowRight")) return;
        e.preventDefault();
        const layout = bar.closest(".mail-layout"), n = bar.dataset.col;
        set(layout, n, widths(layout)[n] + (e.key === "ArrowRight" ? 16 : -16));
    });
    document.addEventListener("dblclick", e => {
        const bar = e.target instanceof Element ? e.target.closest(".mail-splitter") : null;
        if (!bar) return;
        const cols = saved();
        delete cols[bar.dataset.col];
        apply(cols);
        try { localStorage.setItem(key, JSON.stringify(cols)); } catch { }
    });
})();

// Tâches: a task moved by its grip. HTML drag and drop never reaches the page here (WebView2 in composition mode), so the
// pointer does it: the row follows, a line shows where it lands among the tasks of its project, the page moves it on release.
window.ms3d.taskReorder = page => { window.ms3d.taskPage = page; };
document.addEventListener("pointerdown", e => {
    const grip = e.button === 0 && e.target instanceof Element ? e.target.closest(".grip[data-task]") : null;
    const row = grip?.closest(".task-row[data-group]"), page = window.ms3d.taskPage;
    if (!row || !page) return;
    const others = [...document.querySelectorAll(".task-row[data-group]")].filter(r => r.dataset.group === row.dataset.group && r !== row);
    const from = [...document.querySelectorAll(".task-row[data-group]")].filter(r => r.dataset.group === row.dataset.group).indexOf(row);
    const y0 = e.clientY;
    let moving = false, target = from;
    grip.setPointerCapture(e.pointerId);
    const clear = () => others.forEach(r => r.classList.remove("drop-before", "drop-after"));
    const move = m => {
        if (!moving && Math.abs(m.clientY - y0) < 4) return;
        moving = true;
        row.classList.add("dragging");
        row.style.transform = `translateY(${m.clientY - y0}px)`;
        // The place: how many of the other rows have their middle above the pointer.
        target = others.filter(r => { const b = r.getBoundingClientRect(); return b.top + b.height / 2 < m.clientY; }).length;
        clear();
        if (target === 0) others[0]?.classList.add("drop-before"); else others[target - 1].classList.add("drop-after");
    };
    const up = ev => {
        grip.removeEventListener("pointermove", move);
        grip.removeEventListener("pointerup", up);
        grip.removeEventListener("pointercancel", up);
        clear();
        row.classList.remove("dragging");
        row.style.transform = "";
        if (moving && ev.type === "pointerup" && target !== from) page.invokeMethodAsync("DropTask", grip.dataset.task, target);
    };
    grip.addEventListener("pointermove", move);
    grip.addEventListener("pointerup", up);
    grip.addEventListener("pointercancel", up);
});

// Pointer light, the whole application: a soft, slightly blue halo follows the mouse while it moves, a thin ring marks each
// click. Drawn above everything but never in the way (pointer-events: none), outside Blazor's tree (on <body>).
// None on touch or a pen, none when Windows asks for less motion.
(() => {
    if (!matchMedia('(pointer: fine)').matches || matchMedia('(prefers-reduced-motion: reduce)').matches) return;
    const root = document.documentElement, halo = document.createElement('div');
    halo.className = 'cursor-halo';
    halo.setAttribute('aria-hidden', 'true');
    let x = 0, y = 0, hx = 0, hy = 0, frame = 0, seen = '', still = 0;
    // The theme can change at any time (Paramètres): the halo follows it.
    const tint = () => {
        const theme = document.querySelector('.shell')?.dataset.theme === 'light' ? 'light' : 'dark';
        if (theme !== seen) root.dataset.halo = seen = theme;
    };
    // The halo glides after the pointer (a quarter of the way each frame) rather than sticking to it.
    const glide = () => {
        hx += (x - hx) * .22; hy += (y - hy) * .22;
        halo.style.transform = `translate(${hx.toFixed(1)}px, ${hy.toFixed(1)}px)`;
        frame = Math.abs(x - hx) + Math.abs(y - hy) > .5 ? requestAnimationFrame(glide) : 0;
    };
    addEventListener('pointermove', e => {
        // The browser also sends moves when an animation passes under a resting pointer: same place, not a move.
        if (e.pointerType !== 'mouse' || (e.clientX === x && e.clientY === y)) return;
        x = e.clientX; y = e.clientY;
        if (!halo.isConnected) { document.body.append(halo); hx = x; hy = y; }
        tint();
        if (!halo.classList.contains('on')) { if (!frame) { hx = x; hy = y; } halo.classList.add('on'); }
        frame ||= requestAnimationFrame(glide);
        // Only while the mouse moves: it fades out once the pointer rests.
        clearTimeout(still);
        still = setTimeout(() => halo.classList.remove('on'), 600);
    }, { passive: true });
    const off = () => halo.classList.remove('on');
    root.addEventListener('pointerleave', off);
    addEventListener('blur', off);
    addEventListener('pointerdown', e => {
        if (e.pointerType !== 'mouse' || e.button !== 0) return;
        tint();
        const ring = document.createElement('div');
        ring.className = 'cursor-ring';
        ring.setAttribute('aria-hidden', 'true');
        ring.style.left = e.clientX + 'px';
        ring.style.top = e.clientY + 'px';
        document.body.append(ring);
        ring.addEventListener('animationend', () => ring.remove());
    }, { passive: true });
})();

// Header back arrow and mouse back button: a sheet opened inside the page (a request, one task view) closes first, as
// with Échap; otherwise the history, and from the first page shown (nothing behind it) the home page.
window.ms3d.back = () => {
    const local = document.querySelector('.content [data-key="escape"]:not([disabled])');
    if (local && !document.querySelector("dialog[open]")) return local.click();
    if (window.navigation?.canGoBack === false) { if (location.pathname !== "/") Blazor.navigateTo("/"); }
    else history.back();
};

// Right click anywhere: a row with a « ⋯ » button opens that same menu; elsewhere a menu of what the spot offers
// (copy the selection, open the link, the buttons of the item, back/forward). Text fields keep the host's menu
// (spelling, cut/copy/paste, MainWindow.OnContextMenuRequested); canvases and players keep their own right click.
(() => {
    let menu = null;
    const close = () => { if (menu?.matches(":popover-open")) menu.hidePopover(); menu?.remove(); menu = null; };
    const label = b => (b.getAttribute("aria-label") || b.title || b.textContent || "").replace(/\s*·.*$/, "").trim();
    const shown = el => el.getClientRects().length > 0 && !el.closest("[popover]:not(:popover-open)");
    const more = 'button:has(> svg[data-icon="more"])';
    // The item clicked: the closest box holding buttons, as long as it is one item (one « ⋯ », a few buttons).
    const item = t => {
        for (let el = t; el && el !== document.body && !el.matches(".content, main, .shell"); el = el.parentElement) {
            const dots = [...el.querySelectorAll(more)].filter(shown);
            if (dots.length) return dots.length === 1 ? { dots: dots[0] } : null;
            const buttons = [...el.querySelectorAll("button:not([disabled])")].filter(b => shown(b) && label(b));
            if (buttons.length) return buttons.length <= 8 ? { buttons } : null;
        }
        return null;
    };
    document.addEventListener("contextmenu", e => {
        close();
        const t = e.target;
        if (e.defaultPrevented || !(t instanceof Element) || t.isContentEditable || t.closest("input, textarea, select, canvas, video, iframe")) return;
        const found = t.closest(more) ? { dots: t.closest(more) } : item(t);
        e.preventDefault();
        // Opened from the keyboard (menu key, Maj+F10): under the element focused rather than at 0,0.
        const r = t.getBoundingClientRect(), keyboard = e.clientX === 0 && e.clientY === 0;
        const x = keyboard ? r.left : e.clientX, y = keyboard ? r.bottom : e.clientY;
        if (found?.dots) { window.ms3d.pointAt = { x, y, until: Date.now() + 1500 }; return found.dots.click(); }
        const entries = [];
        const text = getSelection().toString().trim();
        if (text) entries.push({ text: "Copier", run: () => document.execCommand("copy") });
        const link = t.closest("a[href]");
        if (link) entries.push({ text: "Ouvrir", run: () => link.click() });
        for (const b of found?.buttons ?? []) {
            entries.push({ text: label(b), svg: b.querySelector("svg.icon"), danger: /danger/.test(b.className), run: () => b.click() });
        }
        if (!document.querySelector(".shell .panel.separate")) {
            if (entries.length) entries.push(null);
            entries.push({ text: "Page précédente", run: () => window.ms3d.back() }, { text: "Page suivante", run: () => history.forward() });
        }
        menu = document.createElement("div");
        menu.className = "ctx-menu";
        menu.popover = "auto";
        const list = document.createElement("div");
        list.className = "pop-list"; list.setAttribute("role", "menu");
        for (const entry of entries) {
            if (!entry) { list.append(document.createElement("hr")); continue; }
            const b = document.createElement("button");
            b.type = "button"; b.className = "pop-item" + (entry.danger ? " danger" : ""); b.setAttribute("role", "menuitem");
            if (entry.svg) b.append(entry.svg.cloneNode(true));
            const span = document.createElement("span"); span.textContent = entry.text; b.append(span);
            b.addEventListener("click", () => { close(); entry.run(); });
            list.append(b);
        }
        menu.append(list);
        menu.addEventListener("toggle", ev => { if (ev.newState === "closed") { menu?.remove(); menu = null; } });
        menu.addEventListener("keydown", ev => {
            if (ev.key !== "ArrowDown" && ev.key !== "ArrowUp") return;
            ev.preventDefault();
            const items = [...menu.querySelectorAll(".pop-item")], i = items.indexOf(document.activeElement);
            items[(i + (ev.key === "ArrowDown" ? 1 : items.length - 1)) % items.length]?.focus();
        });
        (document.querySelector(".shell") ?? document.body).append(menu); // inside the theme: its colours are set on .shell
        menu.showPopover();
        window.ms3d.placeAt(menu, x, y);
        if (keyboard) menu.querySelector(".pop-item")?.focus({ preventScroll: true });
    });
    addEventListener("blur", close);
    addEventListener("resize", close);
})();
