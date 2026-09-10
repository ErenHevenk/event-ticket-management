import { DecimalPipe } from '@angular/common';
import { HttpErrorResponse } from '@angular/common/http';
import { ChangeDetectionStrategy, Component, computed, effect, inject, input, signal } from '@angular/core';
import { RouterLink } from '@angular/router';
import { AuthService } from '../../../core/auth/auth.service';
import { LocalisedDatePipe } from '../../../core/i18n/localised-date.pipe';
import { TranslationService } from '../../../core/i18n/translation.service';
import { StarRating } from '../../../shared/ui/star-rating/star-rating';
import { EventStatus } from '../../events/events.models';
import { TicketApiService } from '../../tickets/ticket-api.service';
import { FeedbackApiService } from '../feedback-api.service';
import { PublicEventFeedback, RATING_RANGE } from '../feedback.models';

const PAGE_SIZE = 5;

/**
 * What people said about an event, underneath the event page - for a signed-out visitor as
 * much as for anybody else.
 *
 * It reads `GET /api/events/{id}/feedback/public`, which is a different endpoint from the
 * organizer's panel and carries a narrower shape: no reviewer id (ADR-0509). The organizer's
 * panel is a different job for a different reader and is untouched by this.
 *
 * Self-contained on purpose. It takes an event id and, optionally, the status the page
 * already knows, so a page rebuild can drop it in without giving it anything else.
 */
@Component({
  selector: 'app-event-feedback-section',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [DecimalPipe, LocalisedDatePipe, RouterLink, StarRating],
  templateUrl: './event-feedback-section.html',
  styleUrl: './event-feedback-section.scss',
})
export class EventFeedbackSection {
  private readonly feedbackApi = inject(FeedbackApiService);
  private readonly ticketApi = inject(TicketApiService);
  private readonly auth = inject(AuthService);

  protected readonly i18n = inject(TranslationService);

  readonly eventId = input.required<string>();

  /**
   * What the hosting page already knows about the event, so the section does not read it
   * again. It is optional because the section has to work without it - a host that passes
   * nothing simply never offers the way in to the form, and everything else still renders.
   */
  readonly eventStatus = input<EventStatus | null>(null);

  protected readonly stars = [...Array(RATING_RANGE.max - RATING_RANGE.min + 1)]
    .map((_, index) => RATING_RANGE.max - index);

  protected readonly data = signal<PublicEventFeedback | null>(null);
  protected readonly error = signal<string | null>(null);
  protected readonly loading = signal(false);
  protected readonly currentPage = signal(1);

  /** Whether the viewer holds a ticket for this event, and may therefore review it. */
  private readonly holdsTicket = signal(false);

  /**
   * Identifies the load a response belongs to, so a slower request cannot win by landing
   * last - the reachable way to have two in flight is opening another event before the
   * first has answered.
   */
  private loadToken = 0;

  private lastEventId: string | null = null;
  private lastTicketCheck: string | null = null;

  protected readonly hasRatings = computed(() => (this.data()?.totalCount ?? 0) > 0);

  /**
   * Whether to offer the way in to the form. Three things have to hold, and the API decides
   * all of them again: the viewer is a Participant, the event has finished, and they held a
   * ticket for it.
   *
   * What it deliberately does not know is whether they have already reviewed it - there is
   * no read that answers that, and the review of somebody who rated without commenting is
   * not in the list to be found either. `SubmitFeedbackCommandHandler` refuses a second one
   * and the form shows that refusal in the reader's language, which is the honest version of
   * a question this screen cannot answer.
   */
  protected readonly canLeaveOne = computed(
    () =>
      this.auth.role() === 'Participant' &&
      this.eventStatus() === 'Completed' &&
      this.holdsTicket(),
  );

  constructor() {
    effect(() => {
      // Only the event is tracked. Paging loads directly from goToPage, so this stays a
      // "new event starts at page one" effect rather than re-running on every page change.
      const eventId = this.eventId();

      if (eventId === this.lastEventId) {
        return;
      }

      this.lastEventId = eventId;
      this.currentPage.set(1);
      this.load(eventId, 1);
    });

    effect(() => {
      const eventId = this.eventId();
      const isCandidate = this.auth.role() === 'Participant' && this.eventStatus() === 'Completed';

      // The ticket list needs a token. A signed-out visitor asking for it would take a 401
      // on a page that is otherwise entirely public, and the refresh interceptor would send
      // them to sign in from a page they were reading perfectly happily.
      if (!isCandidate) {
        this.holdsTicket.set(false);
        this.lastTicketCheck = null;
        return;
      }

      if (eventId === this.lastTicketCheck) {
        return;
      }

      this.lastTicketCheck = eventId;
      this.holdsTicket.set(false);

      this.ticketApi.mine().subscribe({
        next: (tickets) => {
          if (eventId === this.lastTicketCheck) {
            this.holdsTicket.set(tickets.some((ticket) => ticket.eventId === eventId));
          }
        },
        // Nothing on screen depends on this succeeding. A failed check means no way in is
        // offered, which is the same as the answer for everybody who is not entitled.
        error: () => this.holdsTicket.set(false),
      });
    });
  }

  /** How wide to draw the bar for one star, as a share of every rating. */
  protected barWidth(star: number): number {
    const current = this.data();
    if (!current || current.totalCount === 0) {
      return 0;
    }

    return Math.round(((current.ratingDistribution[String(star)] ?? 0) / current.totalCount) * 100);
  }

  protected countFor(star: number): number {
    return this.data()?.ratingDistribution[String(star)] ?? 0;
  }

  protected goToPage(page: number): void {
    this.currentPage.set(page);
    this.load(this.eventId(), page);
  }

  private load(eventId: string, page: number): void {
    const token = ++this.loadToken;

    this.loading.set(true);
    this.error.set(null);

    this.feedbackApi.publicList(eventId, page, PAGE_SIZE).subscribe({
      next: (result) => {
        if (token !== this.loadToken) {
          return;
        }

        this.data.set(result);
        this.loading.set(false);
      },
      error: (error: HttpErrorResponse) => {
        if (token !== this.loadToken) {
          return;
        }

        this.error.set(describeLoadError(error));
        this.loading.set(false);
      },
    });
  }
}

/**
 * A translation key rather than a sentence, so an error already on screen re-reads itself in
 * the next language instead of staying in the one that was active when the call failed.
 *
 * There is no 401 case and no 403 case, because the read has neither: it is open to anybody,
 * and an event a viewer may not see answers 404 exactly as the event itself does.
 */
function describeLoadError(error: HttpErrorResponse): string {
  switch (error.status) {
    case 404:
      return 'feedback.section.errorEventGone';
    case 0:
      return 'feedback.section.errorOffline';
    default:
      return 'feedback.section.errorGeneric';
  }
}
