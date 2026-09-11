import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { provideZonelessChangeDetection } from '@angular/core';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';
import { beforeEach, describe, expect, it } from 'vitest';
import { environment } from '../../../../environments/environment';
import { CurrentUserProfile } from '../../../core/auth/auth.models';
import { TranslationService } from '../../../core/i18n/translation.service';
import { Cart, CartLine } from '../../cart/cart.models';
import { TicketDetails } from '../../tickets/ticket.models';
import { CheckoutPage } from './checkout-page';

/** Built from the environment rather than hard-coded, so the spec follows the real base URL. */
const CART_URL = `${environment.apiBaseUrl}/api/cart`;
const ME_URL = `${environment.apiBaseUrl}/api/auth/me`;
const CHECKOUT_URL = `${environment.apiBaseUrl}/api/checkout`;

const CONCERT = '0199a1b2-c3d4-7e5f-8a9b-0c1d2e3f4a5b';
const WORKSHOP = '0199a1b2-c3d4-7e5f-8a9b-0c1d2e3f4a5c';

const DECLINED_CARD = '4000000000000002';
const APPROVED_CARD = '4242424242424242';

function line(overrides: Partial<CartLine> = {}): CartLine {
  return {
    eventId: CONCERT,
    eventTitle: 'Autumn Live Session',
    categoryName: 'Concert',
    categorySlug: 'concert',
    venueName: 'Main Auditorium',
    venueCity: 'Istanbul',
    eventStartDate: '2026-11-10T10:00:00+00:00',
    eventEndDate: '2026-11-10T14:00:00+00:00',
    eventStatus: 'Published',
    quantity: 1,
    unitPrice: 150,
    lineTotal: 150,
    requiredAttendeeFields: ['FirstName', 'Surname'],
    updatedDate: '2026-09-07T08:42:33.406907+00:00',
    ...overrides,
  };
}

/** A second line that costs nothing - the only kind the waitlist will take. */
function freeWorkshop(): CartLine {
  return line({
    eventId: WORKSHOP,
    eventTitle: 'Winter Workshop',
    quantity: 1,
    unitPrice: 0,
    lineTotal: 0,
  });
}

function cart(lines: CartLine[]): Cart {
  return {
    lines,
    totalQuantity: lines.reduce((sum, item) => sum + item.quantity, 0),
    totalPrice: lines.reduce((sum, item) => sum + item.lineTotal, 0),
  };
}

function profile(overrides: Partial<CurrentUserProfile> = {}): CurrentUserProfile {
  return {
    id: '0199a1b2-c3d4-7e5f-8a9b-0c1d2e3f4aaa',
    name: 'Pat Participant',
    email: 'pat@eventticket.local',
    role: 'Participant',
    createdDate: '2026-08-01T09:00:00+00:00',
    dateOfBirth: '1995-04-01',
    gender: 'Female',
    nationality: 'UnitedKingdom',
    nationalIdNumberMasked: '•••• 8901',
    isProfileComplete: true,
    ...overrides,
  };
}

function ticket(overrides: Partial<TicketDetails> = {}): TicketDetails {
  return {
    id: '0199a1b2-c3d4-7e5f-8a9b-0c1d2e3f4b01',
    eventId: CONCERT,
    eventTitle: 'Autumn Live Session',
    eventStartDate: '2026-11-10T10:00:00+00:00',
    eventCategory: 'Concert',
    eventCategorySlug: 'concert',
    eventCoverImageUrl: 'https://cdn.example.com/events/autumn-live-session-cover.jpg',
    venueName: 'Main Auditorium',
    venueAddress: '1 Main Street',
    venueCity: 'Istanbul',
    ticketNumber: 'EVT-2026-482913',
    attendeeName: 'Pat Participant',
    attendeeDateOfBirth: null,
    attendeeGender: null,
    attendeeNationality: null,
    attendeeIdNumberMasked: null,
    qrCodeImage: 'data:image/png;base64,',
    status: 'Active',
    createdDate: '2026-09-10T09:00:00+00:00',
    pricePaid: 150,
    purchaseId: '0199a1b2-c3d4-7e5f-8a9b-0c1d2e3f4c01',
    ...overrides,
  };
}

describe('CheckoutPage', () => {
  let fixture: ComponentFixture<CheckoutPage>;
  let http: HttpTestingController;

  const text = () => fixture.nativeElement.textContent ?? '';

  /**
   * Scoped to this component's own root rather than the document. The app shell has a form of
   * its own - the header search box, on every route - so an unscoped `querySelector('form')`
   * drives the wrong one and reports a convincing wrong answer.
   */
  const root = (): HTMLElement => fixture.nativeElement.querySelector('.checkout');
  const rows = (): HTMLElement[] => Array.from(root().querySelectorAll('.checkout-line'));
  const attendees = (row: HTMLElement): HTMLElement[] =>
    Array.from(row.querySelectorAll('.checkout-attendee'));
  const field = (block: HTMLElement, name: string): HTMLInputElement | HTMLSelectElement =>
    block.querySelector(`[formcontrolname="${name}"]`)!;
  const continueButton = (): HTMLButtonElement =>
    root().querySelector('.checkout__summary button[type="submit"]')!;

  function typeInto(control: HTMLInputElement | HTMLSelectElement, value: string): void {
    control.value = value;
    control.dispatchEvent(new Event(control.tagName === 'SELECT' ? 'change' : 'input'));
  }

  /** Fills every drawn field on every attendee, so the form is valid enough to move on. */
  function fillEveryAttendee(): void {
    for (const row of rows()) {
      for (const [index, block] of attendees(row).entries()) {
        for (const control of Array.from(
          block.querySelectorAll<HTMLInputElement | HTMLSelectElement>('[formcontrolname]'),
        )) {
          const name = control.getAttribute('formcontrolname')!;

          if (control.tagName === 'SELECT') {
            typeInto(control, (control as HTMLSelectElement).options[1].value);
          } else if (name === 'dateOfBirth') {
            typeInto(control, '1990-01-01');
          } else {
            typeInto(control, `${name}-${index}`);
          }
        }
      }
    }

    fixture.detectChanges();
  }

  async function load(body: Cart, me: CurrentUserProfile | null = profile()): Promise<void> {
    http.expectOne({ method: 'GET', url: CART_URL }).flush(body);

    const meRequest = http.expectOne({ method: 'GET', url: ME_URL });
    if (me) {
      meRequest.flush(me);
    } else {
      meRequest.flush(null, { status: 500, statusText: 'Server Error' });
    }

    await fixture.whenStable();
    fixture.detectChanges();
  }

  /** Details filled, on to the card step. */
  async function reachPayment(): Promise<void> {
    fillEveryAttendee();
    continueButton().click();
    await fixture.whenStable();
    fixture.detectChanges();
  }

  /** Pays with one of ADR-0020 §6's test numbers, through the real card form. */
  async function payWith(number: string): Promise<void> {
    const form = root().querySelector('app-payment-card-form')!;
    (form.querySelector('.payment-card__test-toggle') as HTMLButtonElement).click();
    fixture.detectChanges();

    const card = Array.from(form.querySelectorAll<HTMLButtonElement>('.payment-card__test-cards button')).find(
      (button) => button.textContent?.includes(number),
    )!;
    card.click();
    fixture.detectChanges();

    (form.querySelector('.payment-card__pay') as HTMLButtonElement).click();
    await fixture.whenStable();
    fixture.detectChanges();
  }

  beforeEach(async () => {
    TestBed.configureTestingModule({
      providers: [
        provideZonelessChangeDetection(),
        provideHttpClient(),
        provideHttpClientTesting(),
        provideRouter([]),
      ],
    });

    // Pinned rather than assumed: TranslationService keeps whatever language was last set, so
    // a test that switches it would otherwise leak into the next file's assertions.
    TestBed.inject(TranslationService).setLanguage('en');

    http = TestBed.inject(HttpTestingController);
    fixture = TestBed.createComponent(CheckoutPage);
    await fixture.whenStable();
  });

  it('draws one attendee block per seat, grouped by line', async () => {
    await load(
      cart([
        line({ quantity: 2 }),
        line({ eventId: WORKSHOP, eventTitle: 'Winter Workshop', quantity: 1, lineTotal: 150 }),
      ]),
    );

    expect(rows()).toHaveLength(2);
    expect(attendees(rows()[0])).toHaveLength(2);
    expect(attendees(rows()[1])).toHaveLength(1);
  });

  /**
   * ADR-0019 §5: a detail is asked for only when that event's own selection asks for it. The
   * second line is the control - the same screen, the same block, drawing two fields where the
   * first draws six.
   */
  it('draws only the fields each line\'s own event asks for', async () => {
    await load(
      cart([
        line({
          requiredAttendeeFields: ['FirstName', 'Surname', 'DateOfBirth', 'Gender', 'Nationality', 'IdNumber'],
        }),
        line({ eventId: WORKSHOP, eventTitle: 'Winter Workshop' }),
      ]),
    );

    const asksForEverything = attendees(rows()[0])[0];
    const asksForNames = attendees(rows()[1])[0];

    expect(asksForEverything.querySelectorAll('[formcontrolname]')).toHaveLength(6);
    expect(asksForNames.querySelectorAll('[formcontrolname]')).toHaveLength(2);
    expect(asksForNames.querySelector('[formcontrolname="idNumber"]')).toBeNull();
  });

  /**
   * #161's own "done when": changing a quantity does not lose details already typed for the
   * other lines. The reconciliation in `sync()` is what makes this true - a rebuild would pass
   * every other test in this file and fail only this one.
   */
  it('keeps the other line\'s typed details when one line\'s quantity changes', async () => {
    await load(
      cart([
        line({ quantity: 1 }),
        line({ eventId: WORKSHOP, eventTitle: 'Winter Workshop', quantity: 1 }),
      ]),
    );

    typeInto(field(attendees(rows()[1])[0], 'firstName'), 'Alex');
    fixture.detectChanges();

    (rows()[0].querySelectorAll('button.stepper')[1] as HTMLButtonElement).click();

    http.expectOne({ method: 'PUT', url: `${CART_URL}/${CONCERT}` }).flush(
      cart([
        line({ quantity: 2, lineTotal: 300 }),
        line({ eventId: WORKSHOP, eventTitle: 'Winter Workshop', quantity: 1 }),
      ]),
    );
    await fixture.whenStable();
    fixture.detectChanges();

    expect(attendees(rows()[0])).toHaveLength(2);
    expect((field(attendees(rows()[1])[0], 'firstName') as HTMLInputElement).value).toBe('Alex');
  });

  /**
   * `GET /api/cart` sorts by `updatedDate` descending and changing a quantity bumps that date,
   * so the line just stepped up comes back first. The screen keeps its own order: a line
   * jumping to the top of a form somebody is halfway through is a worse answer than a stale
   * sort.
   */
  it('keeps the lines in the order they were first drawn when the cart reorders itself', async () => {
    await load(
      cart([
        line({ quantity: 1 }),
        line({ eventId: WORKSHOP, eventTitle: 'Winter Workshop', quantity: 1 }),
      ]),
    );

    (rows()[1].querySelectorAll('button.stepper')[1] as HTMLButtonElement).click();

    // The workshop line now sorts first, exactly as the API would return it.
    http.expectOne({ method: 'PUT', url: `${CART_URL}/${WORKSHOP}` }).flush(
      cart([
        line({ eventId: WORKSHOP, eventTitle: 'Winter Workshop', quantity: 2, lineTotal: 300 }),
        line({ quantity: 1 }),
      ]),
    );
    await fixture.whenStable();
    fixture.detectChanges();

    expect(rows()[0].textContent).toContain('Autumn Live Session');
    expect(rows()[1].textContent).toContain('Winter Workshop');
  });

  it('refuses to continue while a line is no longer on sale, and says which', async () => {
    await load(cart([line({ eventStatus: 'RegistrationClosed' })]));

    expect(continueButton().disabled).toBe(true);
    expect(text()).toContain('no longer on sale');

    // No quantity makes it buyable, so the only live control on that row is Remove.
    const steppers = Array.from(rows()[0].querySelectorAll<HTMLButtonElement>('button.stepper'));
    expect(steppers.every((stepper) => stepper.disabled)).toBe(true);
    expect(rows()[0].querySelector<HTMLButtonElement>('.checkout-line__remove')!.disabled).toBe(false);

    // The control: the same screen with a Published line offers the way on.
    await fixture.whenStable();
    rows()[0].querySelector<HTMLButtonElement>('.checkout-line__remove')!.click();
    http.expectOne({ method: 'DELETE', url: `${CART_URL}/${CONCERT}` }).flush(cart([line()]));
    await fixture.whenStable();
    fixture.detectChanges();

    expect(continueButton().disabled).toBe(false);

    // The control for the stepper assertion above: on a line that can be bought, the plus is
    // live. Without it, "every stepper is disabled" would also pass on a screen that had
    // disabled them for everybody.
    const plus = Array.from(rows()[0].querySelectorAll<HTMLButtonElement>('button.stepper'))[1];
    expect(plus.disabled).toBe(false);
  });

  it('fills the first attendee from the profile, but never the ID number', async () => {
    await load(
      cart([
        line({
          requiredAttendeeFields: ['FirstName', 'Surname', 'DateOfBirth', 'Gender', 'Nationality', 'IdNumber'],
          quantity: 2,
        }),
      ]),
    );

    root().querySelector<HTMLButtonElement>('.checkout-attendee__me button')!.click();
    fixture.detectChanges();

    const mine = attendees(rows()[0])[0];
    expect((field(mine, 'firstName') as HTMLInputElement).value).toBe('Pat');
    expect((field(mine, 'surname') as HTMLInputElement).value).toBe('Participant');
    expect((field(mine, 'dateOfBirth') as HTMLInputElement).value).toBe('1995-04-01');
    expect((field(mine, 'gender') as HTMLSelectElement).value).toBe('Female');
    expect((field(mine, 'nationality') as HTMLSelectElement).value).toBe('UnitedKingdom');

    // The profile answers with a mask and nothing else (ADR-0104), so there is nothing to copy.
    expect((field(mine, 'idNumber') as HTMLInputElement).value).toBe('');

    // The second attendee is somebody else, and stays empty. Borrowing the buyer's identity
    // for a friend's ticket is the mistake #78 exists to prevent.
    expect((field(attendees(rows()[0])[1], 'firstName') as HTMLInputElement).value).toBe('');
  });

  /**
   * #155. "Use my details" does not only fill the card - it says the card is the participant,
   * and the order carries that as `selfIndex`, so the server can put the ID number on their
   * ticket from the profile. The field stops being required on that card alone, and says why.
   */
  it('marks the filled attendee as the participant, and lets the ID number come from the profile', async () => {
    await load(cart([line({ requiredAttendeeFields: ['FirstName', 'Surname', 'IdNumber'] })]));

    root().querySelector<HTMLButtonElement>('.checkout-attendee__me button')!.click();
    fixture.detectChanges();

    expect(text()).toContain('These are your details.');
    expect(text()).toContain('Leave this empty to use the number on your profile (•••• 8901).');

    // Nothing typed into the ID field, and the order still goes through.
    continueButton().click();
    await fixture.whenStable();
    fixture.detectChanges();
    await payWith(APPROVED_CARD);

    const sent = http.expectOne({ method: 'POST', url: CHECKOUT_URL }).request.body;
    expect(sent.lines[0].selfIndex).toBe(0);
    expect(sent.lines[0].attendees[0].idNumber).toBeNull();
  });

  /** The control for the test above: a line nobody claimed goes out without a mark. */
  it('sends no selfIndex for a line whose first attendee nobody claimed', async () => {
    await load(cart([line({ requiredAttendeeFields: ['FirstName', 'Surname', 'IdNumber'] })]));
    await reachPayment();
    await payWith(APPROVED_CARD);

    const sent = http.expectOne({ method: 'POST', url: CHECKOUT_URL }).request.body;
    expect(sent.lines[0].selfIndex).toBeNull();
  });

  /**
   * The claim was made for the name "use my details" wrote. A different name typed over it
   * gives the claim back - otherwise the participant's ID number would go onto whoever that is,
   * which is #78's mistake arriving through the one door #155 opened.
   */
  it('gives the claim back once a different name is typed over the filled one', async () => {
    await load(cart([line({ requiredAttendeeFields: ['FirstName', 'Surname', 'IdNumber'] })]));

    root().querySelector<HTMLButtonElement>('.checkout-attendee__me button')!.click();
    fixture.detectChanges();

    typeInto(field(attendees(rows()[0])[0], 'firstName'), 'Alex');
    fixture.detectChanges();

    expect(text()).not.toContain('These are your details.');
    expect(text()).not.toContain('Leave this empty to use the number');

    // The number is asked for again, so the empty field now holds the order back.
    continueButton().click();
    await fixture.whenStable();
    fixture.detectChanges();

    expect(root().querySelector('app-payment-card-form')).toBeNull();
    expect(text()).toContain('This is required.');
  });

  it('gives the claim back on "Not me", and the order goes out without a mark', async () => {
    await load(cart([line({ requiredAttendeeFields: ['FirstName', 'Surname', 'IdNumber'] })]));

    root().querySelector<HTMLButtonElement>('.checkout-attendee__me button')!.click();
    fixture.detectChanges();

    // Once claimed, the one button in that paragraph is "Not me".
    root().querySelector<HTMLButtonElement>('.checkout-attendee__me button')!.click();
    fixture.detectChanges();

    expect(text()).not.toContain('These are your details.');
    expect(root().querySelector('.checkout-attendee__me button')!.textContent).toContain('Use my details');

    typeInto(field(attendees(rows()[0])[0], 'idNumber'), 'P1234567');
    fixture.detectChanges();
    continueButton().click();
    await fixture.whenStable();
    fixture.detectChanges();
    await payWith(APPROVED_CARD);

    const sent = http.expectOne({ method: 'POST', url: CHECKOUT_URL }).request.body;
    expect(sent.lines[0].selfIndex).toBeNull();
    expect(sent.lines[0].attendees[0].idNumber).toBe('P1234567');
  });

  /** Nothing on the profile to fill from: still the participant's card, still asked for. */
  it("still asks for the ID number on the participant's own card when the profile holds none", async () => {
    await load(
      cart([line({ requiredAttendeeFields: ['FirstName', 'Surname', 'IdNumber'] })]),
      profile({ nationalIdNumberMasked: null }),
    );

    root().querySelector<HTMLButtonElement>('.checkout-attendee__me button')!.click();
    fixture.detectChanges();

    expect(text()).toContain('These are your details.');
    expect(text()).toContain('Your profile holds no ID number, so type it here.');

    continueButton().click();
    await fixture.whenStable();
    fixture.detectChanges();

    expect(root().querySelector('app-payment-card-form')).toBeNull();
  });

  it('collects a card when there is something to pay', async () => {
    await load(cart([line()]));
    await reachPayment();

    expect(root().querySelector('app-payment-card-form')).not.toBeNull();
  });

  /**
   * ADR-0507 §4. The control is the test above: the same screen, the same step, one with a
   * card form and one without, told apart only by the total.
   */
  it('confirms rather than collecting a card when the total is zero', async () => {
    await load(cart([line({ unitPrice: 0, lineTotal: 0 })]));
    await reachPayment();

    expect(root().querySelector('app-payment-card-form')).toBeNull();
    expect(text()).toContain('nothing to pay');

    root().querySelector<HTMLButtonElement>('.checkout__actions button')!.click();
    await fixture.whenStable();

    expect(http.expectOne({ method: 'POST', url: CHECKOUT_URL }).request.body.lines).toHaveLength(1);
  });

  /**
   * `place()`'s own synchronous `if (this.placing()) return;` - the same two-layer guard
   * `AddToCartButton.add()` already has, applied here for the first time. `[disabled]="placing()"`
   * is the first layer and would already stop a real click; this checks the method refuses a
   * second call even so, the way the template binding being bypassed - or `onPaid` and
   * `confirmFreeOrder` somehow both firing - would need it to.
   */
  it('does not place the order a second time while the first is still in flight', async () => {
    await load(cart([line({ unitPrice: 0, lineTotal: 0 })]));
    await reachPayment();

    const confirmButton = root().querySelector<HTMLButtonElement>('.checkout__actions button')!;

    // Both clicks fire before change detection has a chance to apply `[disabled]="placing()"`
    // to the DOM - `[disabled]` alone cannot be what stops the second one here, which is the
    // point: this is checking `place()`'s own synchronous guard, not the template binding a
    // real double-click would also be stopped by.
    confirmButton.click();
    confirmButton.click();
    await fixture.whenStable();

    // Exactly one request - a second one here would mean the order was placed twice.
    http.expectOne({ method: 'POST', url: CHECKOUT_URL });
  });

  it('shows a rate-limited message on a 429, not the generic failure', async () => {
    await load(cart([line()]));
    await reachPayment();
    await payWith(APPROVED_CARD);

    http
      .expectOne({ method: 'POST', url: CHECKOUT_URL })
      .flush('Too Many Requests', { status: 429, statusText: 'Too Many Requests' });
    await fixture.whenStable();
    fixture.detectChanges();

    const failure = root().querySelector('.checkout__failure')!;
    expect(failure.textContent).toContain('Too many attempts. Please wait a few minutes and try again.');
    expect(failure.textContent).not.toContain('Your order could not be completed');
  });

  /**
   * #110's third hard part, and the one this whole ordering exists for: a declined card must
   * not leave a ticket. It cannot, because a declined card never becomes a request - there is
   * no window between the two in which one has happened and the other has not.
   *
   * Mutated to check it can fail: dropping the `outcome !== 'approved'` guard in `onPaid`
   * makes this test red on the `expectNone` and leaves every other test in this file green.
   */
  it('makes no request at all when the card is declined', async () => {
    await load(cart([line()]));
    await reachPayment();
    await payWith(DECLINED_CARD);

    http.expectNone({ method: 'POST', url: CHECKOUT_URL });
    expect(text()).toContain('Declined');
    expect(text()).toContain('no card was charged');
  });

  it('places the order and shows the tickets it got back', async () => {
    await load(cart([line({ quantity: 2, lineTotal: 300 })]));
    await reachPayment();
    await payWith(APPROVED_CARD);

    http.expectOne({ method: 'POST', url: CHECKOUT_URL }).flush([
      ticket(),
      ticket({ id: '0199a1b2-c3d4-7e5f-8a9b-0c1d2e3f4b02', ticketNumber: 'EVT-2026-482914' }),
    ]);
    await fixture.whenStable();
    fixture.detectChanges();

    expect(text()).toContain('2 tickets issued');
    expect(text()).toContain('EVT-2026-482913');
    expect(text()).toContain('EVT-2026-482914');
    // Four digits, and only ever four - the rest never left the card form (ADR-0020 §6).
    expect(text()).toContain('4242');
    expect(text()).not.toContain(APPROVED_CARD);
  });

  /**
   * ADR-0313: a resubmission of the same attempt has to carry the same key, so the backend can
   * tell a retry from a second purchase. `toPayment()` mints one when the screen reaches the
   * card step, and `place()` sends whatever it minted.
   */
  it('sends an Idempotency-Key header with the order', async () => {
    await load(cart([line()]));
    await reachPayment();
    await payWith(APPROVED_CARD);

    const request = http.expectOne({ method: 'POST', url: CHECKOUT_URL });
    expect(request.request.headers.get('Idempotency-Key')).toBeTruthy();

    request.flush([ticket()]);
  });

  /**
   * A refused order sends the screen back to details (see `place`'s error branch below), and
   * from there back to payment is a new attempt, not a retry of the refused one - it needs its
   * own key, not the one the server already knows was refused.
   */
  it('mints a new Idempotency-Key for the next attempt after a refusal', async () => {
    await load(cart([line()]));
    await reachPayment();
    await payWith(APPROVED_CARD);

    const firstRequest = http.expectOne({ method: 'POST', url: CHECKOUT_URL });
    const firstKey = firstRequest.request.headers.get('Idempotency-Key');

    firstRequest.flush(
      { title: 'Conflict', status: 409, detail: 'This event is fully booked.', errorCode: 'FULLY_BOOKED' },
      { status: 409, statusText: 'Conflict' },
    );
    await fixture.whenStable();
    fixture.detectChanges();

    await reachPayment();
    await payWith(APPROVED_CARD);

    const secondRequest = http.expectOne({ method: 'POST', url: CHECKOUT_URL });
    const secondKey = secondRequest.request.headers.get('Idempotency-Key');

    expect(secondKey).toBeTruthy();
    expect(secondKey).not.toBe(firstKey);

    secondRequest.flush([ticket()]);
  });

  /**
   * `crypto.randomUUID` needs a secure context - HTTPS, or `localhost` - and is `undefined`
   * anywhere else on plain HTTP. Without a fallback, `toPayment()` would throw there and
   * nobody could reach the payment step at all (ADR-0313's review finding).
   */
  it('still mints an Idempotency-Key when crypto.randomUUID is unavailable', async () => {
    const original = crypto.randomUUID;
    // @ts-expect-error - simulating an insecure context, where this really is undefined.
    crypto.randomUUID = undefined;

    try {
      await load(cart([line()]));
      await reachPayment();
      await payWith(APPROVED_CARD);

      const request = http.expectOne({ method: 'POST', url: CHECKOUT_URL });
      const key = request.request.headers.get('Idempotency-Key');

      expect(key).toMatch(/^[0-9a-f]{8}-[0-9a-f]{4}-4[0-9a-f]{3}-[89ab][0-9a-f]{3}-[0-9a-f]{12}$/i);

      request.flush([ticket()]);
    } finally {
      crypto.randomUUID = original;
    }
  });

  /**
   * ADR-0019 §5 again, from the other end. Every attendee group carries all six controls
   * whatever the event asked for, and "use my details" writes a gender and a nationality into
   * the first one - so the filter has to live at the request edge, not at the form.
   */
  it('sends null for a field the event never asked for, even when the form holds one', async () => {
    await load(cart([line({ requiredAttendeeFields: ['FirstName', 'Surname'] })]));

    root().querySelector<HTMLButtonElement>('.checkout-attendee__me button')!.click();
    fixture.detectChanges();

    await reachPayment();
    await payWith(APPROVED_CARD);

    const sent = http.expectOne({ method: 'POST', url: CHECKOUT_URL }).request.body;
    const attendee = sent.lines[0].attendees[0];

    expect(attendee.firstName).toBe('firstName-0');
    expect(attendee.gender).toBeNull();
    expect(attendee.nationality).toBeNull();
    expect(attendee.dateOfBirth).toBeNull();
    expect(attendee.idNumber).toBeNull();
  });

  it('names the line a 409 refused, and offers the waitlist when it is full', async () => {
    // The workshop is free: the waitlist refuses a priced event outright, so a free line is
    // the only kind the offer can appear on - see `waitlistOfferFor`. The concert beside it
    // stays priced, so the order still has something to pay and reaches the card form.
    await load(
      cart([
        line({ quantity: 1 }),
        line({ eventId: WORKSHOP, eventTitle: 'Winter Workshop', quantity: 1, unitPrice: 0, lineTotal: 0 }),
      ]),
    );
    await reachPayment();
    await payWith(APPROVED_CARD);

    http.expectOne({ method: 'POST', url: CHECKOUT_URL }).flush(
      {
        title: 'Conflict',
        status: 409,
        detail: 'This event is fully booked.',
        errorCode: 'FULLY_BOOKED',
        eventId: WORKSHOP,
      },
      { status: 409, statusText: 'Conflict' },
    );
    await fixture.whenStable();
    fixture.detectChanges();

    const failure = root().querySelector('.checkout__failure')!;
    expect(failure.textContent).toContain('Winter Workshop');
    expect(failure.textContent).not.toContain('Autumn Live Session');
    expect(failure.textContent).toContain('Nothing was bought');

    failure.querySelector<HTMLButtonElement>('button')!.click();
    expect(
      http.expectOne({
        method: 'POST',
        url: `${environment.apiBaseUrl}/api/events/${WORKSHOP}/waitlist`,
      }),
    ).toBeTruthy();
  });

  /**
   * #186/#188. This screen used to string-match "This event is fully booked." byte for byte,
   * and #188 removed the comment on `TicketRegistrar` warning that the sentence was
   * load-bearing - correctly, because the register button had stopped depending on it. This
   * screen had not. These two are the same pair #188 wrote for `register-button.spec.ts`, one
   * for each direction, so neither the message nor the code can change without one of them
   * noticing.
   */
  it('offers the waitlist for the FULLY_BOOKED code even when the message has been reworded', async () => {
    await load(cart([line(), freeWorkshop()]));
    await reachPayment();
    await payWith(APPROVED_CARD);

    http.expectOne({ method: 'POST', url: CHECKOUT_URL }).flush(
      {
        status: 409,
        detail: 'Sorry, no seats are left for this event.',
        errorCode: 'FULLY_BOOKED',
        eventId: WORKSHOP,
      },
      { status: 409, statusText: 'Conflict' },
    );
    await fixture.whenStable();
    fixture.detectChanges();

    expect(root().querySelector('.checkout__failure button')).not.toBeNull();
  });

  /**
   * The control for the offer, and a bug the unit tests could not have found on their own:
   * `JoinWaitlistCommandHandler` refuses a priced event with `EVENT_NOT_FREE`, because
   * promotion off the waitlist issues a ticket with no checkout step in between (ADR-0020 §3 /
   * ADR-0307). Offering the button on a priced line was offering a 409 - confirmed against the
   * running API, where a full free event answers `201` and a full priced one answers `409`.
   */
  it('does not offer the waitlist for a priced line, which the waitlist would refuse', async () => {
    await load(cart([line(), freeWorkshop()]));
    await reachPayment();
    await payWith(APPROVED_CARD);

    http.expectOne({ method: 'POST', url: CHECKOUT_URL }).flush(
      { status: 409, detail: 'This event is fully booked.', errorCode: 'FULLY_BOOKED', eventId: CONCERT },
      { status: 409, statusText: 'Conflict' },
    );
    await fixture.whenStable();
    fixture.detectChanges();

    // The panel still names the line and says nothing was bought; only the offer is absent.
    expect(root().querySelector('.checkout__failure')!.textContent).toContain('Autumn Live Session');
    expect(root().querySelector('.checkout__failure button')).toBeNull();
  });

  it('does not offer the waitlist for the old sentence with no code attached', async () => {
    // A free line, so the price gate is satisfied and the missing code is the only difference
    // between this and the test above it.
    await load(cart([line(), freeWorkshop()]));
    await reachPayment();
    await payWith(APPROVED_CARD);

    http.expectOne({ method: 'POST', url: CHECKOUT_URL }).flush(
      { status: 409, detail: 'This event is fully booked.', eventId: WORKSHOP },
      { status: 409, statusText: 'Conflict' },
    );
    await fixture.whenStable();
    fixture.detectChanges();

    // The panel is still there, naming the line - only the waitlist offer is gone.
    expect(root().querySelector('.checkout__failure')).not.toBeNull();
    expect(root().querySelector('.checkout__failure button')).toBeNull();
  });

  /**
   * The half of #186 that is not about the waitlist. Both of these reached a translated screen
   * in the server's English until #188 gave them codes to key on, and a cart line holds no seat
   * (ADR-0020 §4) - so on this screen they are the ordinary refusals, not the exotic ones.
   */
  it('translates FULLY_BOOKED rather than passing the English through', async () => {
    await load(cart([line()]));
    await reachPayment();
    await payWith(APPROVED_CARD);

    http.expectOne({ method: 'POST', url: CHECKOUT_URL }).flush(
      {
        status: 409,
        detail: 'This event is fully booked.',
        errorCode: 'FULLY_BOOKED',
        eventId: CONCERT,
      },
      { status: 409, statusText: 'Conflict' },
    );
    await fixture.whenStable();
    fixture.detectChanges();

    expect(text()).not.toContain('This event is fully booked.');
    expect(text()).toContain('sold out since you added it');
  });

  it('translates REGISTRATION_NOT_OPEN rather than passing the English through', async () => {
    await load(cart([line()]));
    await reachPayment();
    await payWith(APPROVED_CARD);

    http.expectOne({ method: 'POST', url: CHECKOUT_URL }).flush(
      {
        status: 409,
        detail: 'Registration is not open for this event.',
        errorCode: 'REGISTRATION_NOT_OPEN',
        eventId: CONCERT,
      },
      { status: 409, statusText: 'Conflict' },
    );
    await fixture.whenStable();
    fixture.detectChanges();

    expect(text()).not.toContain('Registration is not open for this event.');
    expect(text()).toContain('no longer open for registration');
  });

  it('translates a 409 that carries a code rather than showing the server\'s English', async () => {
    await load(cart([line()]));
    await reachPayment();
    await payWith(APPROVED_CARD);

    http.expectOne({ method: 'POST', url: CHECKOUT_URL }).flush(
      {
        status: 409,
        detail: 'You already hold 10 ticket(s) for this event; registering 1 more would pass the 10-ticket limit.',
        errorCode: 'PERSONAL_CAP_EXCEEDED',
        eventId: CONCERT,
      },
      { status: 409, statusText: 'Conflict' },
    );
    await fixture.whenStable();
    fixture.detectChanges();

    expect(text()).toContain('ten-ticket limit');
    expect(text()).not.toContain('registering 1 more');
  });

  /**
   * A request that never came back may still have issued the tickets. Retrying is the one
   * thing that turns "we do not know" into two orders, so the screen points at My tickets
   * first and does not offer to place it again.
   */
  it('does not offer a retry when it could not tell whether the order went through', async () => {
    await load(cart([line()]));
    await reachPayment();
    await payWith(APPROVED_CARD);

    http.expectOne({ method: 'POST', url: CHECKOUT_URL }).error(new ProgressEvent('error'), {
      status: 0,
      statusText: 'Unknown Error',
    });
    await fixture.whenStable();
    fixture.detectChanges();

    expect(text()).toContain('could not confirm');
    expect(root().querySelector('.checkout__failure a')!.getAttribute('href')).toBe('/tickets/mine');
    expect(root().querySelector('.checkout__summary')).toBeNull();
  });

  it('says there is nothing to check out rather than showing an empty form', async () => {
    await load(cart([]));

    expect(rows()).toHaveLength(0);
    expect(text()).toContain('nothing to check out');
  });

  /** The fill is a shortcut, not a dependency: nothing else on the screen needs the profile. */
  it('still lets every field be typed when the profile could not be read', async () => {
    await load(cart([line()]), null);

    expect(root().querySelector('.checkout-attendee__me')).toBeNull();
    expect(attendees(rows()[0])[0].querySelectorAll('[formcontrolname]')).toHaveLength(2);
  });
});
