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
    (el.querySelector("[autofocus]") ?? el.querySelector("input, button"))?.focus();
};
window.ms3d.hidePopover = el => { if (el?.matches(":popover-open")) el.hidePopover(); };
window.ms3d.reveal = id => document.getElementById(id)?.scrollIntoView({ block: "center", behavior: "smooth" });
// A card reached from the Surveillance banner: brought to the middle, briefly framed so the eye finds it.
// Home lists: count the lines that wrapped into the hidden column (the list never cuts a line), show « + N de plus »,
// and hide a heading (« Aujourd'hui ») left alone without its first line. Again whenever the window is resized.
window.ms3d.fitLists = page => {
    if (!page) return;
    const fit = () => page.querySelectorAll('.block').forEach(block => {
        const list = block.querySelector('.list'), more = block.querySelector('[data-more]');
        if (!list) return;
        const right = list.getBoundingClientRect().left + 4, past = el => el.getBoundingClientRect().left > right;
        list.querySelectorAll('.task-group').forEach(g => g.style.visibility = g.nextElementSibling && past(g.nextElementSibling) ? 'hidden' : '');
        if (!more) return;
        const hidden = [...list.children].filter(c => c.matches('.li') && past(c)).length;
        more.hidden = hidden === 0;
        more.textContent = `+ ${hidden} ${more.dataset.more}${hidden > 1 ? 's' : ''} de plus`;
    });
    fit();
    if (!page._fitLists) { page._fitLists = new ResizeObserver(fit); page._fitLists.observe(page); }
};
window.ms3d.spot = id => {
    const el = document.getElementById(id);
    if (!el) return;
    el.scrollIntoView({ block: "center", behavior: "smooth" });
    el.classList.remove("found"); void el.offsetWidth; el.classList.add("found");
};
window.ms3d.focus = selector => document.querySelector(selector)?.focus();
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
        // A scaled-down mail is shorter than its layout: its box gives the height seen.
        const tall = doc.body.style.zoom ? Math.ceil(doc.body.getBoundingClientRect().bottom) : doc.documentElement.scrollHeight;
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
        if (e.button === 3) history.back(); else history.forward();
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
// Discussions: the formatted message being written. Whatever comes in (draft, template) is cleaned to a few harmless tags;
// a paste comes in as plain text, so no outside style or script ever reaches the page.
window.ms3d.rich = (() => {
    const allowed = new Set(["B", "STRONG", "I", "EM", "U", "A", "BR", "P", "DIV", "UL", "OL", "LI", "BLOCKQUOTE", "SPAN"]);
    const dropped = /^(SCRIPT|STYLE|HEAD|TITLE|META|LINK|BASE|IFRAME|FRAME|OBJECT|EMBED|SVG|MATH|TEMPLATE|NOSCRIPT|FORM|INPUT|BUTTON|SELECT|TEXTAREA|IMG|PICTURE|VIDEO|AUDIO|SOURCE|CANVAS)$/;
    const clean = node => {
        for (const child of [...node.childNodes]) {
            if (child.nodeType === 1) {
                if (dropped.test(child.tagName)) { child.remove(); continue; }
                clean(child);
                if (!allowed.has(child.tagName)) { child.replaceWith(...child.childNodes); continue; }
                for (const a of [...child.attributes])
                    if (!(child.tagName === "A" && a.name === "href" && /^(https?:|mailto:)/i.test(a.value.trim()))) child.removeAttribute(a.name);
            } else if (child.nodeType !== 3) child.remove();
        }
    };
    const sanitize = html => { const doc = new DOMParser().parseFromString(html || "", "text/html"); clean(doc.body); return doc.body.innerHTML; };
    const state = new WeakMap();
    const notify = el => { const s = state.get(el); if (s) s.ref.invokeMethodAsync("Changed", el.innerHTML); };
    return {
        sanitize,
        attach(el, ref) {
            const onInput = () => { notify(el); remember(); };
            // Where the caret was last in the editor: a model chosen from a menu goes there.
            const remember = () => { const sel = getSelection(), s = state.get(el); if (s && sel.rangeCount && el.contains(sel.anchorNode)) s.caret = sel.getRangeAt(0).cloneRange(); };
            el.addEventListener("keyup", remember);
            el.addEventListener("mouseup", remember);
            const onPaste = e => { e.preventDefault(); document.execCommand("insertText", false, e.clipboardData.getData("text/plain")); };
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

// Page shortcuts, outside text fields: N → [data-key="n"], Ctrl+F → [data-key="ctrl+f"], Échap → [data-key="escape"].
document.addEventListener("keydown", e => {
    const t = e.target;
    if (t instanceof HTMLInputElement || t instanceof HTMLTextAreaElement || t instanceof HTMLSelectElement || t?.isContentEditable) return;
    if (document.querySelector("dialog[open]") || document.querySelector(":popover-open")) return;
    const key = (e.ctrlKey ? "ctrl+" : "") + e.key.toLowerCase();
    const target = document.querySelector(`[data-key="${key}"]`);
    if (!target) return;
    e.preventDefault();
    if (key === "escape") target.click(); else target.focus();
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
        if (!active) { marker.style.opacity = "0"; sidebar.classList.remove("marked"); return; }
        const y = active.offsetTop;
        if (last === null) { marker.style.transition = "none"; requestAnimationFrame(() => marker.style.transition = ""); }
        marker.style.transform = `translateY(${y}px)`;
        marker.style.height = active.offsetHeight + "px";
        marker.style.opacity = "1";
        sidebar.classList.add("marked");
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
