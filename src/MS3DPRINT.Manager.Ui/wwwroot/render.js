// Rendu produit: the camera moves with the mouse in the image, as in the current version.
// Left drag turns, right drag (or Shift) moves, the wheel zooms around the cursor. Moves are sent once per frame.
export function attach(stage, page) {
    let drag = null, pending = null, frame = 0;
    const flush = () => {
        frame = 0;
        if (!pending) return;
        const move = pending; pending = null;
        page.invokeMethodAsync('Moved', move.dx, move.dy, move.pan);
    };
    const down = e => {
        if (e.button !== 0 && e.button !== 2) return;
        // The buttons and links shown over the image (empty stage, Blender missing) keep their own clicks: the capture would take them.
        if (e.target instanceof Element && e.target.closest('button, a, input, select, textarea, label, .render-empty')) return;
        drag = { x: e.clientX, y: e.clientY, pan: e.button === 2 || e.shiftKey, startX: e.clientX, startY: e.clientY, alt: e.altKey, ctrl: e.ctrlKey };
        try { stage.setPointerCapture(e.pointerId); } catch { }
        stage.classList.add('dragging');
        e.preventDefault();
    };
    const move = e => {
        if (!drag) return;
        const dx = e.clientX - drag.x, dy = e.clientY - drag.y;
        drag.x = e.clientX; drag.y = e.clientY;
        pending = pending && pending.pan === drag.pan ? { dx: pending.dx + dx, dy: pending.dy + dy, pan: drag.pan } : { dx, dy, pan: drag.pan };
        if (!frame) frame = requestAnimationFrame(flush);
    };
    const up = e => {
        if (!drag) return;
        const start = drag;
        drag = null;
        // A click without movement on the image (painting): its place on the picture and the picture's size.
        if (Math.abs(e.clientX - start.startX) + Math.abs(e.clientY - start.startY) <= 4 && e.button === 0) {
            const image = stage.querySelector('img');
            if (image) {
                const box = image.getBoundingClientRect();
                if (e.clientX >= box.left && e.clientX <= box.right && e.clientY >= box.top && e.clientY <= box.bottom)
                    page.invokeMethodAsync('Clicked', e.clientX - box.left, e.clientY - box.top, box.width, box.height, start.alt, start.ctrl);
            }
        }
        stage.classList.remove('dragging');
        try { if (stage.hasPointerCapture(e.pointerId)) stage.releasePointerCapture(e.pointerId); } catch { }
        if (frame) { cancelAnimationFrame(frame); flush(); }
        page.invokeMethodAsync('Released');
    };
    const wheel = e => {
        e.preventDefault();
        const box = stage.getBoundingClientRect();
        page.invokeMethodAsync('Zoomed', Math.pow(1.0015, -e.deltaY), e.clientX - box.left, e.clientY - box.top, box.width, box.height);
    };
    const menu = e => e.preventDefault();
    stage.addEventListener('pointerdown', down);
    stage.addEventListener('pointermove', move);
    stage.addEventListener('pointerup', up);
    stage.addEventListener('pointercancel', up);
    stage.addEventListener('wheel', wheel, { passive: false });
    stage.addEventListener('contextmenu', menu);
    return {
        detach() {
            stage.removeEventListener('pointerdown', down);
            stage.removeEventListener('pointermove', move);
            stage.removeEventListener('pointerup', up);
            stage.removeEventListener('pointercancel', up);
            stage.removeEventListener('wheel', wheel);
            stage.removeEventListener('contextmenu', menu);
        },
        size() { const box = stage.getBoundingClientRect(); return [box.width, box.height]; }
    };
}
