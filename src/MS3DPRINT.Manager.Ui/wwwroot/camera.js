// Live cameras: each <img data-camera> asks for the next image as soon as the previous one is shown, so the frame rate
// follows what the printer and the screen can do, and a hidden or removed image stops asking.
(() => {
    const next = (img, delay) => setTimeout(() => {
        if (!img.isConnected) return;
        // The host holds the request until an image this element has not shown yet arrives.
        img.dataset.viewer ||= crypto.randomUUID();
        img.src = img.dataset.camera + "?viewer=" + img.dataset.viewer + "&n=" + performance.now().toFixed(0);
    }, delay);
    document.addEventListener("load", e => { if (e.target.dataset?.camera) next(e.target, 0); }, true);
    // 204 (no image yet) or a lost link: try again a little later.
    document.addEventListener("error", e => { if (e.target.dataset?.camera) next(e.target, 500); }, true);
})();
