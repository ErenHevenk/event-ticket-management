import { Component, computed, inject, signal } from '@angular/core';
import { NgTemplateOutlet } from '@angular/common';
import { RouterLink } from '@angular/router';
import { TranslationService } from '../../../core/i18n/translation.service';
import { isOnTheBoard } from '../../events/events.models';
import { TicketApiService } from '../ticket-api.service';
import { TicketListItem } from '../ticket.models';
import { LocalisedDatePipe } from '../../../core/i18n/localised-date.pipe';

/** One event, with every ticket the participant holds for it. */
export interface EventTicketGroup {
  eventId: string;
  eventTitle: string;
  eventStartDate: string;
  eventCoverImageUrl: string;
  eventStatus: TicketListItem['eventStatus'];
  tickets: TicketListItem[];
}

/**
 * Groups a newest-first ticket list by event, keeping each group at the position of the
 * newest ticket in it - a `Map` preserves insertion order, so the first ticket seen for an
 * event is what places that event's row, exactly matching where it would have sorted on its
 * own.
 */
function groupByEvent(tickets: readonly TicketListItem[]): EventTicketGroup[] {
  const groups = new Map<string, EventTicketGroup>();

  for (const ticket of tickets) {
    const existing = groups.get(ticket.eventId);
    if (existing) {
      existing.tickets.push(ticket);
      continue;
    }

    groups.set(ticket.eventId, {
      eventId: ticket.eventId,
      eventTitle: ticket.eventTitle,
      eventStartDate: ticket.eventStartDate,
      eventCoverImageUrl: ticket.eventCoverImageUrl,
      eventStatus: ticket.eventStatus,
      tickets: [ticket],
    });
  }

  return [...groups.values()];
}

/**
 * The participant's own tickets, grouped by event - several tickets to the same event (a
 * friend registration, or several separate ones) collapse into one row that opens to show
 * each ticket, its own status and its own QR link, rather than a flat list repeating the
 * event title once per ticket (#78). A group holding exactly one ticket skips that expand
 * step entirely: the card is a direct link to the ticket itself, since there is nothing to
 * choose between and opening it would only ever reveal the one row to click again.
 */
@Component({
  selector: 'app-my-tickets-page',
  imports: [LocalisedDatePipe, NgTemplateOutlet, RouterLink],
  templateUrl: './my-tickets-page.html',
  styleUrl: './my-tickets-page.scss',
})
export class MyTicketsPage {
  private readonly ticketApi = inject(TicketApiService);
  protected readonly i18n = inject(TranslationService);

  protected readonly tickets = signal<TicketListItem[] | null>(null);
  protected readonly loadError = signal(false);

  protected readonly eventGroups = computed(() => {
    const tickets = this.tickets();
    return tickets === null ? null : groupByEvent(tickets);
  });

  /** Which event rows are open. A single event's tickets are worth opening by default. */
  protected readonly openEventIds = signal<ReadonlySet<string>>(new Set());

  /** Dead cover URLs seen this visit, the same drop-rather-than-placeholder handling event-list uses. */
  private readonly failedCoverUrls = signal<ReadonlySet<string>>(new Set());

  protected readonly coverFailed = (group: EventTicketGroup) =>
    this.failedCoverUrls().has(group.eventCoverImageUrl);

  protected onCoverError(group: EventTicketGroup): void {
    this.failedCoverUrls.update((failed) => new Set([...failed, group.eventCoverImageUrl]));
  }

  /**
   * Whether this card offers a "leave a review" link. The route this points to (already
   * used from the event page - see event-feedback-section.ts) re-checks the ticket itself and
   * whether the caller has already reviewed; this is just enough to decide whether the
   * invitation belongs on the card at all - Completed is the only status
   * FeedbackRules.IsEventReviewable ever allows. The page is Participant-only already, so
   * there is no role to re-check here the way the event page's own version does.
   */
  protected readonly canReview = (group: EventTicketGroup) => group.eventStatus === 'Completed';

  constructor() {
    this.ticketApi.mine().subscribe({
      next: (tickets) => {
        const visible = tickets.filter((ticket) => isOnTheBoard(ticket.eventStatus));
        this.tickets.set(visible);
        if (groupByEvent(visible).length === 1) {
          this.openEventIds.set(new Set([visible[0].eventId]));
        }
      },
      error: () => this.loadError.set(true),
    });
  }

  protected isOpen(eventId: string): boolean {
    return this.openEventIds().has(eventId);
  }

  protected toggleEvent(eventId: string): void {
    const next = new Set(this.openEventIds());
    if (next.has(eventId)) {
      next.delete(eventId);
    } else {
      next.add(eventId);
    }
    this.openEventIds.set(next);
  }
}
