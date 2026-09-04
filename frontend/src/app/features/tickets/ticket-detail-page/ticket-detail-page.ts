import { DatePipe } from '@angular/common';
import { Component, DestroyRef, effect, inject, input, signal } from '@angular/core';
import { RouterLink } from '@angular/router';
import { TicketApiService } from '../ticket-api.service';
import { TicketDetails } from '../ticket.models';
import { TicketIntro } from './ticket-intro/ticket-intro';

/** How long the category scene plays before the ticket underneath it reveals on its own. */
const INTRO_DURATION_MS = 5000;

/**
 * One ticket with its QR code and, while it is still Active, the cancel flow.
 *
 * The QR image is only ever shown for an Active ticket - a cancelled or already checked-in
 * one has nothing left worth scanning, and hiding it says so without a separate message.
 *
 * The ticket itself sits behind a five-second category scene (`TicketIntro`) before it
 * reveals - see ADR-0305 for why, and why it can be skipped.
 */
@Component({
  selector: 'app-ticket-detail-page',
  imports: [DatePipe, RouterLink, TicketIntro],
  templateUrl: './ticket-detail-page.html',
  styleUrl: './ticket-detail-page.scss',
})
export class TicketDetailPage {
  readonly id = input.required<string>();

  private readonly ticketApi = inject(TicketApiService);
  private readonly destroyRef = inject(DestroyRef);

  protected readonly ticket = signal<TicketDetails | null>(null);
  protected readonly loadError = signal(false);
  protected readonly confirmingCancel = signal(false);
  protected readonly cancelling = signal(false);
  protected readonly cancelError = signal<string | null>(null);
  protected readonly showIntro = signal(true);

  private introTimeoutId: ReturnType<typeof setTimeout> | undefined;

  constructor() {
    // Reacts to the route param changing (e.g. one ticket link to another) without a stale
    // response from the previous id landing after the new one has already resolved.
    effect(() => {
      const requestedId = this.id();

      this.ticket.set(null);
      this.loadError.set(false);
      this.confirmingCancel.set(false);
      this.cancelError.set(null);
      this.showIntro.set(true);
      clearTimeout(this.introTimeoutId);

      this.ticketApi.byId(requestedId).subscribe({
        next: (ticket) => {
          if (this.id() === requestedId) {
            this.ticket.set(ticket);
            this.introTimeoutId = setTimeout(() => this.showIntro.set(false), INTRO_DURATION_MS);
          }
        },
        error: () => {
          if (this.id() === requestedId) {
            this.loadError.set(true);
          }
        },
      });
    });

    this.destroyRef.onDestroy(() => clearTimeout(this.introTimeoutId));
  }

  protected skipIntro(): void {
    clearTimeout(this.introTimeoutId);
    this.showIntro.set(false);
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
