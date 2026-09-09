import { HttpErrorResponse } from '@angular/common/http';
import { ChangeDetectionStrategy, Component, computed, inject, input, output, signal } from '@angular/core';
import { FormBuilder, ReactiveFormsModule, Validators } from '@angular/forms';
import { Router } from '@angular/router';
import { AuthService } from '../../../core/auth/auth.service';
import { CurrentUserProfile } from '../../../core/auth/auth.models';
import { TranslationService } from '../../../core/i18n/translation.service';
import { ALWAYS_COLLECTED_ATTENDEE_FIELDS, AttendeeField } from '../../events/events.models';
import { GENDER_VALUES, NATIONALITY_VALUES } from '../attendee-value-labels';
import { Gender, Nationality } from '../ticket.models';
import { TicketApiService } from '../ticket-api.service';
import { WaitlistApiService } from '../waitlist-api.service';
import { WaitlistEntry } from '../waitlist.models';

// Written by the backend to already be shown to a participant as-is (docs/API_CONTRACTS.md) -
// never translated here, and kept byte-identical to what the API actually sends so the string
// match in `isFullyBooked` below keeps working.
const FULLY_BOOKED_DETAIL = 'This event is fully booked.';
const MAX_ATTENDEES_PER_REQUEST = 10; // ADR-0306's cap - the server is the last word, this is only to stop an obviously doomed request.

type SelectField = 'gender' | 'nationality';

/**
 * Drop this into the event details page (Intern 2) wherever a participant should be able to
 * register. It needs the event id and the attendee fields it collects (`EventDetail.
 * requiredAttendeeFields`); on success it sends the participant to their new ticket, or to
 * My tickets when the party was more than one person - see `submit()`.
 *
 * Registering opens a form for one attendee per seat wanted - yourself and, optionally, friends
 * - rather than posting immediately. Every attendee gets their own ticket, issued all or none
 * in one request (ADR-0306): the party either all get seats or nobody does, never some of them.
 *
 * On a "fully booked" refusal it offers a waitlist instead - see docs/DECISIONS.md ADR-0302.
 * The promoted ticket shows up on its own next time the participant opens My Tickets; this
 * component does not poll for it.
 */
@Component({
  selector: 'app-register-button',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [ReactiveFormsModule],
  templateUrl: './register-button.html',
  styleUrl: './register-button.scss',
  host: {
    '(document:click)': 'closeSelect()',
    '(document:keydown.escape)': 'closeSelect()',
  },
})
export class RegisterButton {
  readonly eventId = input.required<string>();

  /** Which attendee fields this event collects - FirstName and Surname are always in it. */
  readonly requiredAttendeeFields = input<readonly AttendeeField[]>(ALWAYS_COLLECTED_ATTENDEE_FIELDS);

  /** Emits the newly issued ticket ids once registration succeeds. */
  readonly registered = output<string[]>();

  private readonly fb = inject(FormBuilder);
  private readonly ticketApi = inject(TicketApiService);
  private readonly waitlistApi = inject(WaitlistApiService);
  private readonly auth = inject(AuthService);
  private readonly router = inject(Router);
  protected readonly i18n = inject(TranslationService);

  protected readonly genderValues = GENDER_VALUES;
  protected readonly nationalityValues = NATIONALITY_VALUES;
  protected readonly maxAttendees = MAX_ATTENDEES_PER_REQUEST;

  protected readonly formOpen = signal(false);
  protected readonly registering = signal(false);
  protected readonly errorMessage = signal<string | null>(null);
  protected readonly wasFullyBooked = signal(false);

  protected readonly joiningWaitlist = signal(false);
  protected readonly leavingWaitlist = signal(false);
  protected readonly waitlistEntry = signal<WaitlistEntry | null>(null);

  protected readonly waitlistError = signal<string | null>(null);

  /**
   * First card only. Checked fills that attendee from GET /api/auth/me; unchecked leaves the
   * fields empty so they can be typed for yourself or a friend. The national ID is never
   * copied - the profile only returns a mask (ADR-0104).
   */
  protected readonly registeringForMyself = signal(false);
  protected readonly profileLoading = signal(false);

  /** Which custom listbox is open, if any - native <select> menus cannot match the inputs. */
  protected readonly openSelect = signal<{ index: number; field: SelectField } | null>(null);

  protected readonly canOfferWaitlist = computed(
    () => this.wasFullyBooked() && this.waitlistEntry() === null,
  );

  /**
   * The array here is a placeholder that fixes the form's *type* and is never shown.
   *
   * A field initialiser runs during construction, and signal inputs are not bound until
   * after that - so `newAttendeeGroup()` called from here reads `requiredAttendeeFields()`
   * while it still holds its default, and builds a group validating only the two names
   * whatever this event actually collects. The template reads the same signal at render
   * time, after binding, so the extra fields would be *drawn* with no `required` on them.
   *
   * `openForm()` replaces this with a group built after binding, which is the one the
   * participant ever fills in. Do not move that back up here.
   */
  protected readonly form = this.fb.nonNullable.group({
    attendees: this.fb.array([this.newAttendeeGroup()]),
  });

  protected get attendeesArray() {
    return this.form.controls.attendees;
  }

  private newAttendeeGroup() {
    const collected = this.requiredAttendeeFields();

    return this.fb.nonNullable.group({
      firstName: ['', [Validators.required]],
      surname: ['', [Validators.required]],
      dateOfBirth: ['', collected.includes('DateOfBirth') ? [Validators.required] : []],
      gender: ['' as Gender | '', collected.includes('Gender') ? [Validators.required] : []],
      nationality: ['' as Nationality | '', collected.includes('Nationality') ? [Validators.required] : []],
      idNumber: ['', collected.includes('IdNumber') ? [Validators.required] : []],
    });
  }

  protected openForm(): void {
    // Built here rather than in the field initialiser, so the validators come from this
    // event's own requiredAttendeeFields rather than from the input's default - see the
    // comment on `form`. Same rebuild `cancelForm()` already does.
    this.form.setControl('attendees', this.fb.array([this.newAttendeeGroup()]));
    this.registeringForMyself.set(false);
    this.profileLoading.set(false);
    this.closeSelect();
    this.formOpen.set(true);
  }

  protected cancelForm(): void {
    this.formOpen.set(false);
    this.errorMessage.set(null);
    this.registeringForMyself.set(false);
    this.profileLoading.set(false);
    this.closeSelect();
    this.form.setControl('attendees', this.fb.array([this.newAttendeeGroup()]));
  }

  protected addAttendee(): void {
    if (this.attendeesArray.length >= MAX_ATTENDEES_PER_REQUEST) {
      return;
    }

    this.closeSelect();
    this.attendeesArray.push(this.newAttendeeGroup());
  }

  protected removeAttendee(index: number): void {
    this.closeSelect();
    this.attendeesArray.removeAt(index);
    if (index === 0) {
      this.registeringForMyself.set(false);
    }
  }

  protected toggleRegisteringForMyself(checked: boolean): void {
    this.registeringForMyself.set(checked);
    this.errorMessage.set(null);

    if (!checked) {
      this.profileLoading.set(false);
      this.clearFirstAttendee();
      return;
    }

    this.profileLoading.set(true);
    this.auth.getCurrentUser().subscribe({
      next: (profile) => {
        this.profileLoading.set(false);
        if (!this.formOpen() || !this.registeringForMyself()) {
          return;
        }

        this.applyProfileToFirstAttendee(profile);
      },
      error: () => {
        this.profileLoading.set(false);
        this.registeringForMyself.set(false);
        this.errorMessage.set(this.i18n.t('registerButton.profileLoadFailed'));
      },
    });
  }

  protected isSelectOpen(index: number, field: SelectField): boolean {
    const open = this.openSelect();
    return open !== null && open.index === index && open.field === field;
  }

  protected toggleSelect(event: Event, index: number, field: SelectField): void {
    event.stopPropagation();
    this.openSelect.set(this.isSelectOpen(index, field) ? null : { index, field });
  }

  protected closeSelect(): void {
    this.openSelect.set(null);
  }

  protected chooseSelect(index: number, field: SelectField, value: Gender | Nationality): void {
    const group = this.attendeesArray.at(index);
    if (field === 'gender') {
      group.controls.gender.setValue(value as Gender);
      group.controls.gender.markAsTouched();
    } else {
      group.controls.nationality.setValue(value as Nationality);
      group.controls.nationality.markAsTouched();
    }

    this.closeSelect();
  }

  protected selectLabel(field: SelectField, value: string): string {
    if (!value) {
      return this.i18n.t('registerButton.selectPlaceholder');
    }

    return field === 'gender'
      ? this.i18n.t('profile.gender.' + value)
      : this.i18n.t('profile.nationality.' + value);
  }

  protected submit(): void {
    if (this.form.invalid) {
      this.form.markAllAsTouched();
      return;
    }

    this.registering.set(true);
    this.errorMessage.set(null);
    this.wasFullyBooked.set(false);

    const attendees = this.attendeesArray.controls.map((group) => {
      const raw = group.getRawValue() as {
        firstName: string;
        surname: string;
        dateOfBirth: string;
        gender: Gender | '';
        nationality: Nationality | '';
        idNumber: string;
      };

      return {
        firstName: raw.firstName,
        surname: raw.surname,
        dateOfBirth: raw.dateOfBirth || null,
        gender: raw.gender || null,
        nationality: raw.nationality || null,
        idNumber: raw.idNumber || null,
      };
    });

    this.ticketApi.register(this.eventId(), attendees).subscribe({
      next: (tickets) => {
        this.registering.set(false);
        const ticketIds = tickets.map((ticket) => ticket.id);
        this.registered.emit(ticketIds);

        // One attendee lands straight on their own ticket, exactly as a single registration
        // always has. A party of several has no one ticket to prefer over the others, so it
        // goes to My tickets instead, where they are grouped by event (#78).
        if (ticketIds.length === 1) {
          this.router.navigate(['/tickets', ticketIds[0]]);
        } else {
          this.router.navigate(['/tickets/mine']);
        }
      },
      error: (error: unknown) => {
        this.registering.set(false);
        this.errorMessage.set(describeRegistrationError(error, this.i18n));
        this.wasFullyBooked.set(isFullyBooked(error));
        // Back to the compact view - the form's job was collecting the party, and a refusal
        // (fully booked, personal cap, closed registration...) is answered there, the same
        // place a plain "Register" click always showed its errors and its waitlist offer.
        this.formOpen.set(false);
        this.registeringForMyself.set(false);
        this.closeSelect();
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
        this.waitlistError.set(this.i18n.t('registerButton.waitlistJoinFailed'));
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
        this.waitlistError.set(this.i18n.t('registerButton.waitlistLeaveFailed'));
      },
    });
  }

  private clearFirstAttendee(): void {
    this.attendeesArray.at(0).reset({
      firstName: '',
      surname: '',
      dateOfBirth: '',
      gender: '',
      nationality: '',
      idNumber: '',
    });
  }

  private applyProfileToFirstAttendee(profile: CurrentUserProfile): void {
    const collected = this.requiredAttendeeFields();
    const { firstName, surname } = splitProfileName(profile.name);
    const first = this.attendeesArray.at(0);

    first.patchValue({
      firstName,
      surname,
      dateOfBirth: collected.includes('DateOfBirth') ? profileDateInputValue(profile.dateOfBirth) : '',
      gender: collected.includes('Gender') ? (profile.gender ?? '') : '',
      nationality: collected.includes('Nationality') ? (profile.nationality ?? '') : '',
      // Never the mask, and never a guessed number - ADR-0104 only returns last four digits.
      idNumber: '',
    });
  }
}

/**
 * The 409 reasons ("fully booked", "already registered", "registration is not open", the
 * personal cap) are written by the backend to already be shown to a participant as-is - see
 * docs/API_CONTRACTS.md - and are passed through untranslated for the same reason
 * `FULLY_BOOKED_DETAIL` above is: the frontend has no way to translate text it did not write.
 * Everything else gets a translated, generic message instead of a raw HTTP error.
 */
function describeRegistrationError(error: unknown, i18n: TranslationService): string {
  if (error instanceof HttpErrorResponse) {
    if (error.status === 409) {
      const detail = (error.error as { detail?: string } | null)?.detail;
      if (detail) {
        return detail;
      }
    }

    if (error.status === 401) {
      return i18n.t('registerButton.errorSignIn');
    }
  }

  return i18n.t('registerButton.errorGeneric');
}

function isFullyBooked(error: unknown): boolean {
  if (error instanceof HttpErrorResponse && error.status === 409) {
    const detail = (error.error as { detail?: string } | null)?.detail;
    return detail === FULLY_BOOKED_DETAIL;
  }

  return false;
}

/**
 * Profile stores one `name`; registration wants first name and surname. The first space
 * splits them. A single token becomes the first name and leaves surname empty, so the
 * required field still asks for the rest rather than inventing a family name.
 */
export function splitProfileName(name: string): { firstName: string; surname: string } {
  const trimmed = name.trim();
  const space = trimmed.indexOf(' ');
  if (space === -1) {
    return { firstName: trimmed, surname: '' };
  }

  return {
    firstName: trimmed.slice(0, space),
    surname: trimmed.slice(space + 1).trim(),
  };
}

/** `input type="date"` wants `yyyy-mm-dd`; the profile may send a longer ISO string. */
export function profileDateInputValue(value: string | null): string {
  return value ? value.slice(0, 10) : '';
}

export { MAX_ATTENDEES_PER_REQUEST };
