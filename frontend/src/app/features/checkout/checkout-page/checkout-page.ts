import { HttpErrorResponse } from '@angular/common/http';
import { DatePipe } from '@angular/common';
import { Component, computed, DestroyRef, inject, signal } from '@angular/core';
import { FormArray, FormBuilder, FormControl, FormGroup, ReactiveFormsModule, Validators } from '@angular/forms';
import { RouterLink } from '@angular/router';
import { Subscription, filter, merge, take } from 'rxjs';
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

  /**
   * The `Idempotency-Key` this attempt sends (ADR-0313). Generated once on `toPayment()` and
   * resent unchanged for every retry of that same attempt - a resubmitted order answers with
   * the first attempt's own result instead of buying a second time. Not a signal: nothing in
   * the template reads it, it only ever travels to `checkoutApi.place`.
   */
  private idempotencyKey: string | null = null;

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

  /**
   * Lines whose first attendee the participant has said is themselves, by pressing "use my
   * details" (#155). The order carries it as `selfIndex`, and the server fills that entry's
   * deferred fields from the profile - which is how the ID number, the one field this screen
   * can never prefill, reaches the participant's own ticket without being typed.
   *
   * Only ever set by that button, never inferred from what a card holds: a friend can share a
   * name, and filling a friend's ticket from the buyer's profile is the mistake #78 exists to
   * prevent. For the same reason it does not outlive the name it was given for - see `claim`.
   */
  protected readonly selfLines = signal<ReadonlySet<string>>(new Set());

  /** One per claimed line: what gives the claim back when the name on that card changes. */
  private readonly selfWatchers = new Map<string, Subscription>();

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

    inject(DestroyRef).onDestroy(() => {
      for (const watcher of this.selfWatchers.values()) {
        watcher.unsubscribe();
      }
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

  /** Whether this line's first attendee is the participant, by their own say-so (#155). */
  protected isSelf(line: CheckoutLine): boolean {
    return this.selfLines().has(line.cart.eventId);
  }

  /**
   * The masked number the server will put on the participant's own ticket for this line, or
   * null when there is none to use: the line is not claimed, its event does not ask, or the
   * profile holds no number.
   */
  protected idFromProfile(line: CheckoutLine): string | null {
    return this.isSelf(line) && this.collects(line, 'IdNumber')
      ? (this.profile()?.nationalIdNumberMasked ?? null)
      : null;
  }

  /**
   * Copies the caller's own profile into the first attendee of this line, and marks that
   * attendee as the caller (#155).
   *
   * <b>Never the ID number.</b> `GET /api/auth/me` answers with a mask and nothing else
   * (ADR-0104), so there is no full number here to copy. What this screen can do instead is say
   * which card is the participant's, and the server fills the number from the profile for that
   * card alone - see `selfLines`.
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

    attendee.patchValue({
      firstName: firstName ?? '',
      surname: surname.join(' '),
      dateOfBirth: profile.dateOfBirth?.slice(0, 10) ?? '',
      gender: profile.gender ?? '',
      nationality: profile.nationality ?? '',
    });
    attendee.markAsTouched();

    this.claim(line.cart.eventId, attendee);
  }

  /** "Not me": the card goes back to being anybody's, and asks for everything again. */
  protected notMe(line: CheckoutLine): void {
    this.release(line.cart.eventId);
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
    this.idempotencyKey = generateIdempotencyKey();
    this.step.set('payment');
  }

  protected backToDetails(): void {
    this.declined.set(null);
    this.idempotencyKey = null;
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

    // A claimed line that left the cart takes its claim with it - otherwise the same event,
    // added again later, would come back already "you" on a card nobody filled in.
    for (const eventId of this.selfLines()) {
      if (!next.some((line) => line.cart.eventId === eventId)) {
        this.release(eventId);
      }
    }

    // A cart that emptied or lost its last buyable line under a half-finished payment step
    // has nothing left to pay for.
    if (this.step() === 'payment' && !this.canContinue()) {
      this.step.set('details');
    }
  }

  /**
   * Marks the first attendee of a line as the participant, and watches the name on it. The
   * claim was made for the name "use my details" wrote, so a different name typed over it gives
   * the claim back rather than lending the participant's ID number to whoever that is.
   */
  private claim(eventId: string, attendee: AttendeeGroup): void {
    this.selfWatchers.get(eventId)?.unsubscribe();

    const { firstName, surname } = attendee.controls;
    const claimedAs = { firstName: firstName.value.trim(), surname: surname.value.trim() };

    this.selfLines.update((lines) => new Set([...lines, eventId]));
    this.selfWatchers.set(
      eventId,
      merge(firstName.valueChanges, surname.valueChanges)
        .pipe(
          filter(
            () =>
              firstName.value.trim() !== claimedAs.firstName ||
              surname.value.trim() !== claimedAs.surname,
          ),
          take(1),
        )
        .subscribe(() => this.release(eventId)),
    );

    this.applyIdRule(eventId);
  }

  private release(eventId: string): void {
    this.selfWatchers.get(eventId)?.unsubscribe();
    this.selfWatchers.delete(eventId);
    this.selfLines.update((lines) => new Set([...lines].filter((id) => id !== eventId)));
    this.applyIdRule(eventId);
  }

  /**
   * The ID number is required wherever the event asks for it - except on the participant's own
   * card when their profile holds one, which the server fills (#155). Re-applied whenever that
   * changes, so the form holds an order back exactly when the server would refuse it.
   */
  private applyIdRule(eventId: string): void {
    const line = this.lines().find((row) => row.cart.eventId === eventId);
    const control = line ? this.attendeesOf(line)[0]?.controls.idNumber : undefined;

    if (!line || !control || !this.collects(line, 'IdNumber')) {
      return;
    }

    control.setValidators(this.idFromProfile(line) ? [] : [Validators.required]);
    control.updateValueAndValidity();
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
        } satisfies AttendeeInput;
      }),
      // #155. Always index 0 when set: the first attendee is the only card "use my details"
      // writes to, and so the only one the participant can have claimed.
      selfIndex: this.isSelf(line) ? 0 : null,
    }));
  }

  private place(maskedCardNumber: string | null): void {
    // The button is disabled while a request is open (`[disabled]="placing()"`), and this asks
    // again anyway - the same two-layer guard `AddToCartButton.add()` already uses, so an
    // impatient double press (or `onPaid`/`confirmFreeOrder` both somehow firing) cannot place
    // the order twice through this method even if the template binding is ever bypassed.
    if (this.placing()) {
      return;
    }

    this.placing.set(true);
    this.failure.set(null);
    this.waitlistJoined.set(false);
    this.waitlistFailed.set(false);

    this.checkoutApi.place(this.toRequestLines(), this.idempotencyKey).subscribe({
      next: (tickets) => {
        this.placing.set(false);
        this.idempotencyKey = null;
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

  if (error.status === 429) {
    return { kind: 'order', message: i18n.t('checkout.error.rateLimited'), eventId: null, fullyBooked: false };
  }

  return { kind: 'order', message: i18n.t('checkout.error.generic'), eventId, fullyBooked: false };
}

/**
 * `crypto.randomUUID()` needs a secure context - HTTPS, or `localhost`. Served over plain HTTP
 * from anywhere else on the network (an address on the local network, a hostname), it is
 * `undefined`, and calling it would throw - leaving nobody able to reach the payment step at
 * all. `crypto.getRandomValues` carries no such restriction, so a v4-shaped UUID is built from
 * it by hand there instead of leaving checkout broken on that path (ADR-0313).
 */
function generateIdempotencyKey(): string {
  if (typeof crypto.randomUUID === 'function') {
    return crypto.randomUUID();
  }

  const bytes = crypto.getRandomValues(new Uint8Array(16));
  bytes[6] = (bytes[6] & 0x0f) | 0x40;
  bytes[8] = (bytes[8] & 0x3f) | 0x80;
  const hex = Array.from(bytes, (byte) => byte.toString(16).padStart(2, '0')).join('');
  return `${hex.slice(0, 8)}-${hex.slice(8, 12)}-${hex.slice(12, 16)}-${hex.slice(16, 20)}-${hex.slice(20)}`;
}

export { FULLY_BOOKED_CODE };
