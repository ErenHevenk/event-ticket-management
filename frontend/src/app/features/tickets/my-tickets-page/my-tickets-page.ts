import { DatePipe } from '@angular/common';
import { Component, inject, signal } from '@angular/core';
import { RouterLink } from '@angular/router';
import { TicketApiService } from '../ticket-api.service';
import { TicketListItem } from '../ticket.models';

/** The participant's own tickets, newest first. Each row links to the QR detail page. */
@Component({
  selector: 'app-my-tickets-page',
  imports: [DatePipe, RouterLink],
  templateUrl: './my-tickets-page.html',
  styleUrl: './my-tickets-page.scss',
})
export class MyTicketsPage {
  private readonly ticketApi = inject(TicketApiService);

  protected readonly tickets = signal<TicketListItem[] | null>(null);
  protected readonly loadError = signal(false);

  constructor() {
    this.ticketApi.mine().subscribe({
      next: (tickets) => this.tickets.set(tickets),
      error: () => this.loadError.set(true),
    });
  }
}
