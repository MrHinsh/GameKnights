// A modal <dialog> traps focus and closes on Escape by itself; this opens it and reports a close back to the page.
export function open(dialog, dotnetRef) {
  if (!dialog || dialog.open) return;
  dialog.addEventListener('close', () => dotnetRef.invokeMethodAsync('Closed'), { once: true });
  // Escape in a combobox whose list is open closes the list only (as a combobox does), not the sheet.
  if (!dialog.dataset.comboEscape) {
    dialog.dataset.comboEscape = '1';
    dialog.addEventListener('keydown', e => {
      if (e.key === 'Escape' && e.target?.getAttribute?.('role') === 'combobox' && e.target.getAttribute('aria-expanded') === 'true') e.preventDefault();
    });
  }
  dialog.showModal();
}

export function close(dialog) {
  if (dialog?.open) dialog.close();
}
