import {
  ChangeDetectionStrategy,
  Component,
  DestroyRef,
  computed,
  inject,
  signal,
} from '@angular/core';
import { DecimalPipe } from '@angular/common';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { formatTry } from '../../../core/i18n/format-try';
import { StarRating } from '../../../shared/ui/star-rating/star-rating';
import { TranslationService } from '../../../core/i18n/translation.service';
import { eventCategoryLabel } from '../../categories/categories.models';
import { ReportsApiService } from '../reports-api.service';
import { CategoryReportRow, OrganizerReport } from '../reports.models';

@Component({
  selector: 'app-organizer-reports',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [DecimalPipe, StarRating],
  templateUrl: './organizer-reports.html',
  styleUrl: './organizer-reports.scss',
})
export class OrganizerReports {
  private readonly api = inject(ReportsApiService);
  private readonly destroyRef = inject(DestroyRef);
  protected readonly i18n = inject(TranslationService);

  protected readonly report = signal<OrganizerReport | null>(null);
  protected readonly loading = signal(true);
  protected readonly failed = signal(false);

  protected readonly isEmpty = computed(
    () => !this.loading() && !this.failed() && this.report()?.totalEvents === 0,
  );

  constructor() {
    this.load();
  }

  protected retry(): void {
    this.load();
  }

  private load(): void {
    this.loading.set(true);
    this.failed.set(false);

    this.api
      .report()
      .pipe(takeUntilDestroyed(this.destroyRef))
      .subscribe({
        next: (report) => {
          this.report.set(report);
          this.loading.set(false);
        },
        error: () => {
          this.failed.set(true);
          this.loading.set(false);
        },
      });
  }

  protected money(amount: number): string {
    return formatTry(amount, this.i18n.language());
  }

  /** ADR-0208: the shipped ten translate, anything an Admin typed reads as typed. */
  protected readonly categoryLabel = (row: CategoryReportRow) =>
    eventCategoryLabel(this.i18n, row);
}
