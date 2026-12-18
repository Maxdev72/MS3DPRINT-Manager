// Live cameras: each <img data-camera> asks for the next image as soon as the previous one is shown, so the frame rate
// follows what the printer and the screen can do, and a hidden or removed image stops asking.
(() => {
    const next = (img, delay) => setTimeout(() => {
        if (!img.isConnected) return;
        // Window minimised or hidden: no image is asked for until it is shown again.
        if (document.hidden) { next(img, 1000); return; }
        // The host holds the request until an image this element has not shown yet arrives.
        img.dataset.viewer ||= crypto.randomUUID();
        // data-still: the last image as it is, without keeping a video camera decoding (the home page's stills).
        // w: the width shown, in screen pixels; the host sends a smaller image to a card than to the full screen.
        img.src = img.dataset.camera + "?viewer=" + img.dataset.viewer + (img.dataset.still ? "&still=1" : "") + "&w=" + Math.ceil(img.clientWidth * devicePixelRatio) + "&n=" + performance.now().toFixed(0);
    }, delay);
    // At most data-fps images a second (15 by default): enough for a live card, and the PC stays quiet.
    document.addEventListener("load", e => {
        const img = e.target;
        if (!img.dataset?.camera) return;
        const now = performance.now(), gap = 1000 / (+img.dataset.fps || 15);
        const wait = Math.max(0, (+img.dataset.shown || 0) + gap - now);
        img.dataset.shown = now + wait;
        next(img, wait);
    }, true);
    // 204 (no image yet) or a lost link: try again a little later.
    document.addEventListener("error", e => { if (e.target.dataset?.camera) next(e.target, 500); }, true);
})();
