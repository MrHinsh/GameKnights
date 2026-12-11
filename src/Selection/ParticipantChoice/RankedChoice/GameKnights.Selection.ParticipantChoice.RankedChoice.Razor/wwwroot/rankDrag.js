// Ranking by drag on the vote screen (FR-016): a pick's grip is dragged up or down the ranked list with a
// mouse, a pen or a finger (pointer events), and the list is reordered as the arrow buttons would. The grip
// also takes the arrow keys, handled in Blazor. Nothing here is styled: the dragged row follows the pointer.
export function attach(list, dotnet) {
    if (!list || list.dataset.dragReady) {
        return;
    }

    list.dataset.dragReady = "true";
    let drag = null;

    const rows = () => [...list.querySelectorAll(":scope > li[data-rank]")];

    // Where the dragged row lands: after every other row whose middle is above the pointer.
    const indexAt = (y, dragged) =>
        rows().filter((r) => r !== dragged).filter((r) => {
            const box = r.getBoundingClientRect();
            return box.top + box.height / 2 < y;
        }).length;

    list.addEventListener("pointerdown", (e) => {
        const grip = e.target.closest("[data-drag-grip]");
        if (!grip || !list.contains(grip) || (e.pointerType === "mouse" && e.button !== 0)) {
            return;
        }

        const row = grip.closest("li[data-rank]");
        drag = { row, from: Number(row.dataset.rank), startY: e.clientY, to: Number(row.dataset.rank), id: e.pointerId };
        grip.setPointerCapture(e.pointerId);
        e.preventDefault();
    });

    list.addEventListener("pointermove", (e) => {
        if (!drag || e.pointerId !== drag.id) {
            return;
        }

        drag.row.style.transform = `translateY(${e.clientY - drag.startY}px)`;
        drag.to = indexAt(e.clientY, drag.row);
    });

    const end = (e, cancelled) => {
        if (!drag || e.pointerId !== drag.id) {
            return;
        }

        const { row, from, to } = drag;
        drag = null;
        row.style.transform = "";
        if (!cancelled && to !== from) {
            dotnet.invokeMethodAsync("MoveTo", from, to);
        }
    };

    list.addEventListener("pointerup", (e) => end(e, false));
    list.addEventListener("pointercancel", (e) => end(e, true));
}
