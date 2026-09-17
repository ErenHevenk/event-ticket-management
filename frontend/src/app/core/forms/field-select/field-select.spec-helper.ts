function fieldSelectTrigger(root: ParentNode, triggerSelector: string): HTMLButtonElement {
  const trigger =
    (root.querySelector(`${triggerSelector}.field-select__trigger`) as HTMLButtonElement | null) ??
    (root.querySelector(`${triggerSelector}[role="combobox"]`) as HTMLButtonElement | null);

  if (trigger) {
    return trigger;
  }

  const host = root.querySelector(triggerSelector);
  const nested = host?.querySelector('.field-select__trigger') as HTMLButtonElement | null;
  if (nested) {
    return nested;
  }

  throw new Error(`field-select trigger not found: ${triggerSelector}`);
}

function fieldSelectOptions(root: ParentNode): HTMLButtonElement[] {
  const local = Array.from(root.querySelectorAll<HTMLButtonElement>('.field-select__option'));
  if (local.length > 0) {
    return local;
  }

  // The open list is body-mounted so overflow:hidden bars cannot clip it.
  return Array.from(document.querySelectorAll<HTMLButtonElement>('.field-select__option'));
}

/** Opens a field-select and picks an option by its stored value. */
export function chooseFieldSelect(
  root: ParentNode,
  triggerSelector: string,
  value: string,
  refresh?: () => void,
): void {
  const trigger = fieldSelectTrigger(root, triggerSelector);

  trigger.click();
  refresh?.();

  const option = fieldSelectOptions(root).find(
    (element) => (element.getAttribute('data-value') ?? '') === value,
  );

  if (!option) {
    throw new Error(`field-select option not found for value: ${value}`);
  }

  option.click();
  refresh?.();
}

/** Opens a field-select and returns every option label currently offered. */
export function fieldSelectOptionLabels(
  root: ParentNode,
  triggerSelector: string,
  refresh?: () => void,
): string[] {
  const trigger = fieldSelectTrigger(root, triggerSelector);
  const alreadyOpen = trigger.getAttribute('aria-expanded') === 'true';

  if (!alreadyOpen) {
    trigger.click();
    refresh?.();
  }

  return fieldSelectOptions(root).map((option) => option.textContent!.trim());
}
