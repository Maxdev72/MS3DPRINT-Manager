// Small helpers the Blazor components call (window.ms3d) and the keyboard rule of the dialogs.
window.ms3d = {
    // Native modal dialog: focus trapped inside, Échap raises "cancel", focus back to the trigger on close.
    modal: el => { if (el && !el.open) el.showModal(); },
    close: el => { if (el?.open) el.close(); },
    copy: text => navigator.clipboard.writeText(text)
};
// Entrée confirms a non-destructive dialog from a field; on a button it activates that button (Annuler stays Annuler).
document.addEventListener("keydown", e => {
    if (e.key !== "Enter" || e.target instanceof HTMLButtonElement || e.target instanceof HTMLTextAreaElement) return;
    const dialog = e.target instanceof Element ? e.target.closest('dialog[data-enter-confirms="true"]') : null;
    if (!dialog) return;
    e.preventDefault();
    dialog.querySelector("[data-primary]")?.click();
});
