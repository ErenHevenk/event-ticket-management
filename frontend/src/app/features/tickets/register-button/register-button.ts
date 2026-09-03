import { HttpErrorResponse } from '@angular/common/http';
import { Component, computed, inject, input, output, signal } from '@angular/core';
import { Router } from '@angular/router';
import { TicketApiService } from '../ticket-api.service';
import { WaitlistApiService } from '../waitlist-api.service';
import { WaitlistEntry } from '../waitlist.models';

const FULLY_BOOKED_DETAIL = 'This event is fully booked.';

/**
 * Drop this into the event details page (Intern 2) wherever a participant should be able to
 * register. It only needs the event id; on success it sends the participant straight to their
 * new ticket's QR code.
 *
 * On a "fully booked" refusal it offers a waitlist instead - see docs/DECISIONS.md ADR-0302.
 * The promoted ticket shows up on its own next time the participant opens My Tickets; this
 * component does not poll for it.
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
  private readonly waitlistApi = inject(WaitlistApiService);
  private readonly router = inject(Router);

  protected readonly registering = signal(false);
  protected readonly errorMessage = signal<string | null>(null);
  protected readonly wasFullyBooked = signal(false);

  protected readonly joiningWaitlist = signal(false);
  protected readonly leavingWaitlist = signal(false);
  protected readonly waitlistEntry = signal<WaitlistEntry | null>(null);

  protected readonly waitlistError = signal<string | null>(null);

  protected readonly canOfferWaitlist = computed(
    () => this.wasFullyBooked() && this.waitlistEntry() === null,
  );

  protected register(): void {
    this.registering.set(true);
    this.errorMessage.set(null);
    this.wasFullyBooked.set(false);

    this.ticketApi.register(this.eventId()).subscribe({
      next: (ticket) => {
        this.registering.set(false);
        this.registered.emit(ticket.id);
        this.router.navigate(['/tickets', ticket.id]);
      },
      error: (error: unknown) => {
        this.registering.set(false);
        this.errorMessage.set(describeRegistrationError(error));
        this.wasFullyBooked.set(isFullyBooked(error));
      },
    });
  }

  protected joinWaitlist(): void {
    this.joiningWaitlist.set(true);
    this.waitlistError.set(null);

    this.waitlistApi.join(this.eventId()).subscribe({
      next: (entry) => {
        this.joiningWaitlist.set(false);
        this.waitlistEntry.set(entry);
      },
      error: () => {
        this.joiningWaitlist.set(false);
        this.waitlistError.set('Could not join the waitlist. Please try again.');
      },
    });
  }

  protected leaveWaitlist(): void {
    this.leavingWaitlist.set(true);

    this.waitlistApi.leave(this.eventId()).subscribe({
      next: () => {
        this.leavingWaitlist.set(false);
        this.waitlistEntry.set(null);
        this.wasFullyBooked.set(false);
      },
      error: () => {
        this.leavingWaitlist.set(false);
        this.waitlistError.set('Could not leave the waitlist. Please try again.');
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

function isFullyBooked(error: unknown): boolean {
  if (error instanceof HttpErrorResponse && error.status === 409) {
    const detail = (error.error as { detail?: string } | null)?.detail;
    return detail === FULLY_BOOKED_DETAIL;
  }

  return false;
}
