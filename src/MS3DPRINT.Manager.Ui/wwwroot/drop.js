// Files between Explorer and the pages. A page only sees file names, so the files go to the host, which reads their
// real paths (WebView2 postMessageWithAdditionalObjects) and hands them to the Blazor page through IDesktop.
(() => {
    const host = window.chrome?.webview;
    const zoneOf = target => target instanceof Element ? target.closest("[data-drop]") : null;
    const hasFiles = e => [...(e.dataTransfer?.types ?? [])].includes("Files");

    // Anywhere else, a dropped file must not replace the page.
    document.addEventListener("dragover", e => {
        if (!hasFiles(e)) return;
        e.preventDefault();
        const zone = zoneOf(e.target);
        e.dataTransfer.dropEffect = zone ? "copy" : "none";
        document.querySelectorAll(".drop-over").forEach(z => z !== zone && z.classList.remove("drop-over"));
        zone?.classList.add("drop-over");
    });
    document.addEventListener("dragleave", e => { if (!e.relatedTarget) document.querySelectorAll(".drop-over").forEach(z => z.classList.remove("drop-over")); });
    document.addEventListener("drop", e => {
        if (!hasFiles(e)) return;
        e.preventDefault();
        const zone = zoneOf(e.target);
        document.querySelectorAll(".drop-over").forEach(z => z.classList.remove("drop-over"));
        if (zone && host && e.dataTransfer.files.length)
            host.postMessageWithAdditionalObjects(JSON.stringify({ ms3dprint: "drop", zone: zone.dataset.drop }), e.dataTransfer.files);
    });

    // A drop from Explorer is taken by the window (WebView2 in composition mode): it asks which zone is under the cursor,
    // lit while the file hovers; null clears it.
    window.ms3dprintDropZone = (x, y) => {
        const zone = x === null ? null : zoneOf(document.elementFromPoint(x, y));
        document.querySelectorAll(".drop-over").forEach(z => z !== zone && z.classList.remove("drop-over"));
        zone?.classList.add("drop-over");
        return zone?.dataset.drop ?? "";
    };

    // An element with data-drag-paths (JSON list) is dragged to Explorer as real files by the host.
    document.addEventListener("dragstart", e => {
        const source = e.target instanceof Element ? e.target.closest("[data-drag-paths]") : null;
        if (!source || !host) return;
        e.preventDefault();
        host.postMessage(JSON.stringify({ ms3dprint: "drag-out", paths: JSON.parse(source.dataset.dragPaths) }));
    });
})();
