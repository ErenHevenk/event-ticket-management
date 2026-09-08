import { Component, computed, inject, signal } from '@angular/core';
import { RouterLink } from '@angular/router';
import { TranslationService } from '../../../core/i18n/translation.service';
import { TicketApiService } from '../ticket-api.service';
import { TicketListItem } from '../ticket.models';
import { WaitlistApiService } from '../waitlist-api.service';
import { WaitlistEntry } from '../waitlist.models';
import { LocalisedDatePipe } from '../../../core/i18n/localised-date.pipe';

/** One event, with every ticket the participant holds for it. */
export interface EventTicketGroup {
  eventId: string;
  eventTitle: string;
  eventStartDate: string;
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
      tickets: [ticket],
    });
  }

  return [...groups.values()];
}

/**
 * The participant's own tickets, grouped by event - several tickets to the same event (a
 * friend registration, or several separate ones) collapse into one row that opens to show
 * each ticket, its own status and its own QR link, rather than a flat list repeating the
 * event title once per ticket (#78).
 */
@Component({
  selector: 'app-my-tickets-page',
  imports: [LocalisedDatePipe, RouterLink],
  templateUrl: './my-tickets-page.html',
  styleUrl: './my-tickets-page.scss',
})
export class MyTicketsPage {
  private readonly ticketApi = inject(TicketApiService);
  private readonly waitlistApi = inject(WaitlistApiService);
  protected readonly i18n = inject(TranslationService);

  protected readonly tickets = signal<TicketListItem[] | null>(null);
  protected readonly loadError = signal(false);

  protected readonly eventGroups = computed(() => {
    const tickets = this.tickets();
    return tickets === null ? null : groupByEvent(tickets);
  });

  /** Which event rows are open. A single event's tickets are worth opening by default. */
  protected readonly openEventIds = signal<ReadonlySet<string>>(new Set());

  protected readonly waitlistEntries = signal<WaitlistEntry[] | null>(null);
  protected readonly waitlistLoadError = signal(false);
  protected readonly leavingEventId = signal<string | null>(null);

  constructor() {
    this.ticketApi.mine().subscribe({
      next: (tickets) => {
        this.tickets.set(tickets);
        if (groupByEvent(tickets).length === 1) {
          this.openEventIds.set(new Set([tickets[0].eventId]));
        }
      },
      error: () => this.loadError.set(true),
    });

    this.loadWaitlist();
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

  protected leaveWaitlist(eventId: string): void {
    this.leavingEventId.set(eventId);

    this.waitlistApi.leave(eventId).subscribe({
      next: () => {
        this.leavingEventId.set(null);
        this.loadWaitlist();
      },
      error: () => {
        this.leavingEventId.set(null);
      },
    });
  }

  private loadWaitlist(): void {
    this.waitlistApi.mine().subscribe({
      next: (entries) => this.waitlistEntries.set(entries),
      error: () => this.waitlistLoadError.set(true),
    });
  }
}
