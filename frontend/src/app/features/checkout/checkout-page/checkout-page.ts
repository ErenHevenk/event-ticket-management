import { HttpErrorResponse } from '@angular/common/http';
import { DatePipe } from '@angular/common';
import { Component, DestroyRef, computed, inject, signal } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { FormArray, FormBuilder, FormControl, FormGroup, ReactiveFormsModule, Validators } from '@angular/forms';
import { Subscription, merge } from 'rxjs';
import { RouterLink } from '@angular/router';
import { AuthService } from '../../../core/auth/auth.service';
import { CurrentUserProfile } from '../../../core/auth/auth.models';
import { formatTry } from '../../../core/i18n/format-try';
import { TranslationService } from '../../../core/i18n/translation.service';
import { eventCategoryLabel } from '../../categories/categories.models';
import { CartApiService } from '../../cart/cart-api.service';
import { Cart, CartLine, MAX_QUANTITY_PER_LINE } from '../../cart/cart.models';
import { AttendeeField } from '../../events/events.models';
import { GENDER_VALUES, NATIONALITY_VALUES } from '../../tickets/attendee-value-labels';
import { AttendeeInput, Gender, Nationality, TicketDetails } from '../../tickets/ticket.models';
import { WaitlistApiService } from '../../tickets/waitlist-api.service';
import { CheckoutApiService } from '../checkout-api.service';
import { CheckoutLineRequest } from '../checkout.models';
import { PaymentCardForm, PaymentResult } from '../payment/payment-card-form';

/**
 * `TicketErrorCodes.FullyBooked` on the backend - the refusal that decides whether a waitlist
 * is worth offering.
 *
 * A stable identifier rather than the sentence itself (#186, #188). This used to string-match
 * "This event is fully booked." byte for byte, which meant rewording that message on the
 * server would have silently stopped the offer appearing - and #188 removed the comment on
 * `TicketRegistrar` warning about exactly that, on the correct grounds that the register
 * button no longer depended on it. This screen did, until now.
 */
const FULLY_BOOKED_CODE = 'FULLY_BOOKED';

/** Where the participant is. There is no route per step: see ADR-0508 on why. */
export type CheckoutStep = 'details' | 'payment' | 'done';

type AttendeeGroup = FormGroup<{
  firstName: FormControl<string>;
  surname: FormControl<string>;
  dateOfBirth: FormControl<string>;
  gender: FormControl<Gender | ''>;
  nationality: FormControl<Nationality | ''>;
  idNumber: FormControl<string>;

  /** Set by "use my details" and nothing else - see fillFromProfile. Never drawn as a field. */
  forSelf: FormControl<boolean>;
}>;

type LineGroup = FormGroup<{
  eventId: FormControl<string>;
  attendees: FormArray<AttendeeGroup>;
}>;

/**
 * One line as this screen holds it: the cart row it was drawn from, and the form the
 * participant is filling in for it. Paired so the template never has to look one up from the
 * other, and so the on-screen order is this array's rather than the cart's - see `sync()`.
 */
interface CheckoutLine {
  readonly cart: CartLine;
  readonly group: LineGroup;
}

/**
 * Why an order was refused, in the shape the screen has to answer it in.
 *
 * `line` is the only kind that names an event, and it is the one the whole failure design
 * exists for: a cart line holds no seat (ADR-0020 §4), so any line can be refused between
 * adding it and paying for it, and "something went wrong" over five lines is useless.
 *
 * `unconfirmed` is deliberately not a `line` with a vaguer message. A request that never came
 * back may still have issued the tickets, so it is the one failure where retrying is the wrong
 * first move - see ADR-0508.
 */
interface CheckoutFailure {
  readonly kind: 'line' | 'order' | 'unconfirmed';

  /** Already translated, or passed through from the server when there is no code to key on. */
  readonly message: string;

  /** Which line, when the server said. Null means the refusal is about the whole request. */
  readonly eventId: string | null;

  /** Whether to offer the waitlist rather than only saying no. */
  readonly fullyBooked: boolean;
}

/**
 * Everything between a cart and a ticket: the attendee details for every seat, the simulated
 * payment, and what came of it.
 *
 * <b>One path for every event, free ones included</b> (ADR-0507). There is no second door on
 * the event page any more: a free line simply reaches a total of zero, and the payment step
 * confirms the order instead of collecting a card.
 *
 * <b>Details are collected once, here, not at add-to-cart time</b> (#161). A cart holds events
 * and quantities, not people - three tickets to one event and two to another is five attendees
 * spread over two lines, and asking at add-to-cart time asks before the participant knows what
 * they are buying, then asks again every time they change their mind.
 *
 * <b>The card never leaves the browser</b> (ADR-0020 §6). `PaymentCardForm` decides the outcome
 * locally and hands back four digits; a declined card never becomes a request at all, which is
 * the strongest form of "a declined payment must not leave a ticket" - there is no ticket
 * because there was no call.
 *
 * <b>The quantity stepper is here as well as on the cart, on purpose.</b> #161 asks that
 * changing a quantity not lose details already typed for the other lines, and the only way to
 * make that true rather than merely likely is for the change to happen on this screen, against
 * these forms: `sync()` reconciles the form to the new cart instead of rebuilding it, so line
 * two survives line one changing. Sending the participant back to the cart would have meant
 * either losing every field on the way or keeping a draft of somebody's identity documents in
 * browser storage, and ADR-0508 takes the first option off the table by removing the need for
 * it.
 */
@Component({
  selector: 'app-checkout-page',
  imports: [DatePipe, ReactiveFormsModule, RouterLink, PaymentCardForm],
  templateUrl: './checkout-page.html',
  styleUrl: './checkout-page.scss',
})
export class CheckoutPage {
  private readonly fb = inject(FormBuilder);
  private readonly cartApi = inject(CartApiService);
  private readonly checkoutApi = inject(CheckoutApiService);
  private readonly waitlistApi = inject(WaitlistApiService);
  private readonly auth = inject(AuthService);
  protected readonly i18n = inject(TranslationService);

  protected readonly genderValues = GENDER_VALUES;
  protected readonly nationalityValues = NATIONALITY_VALUES;
  protected readonly maxQuantity = MAX_QUANTITY_PER_LINE;

  protected readonly cart = signal<Cart | null>(null);
  protected readonly loadFailed = signal(false);
  protected readonly step = signal<CheckoutStep>('details');

  /** The line a cart call is in flight for, so only its own controls freeze. */
  protected readonly busyEventId = signal<string | null>(null);
  protected readonly placing = signal(false);
  protected readonly failure = signal<CheckoutFailure | null>(null);

  /** Whatever the till answered that was not "approved". Never a card, never a request. */
  protected readonly declined = signal<PaymentResult | null>(null);

  protected readonly tickets = signal<TicketDetails[] | null>(null);

  /** Four digits, for the receipt line. Null for an order that had nothing to pay. */
  protected readonly paidWith = signal<string | null>(null);

  protected readonly joiningWaitlist = signal(false);
  protected readonly waitlistJoined = signal(false);
  protected readonly waitlistFailed = signal(false);

  /**
   * The caller's own profile, for the "these are my details" fill. Read once on arrival: the
   * fields it offers cannot change while this screen is open, and a participant who has just
   * edited their profile arrived here afterwards.
   */
  private readonly profile = signal<CurrentUserProfile | null>(null);

  private readonly destroyRef = inject(DestroyRef);

  /** One rename watch per attendee marked as the caller - see revokeSelfIfRenamed. */
  private readonly selfWatches = new WeakMap<AttendeeGroup, Subscription>();

  protected readonly form = this.fb.nonNullable.group({
    lines: this.fb.array<LineGroup>([]),
  });

  /** The lines in the order they were first drawn - see `sync()`. */
  protected readonly lines = signal<readonly CheckoutLine[]>([]);

  protected readonly isEmpty = computed(() => this.cart()?.lines.length === 0);

  protected readonly total = computed(() => this.cart()?.totalPrice ?? 0);

  /** A total of zero has nothing to collect, so the same step confirms instead (ADR-0507 §4). */
  protected readonly nothingToPay = computed(() => this.total() === 0);

  protected readonly formattedTotal = computed(() => this.money(this.total()));

  /**
   * A line whose event is not Published cannot be bought, and the server would refuse the
   * whole order rather than that one line. Saying so here, with a Remove beside it, is the
   * difference between a screen that explains and one that submits into a refusal.
   */
  protected readonly blockedLines = computed(() =>
    this.lines().filter((line) => line.cart.eventStatus !== 'Published'),
  );

  protected readonly canContinue = computed(
    () => !this.isEmpty() && this.blockedLines().length === 0,
  );

  constructor() {
    this.reload();

    this.auth.getCurrentUser().subscribe({
      next: (profile) => this.profile.set(profile),
      // Not a failure worth showing: the fill button simply does not appear, and every field
      // is typeable. Nothing on this screen depends on the profile except that shortcut.
      error: () => this.profile.set(null),
    });
  }

  protected money(amount: number): string {
    return formatTry(amount, this.i18n.language());
  }

  /** Free is a different answer to "what does this cost" than zero is (ADR-0020 §3). */
  protected priceLabel(amount: number): string {
    return amount === 0 ? this.i18n.t('event.free') : this.money(amount);
  }

  protected categoryLabel(line: CartLine): string {
    return eventCategoryLabel(this.i18n, line);
  }

  /** Whether this line's event asks for this field. The two names are always in the set. */
  protected collects(line: CheckoutLine, field: AttendeeField): boolean {
    return line.cart.requiredAttendeeFields.includes(field);
  }

  protected attendeesOf(line: CheckoutLine): AttendeeGroup[] {
    return line.group.controls.attendees.controls;
  }

  protected canFillFromProfile(line: CheckoutLine): boolean {
    return this.profile() !== null && this.attendeesOf(line).length > 0;
  }

  /**
   * The mask of the ID number on the caller's profile, or null when there is none. What the
   * screen can say about the number - the number itself never reaches it (ADR-0104).
   */
  protected readonly profileIdMask = computed(() => this.profile()?.nationalIdNumberMasked ?? null);

  /**
   * Copies the caller's own profile into the first attendee of this line, and marks that
   * attendee as the caller (#155).
   *
   * <b>Still never the ID number itself.</b> `GET /api/auth/me` answers with a mask and
   * nothing else (ADR-0104), so there is no full number here to copy. What changes is that
   * this screen no longer has to: the entry goes out with `forSelf`, and the server - the
   * only side that holds the number - fills it from the profile when the event asked for it.
   * So the ID field stops being required for this one attendee, and says where the number will
   * come from. A number typed anyway is kept; a passport rather than the profile's ID, say.
   *
   * The first attendee only, and only on request. Angular has no way to know which seat on a
   * line is the buyer's, and copying an identity onto a friend's ticket is the mistake #78
   * exists to prevent.
   */
  protected fillFromProfile(line: CheckoutLine): void {
    const profile = this.profile();
    const attendee = this.attendeesOf(line)[0];

    if (!profile || !attendee) {
      return;
    }

    const [firstName, ...surname] = profile.name.trim().split(/\s+/);
    const filled = { firstName: firstName ?? '', surname: surname.join(' ') };

    attendee.patchValue({
      ...filled,
      dateOfBirth: profile.dateOfBirth?.slice(0, 10) ?? '',
      gender: profile.gender ?? '',
      nationality: profile.nationality ?? '',
      forSelf: true,
    });

    if (this.collects(line, 'IdNumber') && profile.nationalIdNumberMasked) {
      attendee.controls.idNumber.clearValidators();
      attendee.controls.idNumber.updateValueAndValidity();
    }

    attendee.markAsTouched();
    this.revokeSelfIfRenamed(line, attendee, filled);
  }

  /**
   * "Use my details" and then typing somebody else's name over it turns the card into a
   * friend's - and a friend's card still marked as the caller would have the caller's ID number
   * put on it by the server, which is exactly what #156's boundary exists to stop. So the mark
   * goes the moment either name stops being the one that was filled, and the ID field is
   * required again if the event asks for it.
   */
  private revokeSelfIfRenamed(
    line: CheckoutLine,
    attendee: AttendeeGroup,
    filled: { firstName: string; surname: string },
  ): void {
    this.selfWatches.get(attendee)?.unsubscribe();

    const { firstName, surname, idNumber, forSelf } = attendee.controls;
    const watch = merge(firstName.valueChanges, surname.valueChanges)
      .pipe(takeUntilDestroyed(this.destroyRef))
      .subscribe(() => {
        if (firstName.value === filled.firstName && surname.value === filled.surname) {
          return;
        }

        forSelf.setValue(false);

        if (this.collects(line, 'IdNumber')) {
          idNumber.setValidators([Validators.required]);
          idNumber.updateValueAndValidity();
        }

        watch.unsubscribe();
        this.selfWatches.delete(attendee);
      });

    this.selfWatches.set(attendee, watch);
  }

  protected increase(line: CheckoutLine): void {
    this.setQuantity(line, line.cart.quantity + 1);
  }

  protected decrease(line: CheckoutLine): void {
    this.setQuantity(line, line.cart.quantity - 1);
  }

  protected removeLine(line: CheckoutLine): void {
    this.runCartCall(line.cart.eventId, this.cartApi.remove(line.cart.eventId));
  }

  /** Details are done: on to the card, or to the confirmation when there is nothing to pay. */
  protected toPayment(): void {
    if (!this.canContinue()) {
      return;
    }

    if (this.form.invalid) {
      this.form.markAllAsTouched();
      return;
    }

    this.failure.set(null);
    this.declined.set(null);
    this.step.set('payment');
  }

  protected backToDetails(): void {
    this.declined.set(null);
    this.step.set('details');
  }

  /**
   * What the card form answered.
   *
   * Anything but `approved` stops here: no request is made, so no seat is claimed and no
   * ticket exists to have to undo. That is #110's third hard part solved by ordering rather
   * than by compensation - there is no window in which the payment failed and the tickets
   * were already issued, because the two are not two calls.
   */
  protected onPaid(result: PaymentResult): void {
    if (result.outcome !== 'approved') {
      this.declined.set(result);
      return;
    }

    this.declined.set(null);
    this.place(result.maskedCardNumber);
  }

  /** The zero-total path: no card was asked for, so nothing was paid with. */
  protected confirmFreeOrder(): void {
    this.place(null);
  }

  protected joinWaitlist(eventId: string): void {
    this.joiningWaitlist.set(true);
    this.waitlistFailed.set(false);

    this.waitlistApi.join(eventId).subscribe({
      next: () => {
        this.joiningWaitlist.set(false);
        this.waitlistJoined.set(true);
      },
      error: () => {
        this.joiningWaitlist.set(false);
        this.waitlistFailed.set(true);
      },
    });
  }

  /** The cart line a failure named, so the panel can say which one by title. */
  protected failedLine(): CheckoutLine | null {
    const eventId = this.failure()?.eventId;

    return eventId ? (this.lines().find((line) => line.cart.eventId === eventId) ?? null) : null;
  }

  /**
   * The event to offer a waitlist for, or null for no offer.
   *
   * <b>Only a free line, and that is the server's rule rather than a preference.</b>
   * Promotion off the waitlist issues a ticket directly, with no checkout step in between, so
   * `JoinWaitlistCommandHandler` refuses a priced event outright with `EVENT_NOT_FREE`
   * (ADR-0020 §3 / ADR-0307) - queueing for one would hand out a paid ticket carrying a
   * `PricePaid` nobody paid.
   *
   * ADR-0507 moved this offer here on the grounds that checkout is where a full line is now
   * refused, which is true, and missed that checkout is also the *paid* door: most full lines
   * a participant meets here are priced. Offering the button on those was offering a `409` -
   * found by clicking it against the running API, not by reading the handler. The unit tests
   * could not have caught it: they stub the API, so the button "worked".
   */
  protected waitlistOfferFor(): string | null {
    const problem = this.failure();

    if (!problem?.fullyBooked || !problem.eventId) {
      return null;
    }

    const line = this.failedLine();

    return line && line.cart.unitPrice === 0 ? problem.eventId : null;
  }

  /** The tickets of one event, for the receipt - one group per event, in order of issue. */
  protected ticketGroups(): { eventTitle: string; tickets: TicketDetails[] }[] {
    const groups = new Map<string, { eventTitle: string; tickets: TicketDetails[] }>();

    for (const ticket of this.tickets() ?? []) {
      const group = groups.get(ticket.eventId) ?? { eventTitle: ticket.eventTitle, tickets: [] };
      group.tickets.push(ticket);
      groups.set(ticket.eventId, group);
    }

    return [...groups.values()];
  }

  /**
   * Singular and plural as two keys rather than one string with an "(s)" in it - the same
   * pair the cart already keeps, for the same reason: several of the six languages use one
   * word for both, which a suffix cannot express.
   */
  protected issuedCount(count: number): string {
    return count === 1
      ? this.i18n.t('checkout.done.summaryOne')
      : this.i18n.t('checkout.done.summary', { count });
  }

  protected totalPaid(): number {
    return (this.tickets() ?? []).reduce((sum, ticket) => sum + ticket.pricePaid, 0);
  }

  private reload(): void {
    this.cartApi.mine().subscribe({
      next: (cart) => this.sync(cart),
      error: () => this.loadFailed.set(true),
    });
  }

  private setQuantity(line: CheckoutLine, quantity: number): void {
    // The stepper never asks for zero - removing is its own verb, exactly as on the cart.
    if (quantity < 1 || quantity > MAX_QUANTITY_PER_LINE) {
      return;
    }

    this.runCartCall(line.cart.eventId, this.cartApi.setQuantity(line.cart.eventId, quantity));
  }

  private runCartCall(eventId: string, request: ReturnType<CartApiService['remove']>): void {
    this.busyEventId.set(eventId);

    request.subscribe({
      next: (cart) => {
        this.busyEventId.set(null);
        this.sync(cart);
      },
      error: () => {
        this.busyEventId.set(null);
        this.loadFailed.set(true);
      },
    });
  }

  /**
   * Reconciles the form against a cart, rather than rebuilding it.
   *
   * Two things this has to get right, and both are the reason it is not a `map`:
   *
   * <b>A group survives its line changing.</b> Growing a quantity appends an empty attendee;
   * shrinking drops the last one, which is the newest and so the least likely to have been
   * filled in. Every other line keeps every value it held. That is #161's "changing a quantity
   * does not lose details already typed for the other lines", made true by construction.
   *
   * <b>The screen's order is its own, not the cart's.</b> `GET /api/cart` sorts by
   * `updatedDate` descending, and changing a quantity updates that date - so a line the
   * participant just stepped up would jump to the top of a list they are halfway through
   * filling in. Lines are kept in the order they were first drawn and new ones appended.
   */
  private sync(cart: Cart): void {
    const previous = this.lines();

    const ordered = [
      ...previous
        .map((line) => cart.lines.find((row) => row.eventId === line.cart.eventId))
        .filter((row): row is CartLine => row !== undefined),
      ...cart.lines.filter((row) => !previous.some((line) => line.cart.eventId === row.eventId)),
    ];

    const next = ordered.map((row) => {
      const group =
        previous.find((line) => line.cart.eventId === row.eventId)?.group ??
        this.fb.nonNullable.group({
          eventId: this.fb.nonNullable.control(row.eventId),
          attendees: this.fb.array<AttendeeGroup>([]),
        });

      const attendees = group.controls.attendees;

      while (attendees.length > row.quantity) {
        attendees.removeAt(attendees.length - 1);
      }

      while (attendees.length < row.quantity) {
        attendees.push(this.newAttendee(row.requiredAttendeeFields));
      }

      return { cart: row, group } satisfies CheckoutLine;
    });

    // clear() empties the array without touching the groups themselves, so every value the
    // participant has typed comes back with them on the next line.
    const lines = this.form.controls.lines;
    lines.clear();
    for (const line of next) {
      lines.push(line.group);
    }

    this.cart.set(cart);
    this.lines.set(next);

    // A cart that emptied or lost its last buyable line under a half-finished payment step
    // has nothing left to pay for.
    if (this.step() === 'payment' && !this.canContinue()) {
      this.step.set('details');
    }
  }

  private newAttendee(collected: readonly AttendeeField[]): AttendeeGroup {
    return this.fb.nonNullable.group({
      firstName: ['', [Validators.required]],
      surname: ['', [Validators.required]],
      dateOfBirth: ['', collected.includes('DateOfBirth') ? [Validators.required] : []],
      gender: ['' as Gender | '', collected.includes('Gender') ? [Validators.required] : []],
      nationality: [
        '' as Nationality | '',
        collected.includes('Nationality') ? [Validators.required] : [],
      ],
      idNumber: ['', collected.includes('IdNumber') ? [Validators.required] : []],
      forSelf: [false],
    });
  }

  /**
   * The order as the API takes it.
   *
   * <b>A field this line's event did not ask for is sent as null, whatever the form holds.</b>
   * The controls all exist regardless - a `FormGroup` per attendee is one shape, not six - and
   * the fill-from-profile shortcut writes a gender and a nationality into every one of them.
   * ADR-0019 §5 is that a detail is collected only when the organizer's own selection asks for
   * it, so the filter belongs here, at the edge, where it holds no matter what put a value in
   * the control.
   */
  private toRequestLines(): CheckoutLineRequest[] {
    return this.lines().map((line) => ({
      eventId: line.cart.eventId,
      attendees: this.attendeesOf(line).map((attendee) => {
        const raw = attendee.getRawValue();
        const asked = (field: AttendeeField) => line.cart.requiredAttendeeFields.includes(field);

        return {
          firstName: raw.firstName.trim() || null,
          surname: raw.surname.trim() || null,
          dateOfBirth: asked('DateOfBirth') ? raw.dateOfBirth || null : null,
          gender: asked('Gender') ? raw.gender || null : null,
          nationality: asked('Nationality') ? raw.nationality || null : null,
          idNumber: asked('IdNumber') ? raw.idNumber.trim() || null : null,
          forSelf: raw.forSelf,
        } satisfies AttendeeInput;
      }),
    }));
  }

  private place(maskedCardNumber: string | null): void {
    this.placing.set(true);
    this.failure.set(null);
    this.waitlistJoined.set(false);
    this.waitlistFailed.set(false);

    this.checkoutApi.place(this.toRequestLines()).subscribe({
      next: (tickets) => {
        this.placing.set(false);
        this.tickets.set(tickets);
        this.paidWith.set(maskedCardNumber);
        this.step.set('done');
      },
      error: (error: unknown) => {
        this.placing.set(false);

        const failure = describeCheckoutError(error, this.i18n);
        this.failure.set(failure);

        // An unconfirmed request stays where it is: the next thing to do is look at My
        // tickets, not to press the button again. Everything else is fixed on the line it
        // was refused for, which is the step the lines are on.
        if (failure.kind !== 'unconfirmed') {
          this.step.set('details');
        }
      },
    });
  }
}

/**
 * The `errorCode`s a checkout `409` can carry, and what this screen says about each instead of
 * the server's own English.
 *
 * **Every event-scoped refusal is in here now** (#186, #188 added the last two). The fallback
 * below still exists for a refusal that arrives with no code, or a code added on the server
 * before this map hears about it - it is a fallback rather than the ordinary path, which is the
 * difference #186 was filed about: a cart line holds no seat (ADR-0020 §4), so an event filling
 * up or closing between adding it and paying for it is the expected case on this screen, and
 * every one of those was reaching a translated screen in English.
 */
const MESSAGE_KEY_BY_ERROR_CODE: Readonly<Record<string, string>> = {
  MISSING_REQUIRED_ATTENDEE_FIELD: 'checkout.error.missingAttendeeField',
  NOT_ENOUGH_SEATS_FOR_PARTY: 'checkout.error.notEnoughSeats',
  PERSONAL_CAP_EXCEEDED: 'checkout.error.personalCap',
  EVENT_NOT_FREE: 'checkout.error.generic',
  FULLY_BOOKED: 'checkout.error.fullyBooked',
  REGISTRATION_NOT_OPEN: 'checkout.error.registrationClosed',
};

function describeCheckoutError(error: unknown, i18n: TranslationService): CheckoutFailure {
  if (!(error instanceof HttpErrorResponse)) {
    return { kind: 'order', message: i18n.t('checkout.error.generic'), eventId: null, fullyBooked: false };
  }

  const body = error.error as { detail?: string; errorCode?: string; eventId?: string } | null;
  const eventId = body?.eventId ?? null;

  // Status 0 is the browser never getting an answer, and 5xx is the server not finishing one.
  // Either way the order may or may not have been placed, and only My tickets knows.
  if (error.status === 0 || error.status >= 500) {
    return {
      kind: 'unconfirmed',
      message: i18n.t('checkout.error.unconfirmed'),
      eventId: null,
      fullyBooked: false,
    };
  }

  if (error.status === 409) {
    const detail = body?.detail ?? '';
    const key = body?.errorCode ? MESSAGE_KEY_BY_ERROR_CODE[body.errorCode] : undefined;

    return {
      kind: eventId ? 'line' : 'order',
      message: key ? i18n.t(key) : detail || i18n.t('checkout.error.generic'),
      eventId,
      fullyBooked: body?.errorCode === FULLY_BOOKED_CODE,
    };
  }

  if (error.status === 404) {
    return { kind: 'line', message: i18n.t('checkout.error.eventGone'), eventId, fullyBooked: false };
  }

  if (error.status === 401) {
    return { kind: 'order', message: i18n.t('checkout.error.signIn'), eventId: null, fullyBooked: false };
  }

  return { kind: 'order', message: i18n.t('checkout.error.generic'), eventId, fullyBooked: false };
}

export { FULLY_BOOKED_CODE };
