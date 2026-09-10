
import { Component, effect, inject, input, signal } from '@angular/core';
import { RouterLink } from '@angular/router';
import { formatTry } from '../../../core/i18n/format-try';
import { TranslationService } from '../../../core/i18n/translation.service';
import { TicketApiService } from '../ticket-api.service';
import { TicketDetails } from '../ticket.models';
import { TicketIntro } from './ticket-intro/ticket-intro';
import { LocalisedDatePipe } from '../../../core/i18n/localised-date.pipe';

/**
 * One ticket with its QR code and, while it is still Active, the cancel flow.
 *
 * The QR image is only ever shown for an Active ticket - a cancelled or already checked-in
 * one has nothing left worth scanning, and hiding it says so without a separate message.
 *
 * The ticket is never hidden behind anything - `TicketIntro` plays a one-off, category-themed
 * burst over it the moment it appears and then gets out of the way. See ADR-0305 for why it
 * is not a curtain in front of the ticket the way an earlier version of this was.
 */
@Component({
  selector: 'app-ticket-detail-page',
  imports: [LocalisedDatePipe, RouterLink, TicketIntro],
  templateUrl: './ticket-detail-page.html',
  styleUrl: './ticket-detail-page.scss',
})
export class TicketDetailPage {
  readonly id = input.required<string>();

  private readonly ticketApi = inject(TicketApiService);
  protected readonly i18n = inject(TranslationService);

  protected readonly ticket = signal<TicketDetails | null>(null);
  protected readonly loadError = signal(false);
  protected readonly confirmingCancel = signal(false);
  protected readonly cancelling = signal(false);
  protected readonly cancelError = signal<string | null>(null);

  constructor() {
    // Reacts to the route param changing (e.g. one ticket link to another) without a stale
    // response from the previous id landing after the new one has already resolved.
    effect(() => {
      const requestedId = this.id();

      this.ticket.set(null);
      this.loadError.set(false);
      this.confirmingCancel.set(false);
      this.cancelError.set(null);

      this.ticketApi.byId(requestedId).subscribe({
        next: (ticket) => {
          if (this.id() === requestedId) {
            this.ticket.set(ticket);
          }
        },
        error: () => {
          if (this.id() === requestedId) {
            this.loadError.set(true);
          }
        },
      });
    });
  }

  /**
   * The seeded venues' own `address` already ends in the city ("Teknopark Istanbul, Pendik,
   * Istanbul"), so appending `city` unconditionally reads "Istanbul, Istanbul" - found by
   * looking at a real ticket, not the fixture data the tests use, which doesn't have the
   * overlap. An address an organizer types in later may not repeat the city at all, so this
   * only appends it when it is not already there rather than dropping it unconditionally.
   */
  protected venueLocation(ticket: TicketDetails): string {
    const address = ticket.venueAddress.trim();
    const city = ticket.venueCity.trim();

    return address.toLowerCase().endsWith(city.toLowerCase()) ? address : `${address}, ${city}`;
  }

  protected money(amount: number): string {
    return formatTry(amount, this.i18n.language());
  }

  /**
   * The event's own cover photo - this is what makes one ticket look like Athena's concert and
   * another like a different show entirely, rather than every event in a category sharing one
   * generic picture. Named `coverImage`, not `poster`: an event now carries two photographs
   * (#198, ADR-0212), and this panel wants the wide one - a fixed wide/short rectangle built to
   * be recognised at a glance (ADR-0309), which the poster's portrait artwork would only crop
   * into a thin sliver of.
   *
   * No fallback to a category still any more (`ticket-detail-page.poster.ts`, since removed):
   * both of an event's photographs are required now, so `eventCoverImageUrl` is never null and
   * that branch could never run.
   */
  protected coverImage(ticket: TicketDetails): string {
    return ticket.eventCoverImageUrl;
  }

  protected requestCancel(): void {
    this.confirmingCancel.set(true);
  }

  protected abortCancel(): void {
    this.confirmingCancel.set(false);
  }

  protected confirmCancel(): void {
    const ticket = this.ticket();
    if (!ticket) {
      return;
    }

    this.cancelling.set(true);
    this.cancelError.set(null);

    this.ticketApi.cancel(ticket.id).subscribe({
      next: () => {
        this.cancelling.set(false);
        this.confirmingCancel.set(false);
        this.ticket.set({ ...ticket, status: 'Cancelled' });
      },
      error: () => {
        this.cancelling.set(false);
        this.cancelError.set(this.i18n.t('ticketDetail.cancelFailed'));
      },
    });
  }
}
