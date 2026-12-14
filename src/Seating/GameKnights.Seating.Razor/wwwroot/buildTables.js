// Build tables keys (T254, T280; boards 16 v3 and 16b v3): Ctrl+Z undoes and Ctrl+Shift+Z redoes the last board
// change, 1 to 9 focus a table and Esc clears the focus, except while typing in a field; on a phone each board change
// leaves a history step, so back or swipe-back undoes it while on Build tables. The undo itself is in Blazor and calls
// the real operations.
const typing = (t) => t && (t.isContentEditable || t.tagName === "TEXTAREA" || t.tagName === "SELECT"
    || (t.tagName === "INPUT" && !["radio", "checkbox", "button"].includes(t.type)));

export function attach(dotnet) {
    const onKey = (e) => {
        if (typing(e.target) || e.altKey) {
            return;
        }

        if ((e.ctrlKey || e.metaKey) && e.key.toLowerCase() === "z") {
            e.preventDefault();
            dotnet.invokeMethodAsync(e.shiftKey ? "RedoFromKeys" : "UndoFromKeys");
            return;
        }

        if (e.ctrlKey || e.metaKey) {
            return;
        }

        if (e.key === "Escape") {
            dotnet.invokeMethodAsync("EscapeFromKeys");
        } else if (/^[1-9]$/.test(e.key)) {
            dotnet.invokeMethodAsync("FocusFromKeys", Number(e.key));
        }
    };
    const onPop = () => {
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
            if (window.matchMedia("(max-width: 700px)").matches) {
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
