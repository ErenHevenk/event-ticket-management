import { HttpErrorResponse } from '@angular/common/http';
import { Component, inject, input, output, signal } from '@angular/core';
import { Router } from '@angular/router';
import { TicketApiService } from '../ticket-api.service';

/**
 * Drop this into the event details page (Intern 2) wherever a participant should be able to
 * register. It only needs the event id; on success it sends the participant straight to their
 * new ticket's QR code.
 */
@Component({
  selector: 'app-register-button',
  templateUrl: './register-button.html',
  styleUrl: './register-button.scss',
})
export class RegisterButton {
  readonly eventId = input.required<string>();

  /** Emits the new ticket's id once registration succeeds, in case the host page wants it too. */
  readonly registered = output<string>();

  private readonly ticketApi = inject(TicketApiService);
  private readonly router = inject(Router);

  protected readonly registering = signal(false);
  protected readonly errorMessage = signal<string | null>(null);

  protected register(): void {
    this.registering.set(true);
    this.errorMessage.set(null);

    this.ticketApi.register(this.eventId()).subscribe({
      next: (ticket) => {
        this.registering.set(false);
        this.registered.emit(ticket.id);
        this.router.navigate(['/tickets', ticket.id]);
      },
      error: (error: unknown) => {
        this.registering.set(false);
        this.errorMessage.set(describeRegistrationError(error));
      },
    });
  }
}

/**
 * The 409 reasons ("fully booked", "already registered", "registration is not open") are
 * written by the backend to already be shown to a participant as-is - see
 * docs/API_CONTRACTS.md. Everything else gets a generic message instead of a raw HTTP error.
 */
function describeRegistrationError(error: unknown): string {
  if (error instanceof HttpErrorResponse) {
    if (error.status === 409) {
      const detail = (error.error as { detail?: string } | null)?.detail;
      if (detail) {
        return detail;
      }
    }

    if (error.status === 401) {
      return 'Sign in to register for this event.';
    }
  }

  return 'Registration failed. Please try again.';
}
