import { ChangeDetectionStrategy, Component, DestroyRef, computed, inject, signal } from '@angular/core';
import { DatePipe } from '@angular/common';
import { FormControl, ReactiveFormsModule } from '@angular/forms';
import { RouterLink } from '@angular/router';
import { debounceTime, distinctUntilChanged } from 'rxjs';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { EventsApiService } from '../events-api.service';
import { EventStatus, OrganizerReport } from '../events.models';
import { EventStatusBadge } from '../event-status-badge/event-status-badge';

/**
 * The organizer's events side by side: what each one filled, who came, and what they scored.
 *
 * The two percentages are deliberately separate columns rather than one (ADR-0205). Fill is
 * how much of the room was claimed; turnout is how many of the people who claimed a seat
 * actually arrived. The screen says so in a line above the table, because a reader who
 * assumes they are the same number will misread every row.
 */
@Component({
  selector: 'app-organizer-reports',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [DatePipe, ReactiveFormsModule, RouterLink, EventStatusBadge],
  templateUrl: './organizer-reports.html',
  styleUrl: './organizer-reports.scss',
})
export class OrganizerReports {
  private readonly api = inject(EventsApiService);
  private readonly destroyRef = inject(DestroyRef);

  protected readonly statuses: readonly EventStatus[] = [
    'Draft',
    'Published',
    'RegistrationClosed',
    'Completed',
    'Cancelled',
  ];

  protected readonly search = new FormControl('', { nonNullable: true });
  protected readonly status = signal<EventStatus | ''>('');
  protected readonly page = signal(1);

  protected readonly report = signal<OrganizerReport | null>(null);
  protected readonly loading = signal(false);
  protected readonly failed = signal(false);

  protected readonly rows = computed(() => this.report()?.items ?? []);
  protected readonly totals = computed(() => this.report()?.totals ?? null);
  protected readonly hasPrevious = computed(() => this.report()?.hasPrevious ?? false);
  protected readonly hasNext = computed(() => this.report()?.hasNext ?? false);

  protected readonly isEmpty = computed(
    () => !this.loading() && !this.failed() && this.rows().length === 0,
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

  /** A rating of 0 means nobody answered, not a score of zero: the scale starts at 1. */
  protected ratingLabel(average: number, answers: number): string {
    return answers === 0 ? '—' : `${average.toFixed(2)} (${answers})`;
  }

  private load(): void {
    this.loading.set(true);
    this.failed.set(false);

    this.api
      .report(this.search.value.trim() || null, this.status() || null, this.page())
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
}
