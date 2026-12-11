// Build tables undo keys (T254; boards 16 and 16b): Ctrl+Z undoes and Ctrl+Shift+Z redoes the last board change,
// except while typing in a field; on a phone each board change leaves a history step, so back or swipe-back
// undoes it while on Build tables. The undo itself is in Blazor and calls the real operations.
const typing = (t) => t && (t.isContentEditable || t.tagName === "TEXTAREA" || t.tagName === "SELECT"
    || (t.tagName === "INPUT" && !["radio", "checkbox", "button"].includes(t.type)));

export function attach(dotnet) {
    const onKey = (e) => {
        if (!(e.ctrlKey || e.metaKey) || e.altKey || e.key.toLowerCase() !== "z" || typing(e.target)) {
            return;
        }

        e.preventDefault();
        dotnet.invokeMethodAsync(e.shiftKey ? "RedoFromKeys" : "UndoFromKeys");
    };
    const onPop = (e) => {
        if (steps > 0) {
            steps--;
            dotnet.invokeMethodAsync("UndoFromBack");
        }
    };
    let steps = 0;
    document.addEventListener("keydown", onKey);
    window.addEventListener("popstate", onPop);
    return {
        step() {
            if (window.matchMedia("(max-width: 40rem)").matches) {
                steps++;
                history.pushState({ buildTables: steps }, "", location.href);
            }
        },
        dispose() {
            document.removeEventListener("keydown", onKey);
            window.removeEventListener("popstate", onPop);
        },
    };
}
