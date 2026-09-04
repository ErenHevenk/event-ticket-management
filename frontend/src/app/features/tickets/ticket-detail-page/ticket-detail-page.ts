import { DatePipe } from '@angular/common';
import { Component, computed, effect, inject, input, signal } from '@angular/core';
import { RouterLink } from '@angular/router';
import { TicketApiService } from '../ticket-api.service';
import { TicketDetails } from '../ticket.models';

/**
 * One ticket with its QR code and, while it is still Active, the cancel flow.
 *
 * The QR image is only ever shown for an Active ticket - a cancelled or already checked-in
 * one has nothing left worth scanning, and hiding it says so without a separate message.
 */
@Component({
  selector: 'app-ticket-detail-page',
  imports: [DatePipe, RouterLink],
  templateUrl: './ticket-detail-page.html',
  styleUrl: './ticket-detail-page.scss',
})
export class TicketDetailPage {
  readonly id = input.required<string>();

  private readonly ticketApi = inject(TicketApiService);

  protected readonly ticket = signal<TicketDetails | null>(null);
  protected readonly loadError = signal(false);
  protected readonly confirmingCancel = signal(false);
  protected readonly cancelling = signal(false);
  protected readonly cancelError = signal<string | null>(null);

  /**
   * Whether the ticket's event finishes on a different day from the one it starts on.
   *
   * The end date is printed with its day only when it differs, so a two-hour talk does not
   * repeat the date twice and a festival that runs past midnight is not silently shown as
   * ending before it began.
   */
  protected readonly endsOnAnotherDay = computed(() => {
    const current = this.ticket();

    if (current === null) {
      return false;
    }

    const start = new Date(current.eventStartDate);
    const end = new Date(current.eventEndDate);

    return start.toDateString() !== end.toDateString();
  });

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
        this.cancelError.set(
          'This ticket could not be cancelled. It may already have been used or given back.',
        );
      },
    });
  }
}
