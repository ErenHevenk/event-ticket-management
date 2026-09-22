import { ChangeDetectionStrategy, Component, DestroyRef, computed, inject, signal } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { PagedResult } from '../../../core/api/paged-result';
import { TranslationService } from '../../../core/i18n/translation.service';
import { LocalisedDatePipe } from '../../../core/i18n/localised-date.pipe';
import { OrganizersApiService } from '../organizers-api.service';
import { OrganizerListItem } from '../organizers.models';

/**
 * The Admin's organizer directory: who has registered, and who is still waiting to be let in.
 * Deliberately its own screen rather than a tab bolted onto AdminApprovals - that screen
 * approves events (ADR-0016), this one approves accounts, a different queue entirely.
 */
@Component({
  selector: 'app-admin-organizers',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [LocalisedDatePipe],
  templateUrl: './admin-organizers.html',
  styleUrl: './admin-organizers.scss',
})
export class AdminOrganizers {
  private readonly api = inject(OrganizersApiService);
  private readonly destroyRef = inject(DestroyRef);
  protected readonly i18n = inject(TranslationService);

  protected readonly page = signal(1);
  protected readonly result = signal<PagedResult<OrganizerListItem> | null>(null);
  protected readonly loading = signal(false);
  protected readonly failed = signal(false);

  /** The row an action is running on, so only its button goes quiet. */
  protected readonly busyId = signal<string | null>(null);
  protected readonly actionError = signal<string | null>(null);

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

  protected goTo(page: number): void {
    this.page.set(page);
    this.load();
  }

  protected approve(organizer: OrganizerListItem): void {
    this.busyId.set(organizer.id);
    this.actionError.set(null);

    this.api
      .approve(organizer.id)
      .pipe(takeUntilDestroyed(this.destroyRef))
      .subscribe({
        next: () => {
          this.busyId.set(null);
          this.load();
        },
        error: (error: { error?: { detail?: string } }) => {
          this.busyId.set(null);
          this.actionError.set(
            error?.error?.detail ?? this.i18n.t('adminOrganizers.actionFailedGeneric'),
          );
        },
      });
  }

  private load(): void {
    this.loading.set(true);
    this.failed.set(false);

    this.api
      .list(this.page())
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
