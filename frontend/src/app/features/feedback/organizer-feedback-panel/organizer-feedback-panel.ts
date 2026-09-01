import { HttpErrorResponse } from '@angular/common/http';
import { ChangeDetectionStrategy, Component, computed, effect, inject, input, signal } from '@angular/core';
import { DatePipe, DecimalPipe } from '@angular/common';
import { StarRating } from '../../../shared/ui/star-rating/star-rating';
import { AiApiService } from '../../ai/ai-api.service';
import { AiFailureReason, describeFailure } from '../../ai/ai.models';
import { FeedbackApiService } from '../feedback-api.service';
import { Feedback, FeedbackSummaryStats, PagedResult, RATING_RANGE } from '../feedback.models';

const PAGE_SIZE = 10;

/**
 * What an organizer sees after their event: the average, how the stars are spread, every
 * comment, and an optional short summary of them.
 *
 * The summary is an extra view, never a replacement. The comments below it stay exactly as
 * participants wrote them, and the button can fail without taking anything else with it.
 */
@Component({
  selector: 'app-organizer-feedback-panel',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [DatePipe, DecimalPipe, StarRating],
  templateUrl: './organizer-feedback-panel.html',
  styleUrl: './organizer-feedback-panel.scss',
})
export class OrganizerFeedbackPanel {
  private readonly feedbackApi = inject(FeedbackApiService);
  private readonly aiApi = inject(AiApiService);

  /** Bound from the route parameter of the same name. */
  readonly eventId = input.required<string>();

  protected readonly stars = [...Array(RATING_RANGE.max - RATING_RANGE.min + 1)]
    .map((_, index) => RATING_RANGE.max - index);

  protected readonly summary = signal<FeedbackSummaryStats | null>(null);
  protected readonly page = signal<PagedResult<Feedback> | null>(null);
  protected readonly currentPage = signal(1);
  protected readonly loadError = signal<string | null>(null);
  protected readonly loading = signal(false);

  protected readonly assistState = signal<'idle' | 'working' | 'ready' | 'failed'>('idle');
  protected readonly assistText = signal('');
  protected readonly assistFailure = signal<AiFailureReason | null>(null);
  protected readonly assistMessage = computed(() => describeFailure(this.assistFailure()));

  protected readonly hasFeedback = computed(() => (this.summary()?.totalCount ?? 0) > 0);

  constructor() {
    effect(() => {
      // Re-runs whenever the route points at a different event, or the page changes.
      const eventId = this.eventId();
      const page = this.currentPage();
      this.load(eventId, page);
    });
  }

  /** How wide to draw the bar for one star, as a share of the largest bucket. */
  protected barWidth(star: number): number {
    const distribution = this.summary()?.ratingDistribution;
    if (!distribution) {
      return 0;
    }

    const counts = Object.values(distribution);
    const largest = Math.max(...counts, 0);

    // Scaling to the largest bucket rather than to the total keeps the shape readable when
    // one rating dominates, which is the usual case.
    return largest === 0 ? 0 : Math.round(((distribution[String(star)] ?? 0) / largest) * 100);
  }

  protected countFor(star: number): number {
    return this.summary()?.ratingDistribution[String(star)] ?? 0;
  }

  protected goToPage(page: number): void {
    this.currentPage.set(page);
  }

  protected summarise(): void {
    if (this.assistState() === 'working') {
      return;
    }

    this.assistState.set('working');
    this.assistFailure.set(null);

    this.aiApi.summarizeFeedbacks(this.eventId()).subscribe((response) => {
      if (response.success && response.text) {
        this.assistText.set(response.text);
        this.assistState.set('ready');
        return;
      }

      this.assistFailure.set(response.failureReason);
      this.assistState.set('failed');
    });
  }

  protected dismissSummary(): void {
    this.assistState.set('idle');
    this.assistText.set('');
    this.assistFailure.set(null);
  }

  private load(eventId: string, page: number): void {
    this.loading.set(true);
    this.loadError.set(null);

    this.feedbackApi.summary(eventId).subscribe({
      next: (summary) => this.summary.set(summary),
      error: (error: HttpErrorResponse) => this.loadError.set(describeLoadError(error)),
    });

    this.feedbackApi.list(eventId, page, PAGE_SIZE).subscribe({
      next: (result) => {
        this.page.set(result);
        this.loading.set(false);
      },
      error: (error: HttpErrorResponse) => {
        this.loadError.set(describeLoadError(error));
        this.loading.set(false);
      },
    });
  }
}

function describeLoadError(error: HttpErrorResponse): string {
  switch (error.status) {
    case 401:
      return 'Your session has expired. Sign in again.';
    case 403:
      return 'You can only read feedback for events you organize.';
    case 404:
      return 'This event does not exist.';
    case 0:
      return 'The server could not be reached.';
    default:
      return 'Feedback could not be loaded.';
  }
}
