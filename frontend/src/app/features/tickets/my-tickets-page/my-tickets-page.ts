
import { Component, inject, signal } from '@angular/core';
import { RouterLink } from '@angular/router';
import { TranslationService } from '../../../core/i18n/translation.service';
import { TicketApiService } from '../ticket-api.service';
import { TicketListItem } from '../ticket.models';
import { WaitlistApiService } from '../waitlist-api.service';
import { WaitlistEntry } from '../waitlist.models';
import { LocalisedDatePipe } from '../../../core/i18n/localised-date.pipe';

/** The participant's own tickets, newest first. Each row links to the QR detail page. */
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

  protected readonly waitlistEntries = signal<WaitlistEntry[] | null>(null);
  protected readonly waitlistLoadError = signal(false);
  protected readonly leavingEventId = signal<string | null>(null);

  constructor() {
    this.ticketApi.mine().subscribe({
      next: (tickets) => this.tickets.set(tickets),
      error: () => this.loadError.set(true),
    });

    this.loadWaitlist();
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
