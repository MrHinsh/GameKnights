// A modal <dialog> traps focus and closes on Escape by itself; this opens it and reports a close back to the page.
export function open(dialog, dotnetRef) {
  if (!dialog || dialog.open) return;
  dialog.addEventListener('close', () => dotnetRef.invokeMethodAsync('Closed'), { once: true });
  dialog.showModal();
}

export function close(dialog) {
  if (dialog?.open) dialog.close();
}
