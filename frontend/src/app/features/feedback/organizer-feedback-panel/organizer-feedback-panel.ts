import { HttpErrorResponse } from '@angular/common/http';
import { ChangeDetectionStrategy, Component, computed, effect, inject, input, signal } from '@angular/core';
import { DecimalPipe } from '@angular/common';
import { TranslationService } from '../../../core/i18n/translation.service';
import { StarRating } from '../../../shared/ui/star-rating/star-rating';
import { AiApiService } from '../../ai/ai-api.service';
import { AiFailureReason, describeFailure } from '../../ai/ai.models';
import { FeedbackApiService } from '../feedback-api.service';
import { Feedback, FeedbackSummaryStats, PagedResult, RATING_RANGE } from '../feedback.models';
import { LocalisedDatePipe } from '../../../core/i18n/localised-date.pipe';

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
  imports: [LocalisedDatePipe, DecimalPipe, StarRating],
  templateUrl: './organizer-feedback-panel.html',
  styleUrl: './organizer-feedback-panel.scss',
})
export class OrganizerFeedbackPanel {
  private readonly feedbackApi = inject(FeedbackApiService);
  private readonly aiApi = inject(AiApiService);

  protected readonly i18n = inject(TranslationService);

  /** Bound from the route parameter of the same name. */
  readonly eventId = input.required<string>();

  protected readonly stars = [...Array(RATING_RANGE.max - RATING_RANGE.min + 1)]
    .map((_, index) => RATING_RANGE.max - index);

  protected readonly summary = signal<FeedbackSummaryStats | null>(null);
  protected readonly page = signal<PagedResult<Feedback> | null>(null);
  protected readonly currentPage = signal(1);

  // Two calls, two errors. A single shared one meant a failed summary blanked the whole
  // screen, comments included, even though the list request had already come back fine.
  protected readonly summaryError = signal<string | null>(null);
  protected readonly listError = signal<string | null>(null);

  protected readonly loading = signal(false);

  /**
   * Identifies the load a response belongs to, so a slower request cannot win by landing
   * last. The reachable way to get two loads in flight is to open a different event before
   * the first has answered; paging cannot, because the pager's buttons are drawn from the
   * loaded result rather than from `currentPage`, so clicking Next twice quickly asks for the
   * same page twice instead of skipping ahead.
   */
  private loadToken = 0;

  /** So a change of event can be told apart from a change of page. */
  private lastEventId: string | null = null;

  protected readonly assistState = signal<'idle' | 'working' | 'ready' | 'failed'>('idle');
  protected readonly assistText = signal('');
  protected readonly assistFailure = signal<AiFailureReason | null>(null);
  protected readonly assistMessage = computed(() => describeFailure(this.assistFailure()));

  protected readonly hasFeedback = computed(() => (this.summary()?.totalCount ?? 0) > 0);

  constructor() {
    effect(() => {
      // Only the event is tracked here. Paging loads directly from goToPage, which keeps this
      // effect from re-running on a page change and lets it do one thing: start the new event
      // at page one. Without that reset, opening event B from page 3 of event A asks for a
      // page B may not have, and an empty result took the pager away with it - leaving no way
      // back to page one.
      const eventId = this.eventId();

      if (eventId === this.lastEventId) {
        return;
      }

      this.lastEventId = eventId;
      this.currentPage.set(1);
      this.load(eventId, 1);
    });
  }

  /** How wide to draw the bar for one star, as a share of all responses. */
  protected barWidth(star: number): number {
    const stats = this.summary();
    if (!stats || stats.totalCount === 0) {
      return 0;
    }

    // Scaled to the total, not to the largest bucket. The two only part company when the
    // ratings are spread evenly - once one of them dominates, that bucket is most of the
    // total anyway - and an even spread is exactly what the old scaling drew wrong: counts
    // of 1/1/0/1/0 came out as three full-width bars, so an average of 3.67 read as
    // unanimous. The exact count is printed beside every bar either way.
    return Math.round(((stats.ratingDistribution[String(star)] ?? 0) / stats.totalCount) * 100);
  }

  protected countFor(star: number): number {
    return this.summary()?.ratingDistribution[String(star)] ?? 0;
  }

  protected goToPage(page: number): void {
    this.currentPage.set(page);
    this.load(this.eventId(), page);
  }

  protected summarise(): void {
    if (this.assistState() === 'working') {
      return;
    }

    this.assistState.set('working');
    this.assistFailure.set(null);

    this.aiApi.summarizeFeedbacks(this.eventId()).subscribe((response) => {
      if (response.success && response.text?.trim()) {
        this.assistText.set(response.text);
        this.assistState.set('ready');
        return;
      }

      // A success carrying nothing is not the same as a failure with no reason given. An
      // empty string is falsy, so this used to fall through with failureReason still null and
      // show the catch-all wording, hiding the EmptyResponse message written for this case.
      this.assistFailure.set(response.success ? 'EmptyResponse' : response.failureReason);
      this.assistState.set('failed');
    });
  }

  protected dismissSummary(): void {
    this.assistState.set('idle');
    this.assistText.set('');
    this.assistFailure.set(null);
  }

  private load(eventId: string, page: number): void {
    const token = ++this.loadToken;

    this.loading.set(true);
    this.summaryError.set(null);
    this.listError.set(null);

    if (page === 1) {
      this.summary.set(null);
      this.page.set(null);
      this.assistState.set('idle');
      this.assistText.set('');
      this.assistFailure.set(null);
    }

    this.feedbackApi.summary(eventId).subscribe({
      next: (summary) => {
        if (token === this.loadToken) {
          this.summary.set(summary);
        }
      },
      error: (error: HttpErrorResponse) => {
        if (token === this.loadToken) {
          this.summaryError.set(describeLoadError(error));
        }
      },
    });

    this.feedbackApi.list(eventId, page, PAGE_SIZE).subscribe({
      next: (result) => {
        if (token !== this.loadToken) {
          return;
        }

        this.page.set(result);
        this.loading.set(false);
      },
      error: (error: HttpErrorResponse) => {
        if (token !== this.loadToken) {
          return;
        }

        this.listError.set(describeLoadError(error));
        this.loading.set(false);
      },
    });
  }
}

/**
 * A translation key rather than a sentence, so an error already on screen re-reads itself in
 * the next language instead of staying in the one that was active when the call failed.
 */
function describeLoadError(error: HttpErrorResponse): string {
  switch (error.status) {
    case 401:
      return 'feedback.panel.errorSessionExpired';
    case 403:
      return 'feedback.panel.errorNotOrganizer';
    case 404:
      return 'feedback.panel.errorEventGone';
    case 0:
      return 'feedback.panel.errorOffline';
    default:
      return 'feedback.panel.errorGeneric';
  }
}
