import {
  ChangeDetectionStrategy,
  Component,
  DestroyRef,
  computed,
  inject,
  signal,
} from '@angular/core';

import { FormControl, FormsModule, ReactiveFormsModule } from '@angular/forms';
import { RouterLink } from '@angular/router';
import { debounceTime, distinctUntilChanged } from 'rxjs';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { PagedResult } from '../../../core/api/paged-result';
import { FieldSelect, FieldSelectOption } from '../../../core/forms/field-select/field-select';
import { TranslationService } from '../../../core/i18n/translation.service';
import { EventsApiService } from '../events-api.service';
import {
  EventListItem,
  EventStatus,
  eventPriceLabel,
  isEditable,
  isOnTheBoard,
  organizerActions,
} from '../events.models';
import { EventStatusBadge } from '../event-status-badge/event-status-badge';
import { LocalisedDatePipe } from '../../../core/i18n/localised-date.pipe';

/**
 * The statuses an **organizer** can move an event to from this grid.
 *
 * `Published` and `Draft` are not here even though the lifecycle allows both: approving a
 * submission and sending one back are an Admin's, and they happen on the approvals screen.
 * This list is `organizerActions`, not `allowedTransitions`.
 */
type ActionTarget = 'PendingApproval' | 'RegistrationClosed' | 'Completed' | 'Cancelled';

@Component({
  selector: 'app-organizer-events',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [FieldSelect, FormsModule, LocalisedDatePipe, ReactiveFormsModule, RouterLink, EventStatusBadge],
  templateUrl: './organizer-events.html',
  styleUrl: './organizer-events.scss',
})
export class OrganizerEvents {
  private readonly api = inject(EventsApiService);
  private readonly destroyRef = inject(DestroyRef);
  protected readonly i18n = inject(TranslationService);

  /** The same answer the participant card and the detail give. */
  protected readonly priceLabel = (event: EventListItem) =>
    eventPriceLabel(this.i18n, event.price);

  protected readonly statuses: readonly EventStatus[] = [
    'Draft',
    'Published',
    'RegistrationClosed',
    'Completed',
  ];

  protected readonly statusOptions = computed((): readonly FieldSelectOption[] => [
    { value: '', label: this.i18n.t('organizerEvents.anyStatus') },
    ...this.statuses.map((status) => ({
      value: status,
      label: this.i18n.t('eventStatus.' + status),
    })),
  ]);

  protected readonly search = new FormControl('', { nonNullable: true });
  protected readonly status = signal<EventStatus | ''>('');
  protected readonly page = signal(1);

  protected readonly result = signal<PagedResult<EventListItem> | null>(null);
  protected readonly loading = signal(false);
  protected readonly failed = signal(false);

  /** The row an action is running on, so only its buttons go quiet. */
  protected readonly busyId = signal<string | null>(null);
  protected readonly actionError = signal<string | null>(null);

  /** The event whose cancel is waiting on the "Are you sure?" message. */
  protected readonly confirmingCancel = signal<EventListItem | null>(null);

  protected readonly items = computed(() => this.result()?.items ?? []);
  protected readonly totalCount = computed(() => this.result()?.totalCount ?? 0);
  protected readonly hasPrevious = computed(() => this.result()?.hasPrevious ?? false);
  protected readonly hasNext = computed(() => this.result()?.hasNext ?? false);

  protected readonly isEmpty = computed(
    () => !this.loading() && !this.failed() && this.items().length === 0,
  );

  constructor() {
    this.search.valueChanges
      .pipe(debounceTime(300), distinctUntilChanged(), takeUntilDestroyed())
      .subscribe(() => {
        this.page.set(1);
        this.load();
      });

    this.load();
  }

  protected onStatusChange(value: string): void {
    this.status.set(value as EventStatus | '');
    this.page.set(1);
    this.load();
  }

  protected goTo(page: number): void {
    this.page.set(page);
    this.load();
  }

  protected canEdit(status: EventStatus): boolean {
    return isEditable(status);
  }

  /**
   * The moves this event may make next. Taken from the same table the API enforces, so a
   * button that would answer 409 is never drawn in the first place.
   */
  protected actionsFor(status: EventStatus): ActionTarget[] {
    return organizerActions(status) as ActionTarget[];
  }

  protected labelFor(target: ActionTarget): string {
    return this.i18n.t(`organizerEvents.action.${target}`);
  }

  protected run(event: EventListItem, target: ActionTarget): void {
    if (target === 'Cancelled') {
      this.confirmingCancel.set(event);
      this.actionError.set(null);
      return;
    }

    this.execute(event, target);
  }

  protected abortCancel(): void {
    this.confirmingCancel.set(null);
  }

  protected confirmCancel(): void {
    const event = this.confirmingCancel();
    if (!event) {
      return;
    }

    this.confirmingCancel.set(null);
    this.execute(event, 'Cancelled');
  }

  /** Escape dismisses the confirm the same way Go Back does. */
  protected onConfirmKeydown(event: KeyboardEvent): void {
    if (event.key === 'Escape') {
      this.abortCancel();
    }
  }

  private execute(event: EventListItem, target: ActionTarget): void {
    this.busyId.set(event.id);
    this.actionError.set(null);

    const call = {
      PendingApproval: () => this.api.submitForApproval(event.id),
      RegistrationClosed: () => this.api.closeRegistration(event.id),
      Completed: () => this.api.complete(event.id),
      Cancelled: () => this.api.cancel(event.id),
    }[target];

    call()
      .pipe(takeUntilDestroyed(this.destroyRef))
      .subscribe({
        next: () => {
          this.busyId.set(null);
          this.load();
        },
        error: (error: { error?: { detail?: string } }) => {
          this.busyId.set(null);
          // The API's detail is written for a person - "Main Auditorium is already taken
          // by 'Jazz Night'..." - so it is shown rather than replaced with a generic line.
          this.actionError.set(
            error?.error?.detail ?? this.i18n.t('organizerEvents.actionFailedGeneric'),
          );
        },
      });
  }

  private load(): void {
    this.loading.set(true);
    this.failed.set(false);

    this.api
      .mine(this.search.value.trim() || null, this.status() || null, this.page())
      .pipe(takeUntilDestroyed(this.destroyRef))
      .subscribe({
        next: (result) => {
          const items = result.items.filter((event) => isOnTheBoard(event.status));
          const dropped = result.items.length - items.length;
          this.result.set(
            dropped === 0
              ? result
              : {
                  ...result,
                  items,
                  totalCount: Math.max(0, result.totalCount - dropped),
                },
          );
          this.loading.set(false);
        },
        error: () => {
          this.failed.set(true);
          this.loading.set(false);
        },
      });
  }
}
