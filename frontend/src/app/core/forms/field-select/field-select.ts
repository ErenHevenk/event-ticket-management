import {
  Component,
  DestroyRef,
  ElementRef,
  afterRenderEffect,
  computed,
  forwardRef,
  inject,
  input,
  signal,
  untracked,
  viewChild,
} from '@angular/core';
import { ControlValueAccessor, NG_VALUE_ACCESSOR } from '@angular/forms';
import { NavigationStart, Router } from '@angular/router';
import { filter } from 'rxjs';

export interface FieldSelectOption {
  readonly value: string;
  readonly label: string;
}

/**
 * A listbox that drops flush under its trigger, the same width - native <select> menus
 * cannot be aligned or sized that way. Used anywhere a .field__control select used to sit.
 */
@Component({
  selector: 'app-field-select',
  standalone: true,
  imports: [],
  templateUrl: './field-select.html',
  styleUrl: './field-select.scss',
  providers: [
    {
      provide: NG_VALUE_ACCESSOR,
      useExisting: forwardRef(() => FieldSelect),
      multi: true,
    },
  ],
  host: {
    class: 'field-select',
    // Static `id="…"` on <app-field-select> would duplicate the trigger id and steal # queries / label[for].
    '[attr.id]': 'null',
    '[class.field-select--open]': 'open()',
    '[class.field-select--custom-trigger]': 'usesCustomTrigger()',
    '(document:click)': 'onDocumentClick($event)',
    '(document:keydown.escape)': 'close()',
  },
})
export class FieldSelect implements ControlValueAccessor {
  private readonly destroyRef = inject(DestroyRef);
  private readonly router = inject(Router);
  private readonly elementRef = inject(ElementRef<HTMLElement>);
  private readonly optionsPanel = viewChild<ElementRef<HTMLUListElement>>('optionsPanel');

  readonly id = input<string>();
  readonly placeholder = input('');
  readonly options = input.required<readonly FieldSelectOption[]>();
  readonly triggerClass = input('field__control');
  readonly ariaLabel = input<string | null>(null);
  readonly ariaInvalid = input<string | null>(null);

  protected readonly open = signal(false);
  protected readonly value = signal('');
  protected readonly disabled = signal(false);
  protected readonly panelStyle = signal<Record<string, string>>({});
  protected readonly panelVisible = signal(false);

  /** The opening click also reaches `document`; ignore that one close pass. */
  private ignoreNextDocumentClick = false;
  private panelPrepared = false;

  protected readonly optionsId = computed(() => {
    const id = this.id();
    return id ? `${id}-list` : undefined;
  });

  protected readonly displayLabel = computed(() => {
    const current = this.value();
    const match = this.options().find((option) => option.value === current);
    return match?.label ?? this.placeholder();
  });

  protected readonly isPlaceholder = computed(() => {
    const current = this.value();
    return !this.options().some((option) => option.value === current);
  });

  protected readonly usesCustomTrigger = computed(() => this.triggerClass() !== 'field__control');

  protected readonly triggerClasses = computed(
    () => `field-select__trigger ${this.triggerClass()}`.trim(),
  );

  private onChange: (value: string) => void = () => {};
  private onTouched: () => void = () => {};

  constructor() {
    afterRenderEffect(() => {
      if (!this.open()) {
        this.panelPrepared = false;
        return;
      }

      if (this.panelPrepared) {
        return;
      }

      this.panelPrepared = true;

      untracked(() => {
        this.mountPanel();
        this.syncPanelPosition();
        this.bindPanelReposition();
        this.panelVisible.set(true);
      });
    });

    const navigationSubscription = this.router.events
      .pipe(filter((event): event is NavigationStart => event instanceof NavigationStart))
      .subscribe(() => this.close());

    this.destroyRef.onDestroy(() => {
      navigationSubscription.unsubscribe();
      this.unbindPanelReposition();
      this.restorePanelToHost();
    });
  }

  writeValue(value: string | null): void {
    this.value.set(value ?? '');
  }

  registerOnChange(fn: (value: string) => void): void {
    this.onChange = fn;
  }

  registerOnTouched(fn: () => void): void {
    this.onTouched = fn;
  }

  setDisabledState(disabled: boolean): void {
    this.disabled.set(disabled);
  }

  protected toggle(event: Event): void {
    event.stopPropagation();
    if (this.disabled()) {
      return;
    }

    this.ignoreNextDocumentClick = true;
    if (this.open()) {
      this.close();
      return;
    }

    this.panelVisible.set(false);
    this.open.set(true);
    this.onTouched();
    this.syncPanelPosition();
  }

  protected choose(optionValue: string, event: Event): void {
    event.stopPropagation();
    this.value.set(optionValue);
    this.onChange(optionValue);
    this.onTouched();
    this.close();
  }

  protected close(): void {
    this.panelPrepared = false;
    this.panelVisible.set(false);
    this.restorePanelToHost();
    this.unbindPanelReposition();
    this.panelStyle.set({});
    this.open.set(false);
  }

  protected onDocumentClick(event: Event): void {
    if (this.ignoreNextDocumentClick) {
      this.ignoreNextDocumentClick = false;
      return;
    }

    const target = event.target as Node;
    const panel = this.optionsPanel()?.nativeElement;
    if (
      this.elementRef.nativeElement.contains(target) ||
      (panel !== undefined && panel.contains(target))
    ) {
      return;
    }

    this.close();
  }

  private readonly repositionPanel = () => this.syncPanelPosition();

  private bindPanelReposition(): void {
    this.unbindPanelReposition();
    window.addEventListener('scroll', this.repositionPanel, true);
    window.addEventListener('resize', this.repositionPanel);
  }

  private unbindPanelReposition(): void {
    window.removeEventListener('scroll', this.repositionPanel, true);
    window.removeEventListener('resize', this.repositionPanel);
  }

  /** Body-mounted so overflow:hidden bars cannot clip the list; sized to the trigger. */
  private mountPanel(): void {
    const panel = this.optionsPanel()?.nativeElement;
    if (!panel || panel.parentElement === document.body) {
      return;
    }

    document.body.appendChild(panel);
  }

  private restorePanelToHost(): void {
    const panel = this.optionsPanel()?.nativeElement;
    const host = this.elementRef.nativeElement;
    if (panel && panel.parentElement === document.body) {
      host.appendChild(panel);
    }
  }

  private syncPanelPosition(): void {
    if (!this.open()) {
      return;
    }

    const trigger = this.elementRef.nativeElement.querySelector(
      '.field-select__trigger',
    ) as HTMLElement | null;

    if (!trigger) {
      return;
    }

    const rect = trigger.getBoundingClientRect();
    const width = `${rect.width}px`;
    const viewportGap = 8;
    const maxHeight = Math.min(
      14 * 16,
      window.innerHeight - rect.bottom - viewportGap,
      window.innerHeight * 0.4,
    );

    this.panelStyle.set({
      position: 'fixed',
      top: `${rect.bottom - 1}px`,
      left: `${rect.left}px`,
      width,
      minWidth: width,
      maxWidth: width,
      maxHeight: `${Math.max(maxHeight, 8 * 16)}px`,
    });
  }
}
