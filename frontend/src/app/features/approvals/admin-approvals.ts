import {
  ChangeDetectionStrategy,
  Component,
  DestroyRef,
  computed,
  inject,
  signal,
} from '@angular/core';

import { RouterLink } from '@angular/router';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { PagedResult } from '../../core/api/paged-result';
import { TranslationService } from '../../core/i18n/translation.service';
import { EventsApiService } from '../events/events-api.service';
import { EventDetail, MAX_REJECTION_REASON_LENGTH } from '../events/events.models';
import { EventStatusBadge } from '../events/event-status-badge/event-status-badge';
import { LocalisedDatePipe } from '../../core/i18n/localised-date.pipe';

/**
 * The Admin queue: what is waiting, who submitted it, and approve or send back without
 * leaving the screen. Approving has no venue step; sending back needs a reason.
 */
@Component({
  selector: 'app-admin-approvals',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [LocalisedDatePipe, RouterLink, EventStatusBadge],
  templateUrl: './admin-approvals.html',
  styleUrl: './admin-approvals.scss',
})
export class AdminApprovals {
  private readonly api = inject(EventsApiService);
  private readonly destroyRef = inject(DestroyRef);
  protected readonly i18n = inject(TranslationService);

  protected readonly maxReasonLength = MAX_REJECTION_REASON_LENGTH;

  protected readonly page = signal(1);
  protected readonly result = signal<PagedResult<EventDetail> | null>(null);
  protected readonly loading = signal(false);
  protected readonly failed = signal(false);

  /** The row an action is running on, so only its buttons go quiet. */
  protected readonly busyId = signal<string | null>(null);
  protected readonly actionError = signal<string | null>(null);

  /** Per-row reasons. A Map in a signal, so typing on one row does not redraw the others. */
  protected readonly reasons = signal<Record<string, string>>({});

  protected readonly items = computed(() => this.result()?.items ?? []);
  protected readonly totalCount = computed(() => this.result()?.totalCount ?? 0);
  protected readonly hasPrevious = computed(() => this.result()?.hasPrevious ?? false);
  protected readonly hasNext = computed(() => this.result()?.hasNext ?? false);

  protected readonly isEmpty = computed(
    () => !this.loading() && !this.failed() && this.items().length === 0,
  );

  constructor() {
    this.load();
  }

  protected reasonFor(id: string): string {
    return this.reasons()[id] ?? '';
  }

  protected onReasonInput(id: string, value: string): void {
    this.reasons.update((current) => ({ ...current, [id]: value }));
  }

  protected canReject(id: string): boolean {
    return this.reasonFor(id).trim().length > 0 && this.busyId() !== id;
  }

  protected goTo(page: number): void {
    this.page.set(page);
    this.load();
  }

  protected approve(event: EventDetail): void {
    this.run(event.id, () => this.api.approve(event.id));
  }

  protected reject(event: EventDetail): void {
    const reason = this.reasonFor(event.id).trim();
    if (!reason) {
      return;
    }

    this.run(event.id, () => this.api.reject(event.id, reason));
  }

  private run(id: string, call: () => ReturnType<EventsApiService['approve']>): void {
    this.busyId.set(id);
    this.actionError.set(null);

    call()
      .pipe(takeUntilDestroyed(this.destroyRef))
      .subscribe({
        next: () => {
          this.busyId.set(null);
          this.load();
        },
        error: (error: { error?: { detail?: string } }) => {
          this.busyId.set(null);
          this.actionError.set(
            error?.error?.detail ?? this.i18n.t('adminApprovals.actionFailedGeneric'),
          );
        },
      });
  }

  private load(): void {
    this.loading.set(true);
    this.failed.set(false);

    this.api
      .pendingApproval(this.page())
      .pipe(takeUntilDestroyed(this.destroyRef))
      .subscribe({
        next: (result) => {
          this.result.set(result);
          this.loading.set(false);
        },
        error: () => {
          this.failed.set(true);
          this.loading.set(false);
        },
      });
  }
}
