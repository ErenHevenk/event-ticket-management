import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { provideZonelessChangeDetection } from '@angular/core';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';
import { beforeEach, describe, expect, it } from 'vitest';
import { TranslationService } from '../../../core/i18n/translation.service';
import { environment } from '../../../../environments/environment';
import { Cart, CartLine } from '../cart.models';
import { CartPage } from './cart-page';

/** Built from the environment rather than hard-coded, so the spec follows the real base URL. */
const CART_URL = `${environment.apiBaseUrl}/api/cart`;

const FIRST_EVENT = '0199a1b2-c3d4-7e5f-8a9b-0c1d2e3f4a5b';
const SECOND_EVENT = '0199a1b2-c3d4-7e5f-8a9b-0c1d2e3f4a5c';

function line(overrides: Partial<CartLine> = {}): CartLine {
  return {
    eventId: FIRST_EVENT,
    eventTitle: 'Autumn Live Session',
    categoryName: 'Concert',
    categorySlug: 'concert',
    venueName: 'Main Auditorium',
    venueCity: 'Istanbul',
    eventStartDate: '2026-11-10T10:00:00+00:00',
    eventEndDate: '2026-11-10T14:00:00+00:00',
    eventStatus: 'Published',
    quantity: 2,
    unitPrice: 150,
    lineTotal: 300,
    requiredAttendeeFields: ['FirstName', 'Surname'],
    updatedDate: '2026-09-07T08:42:33.406907+00:00',
    ...overrides,
  };
}

function cart(lines: CartLine[]): Cart {
  return {
    lines,
    totalQuantity: lines.reduce((sum, item) => sum + item.quantity, 0),
    totalPrice: lines.reduce((sum, item) => sum + item.lineTotal, 0),
  };
}

describe('CartPage', () => {
  let fixture: ComponentFixture<CartPage>;
  let http: HttpTestingController;

  const text = () => fixture.nativeElement.textContent ?? '';

  /**
   * Scoped to the component's own root, not the document: a bare querySelector would also
   * reach anything the test harness renders around it and manufacture a convincing wrong
   * answer about which control was found.
   */
  const root = (): HTMLElement => fixture.nativeElement.querySelector('.cart');
  const rows = (): HTMLElement[] => Array.from(root().querySelectorAll('.cart-line'));
  const steppers = (row: HTMLElement): HTMLButtonElement[] =>
    Array.from(row.querySelectorAll('button.stepper'));
  const removeButton = (row: HTMLElement): HTMLButtonElement =>
    row.querySelector('.cart-line__remove')!;

  async function load(body: Cart): Promise<void> {
    http.expectOne({ method: 'GET', url: CART_URL }).flush(body);
    await fixture.whenStable();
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

    // Pinned rather than assumed: this file switches language in two tests, and the service
    // keeps that choice, so without this the next test inherits it (the leak that turned
    // develop red in #95).
    TestBed.inject(TranslationService).setLanguage('en');

    http = TestBed.inject(HttpTestingController);
    fixture = TestBed.createComponent(CartPage);
    await fixture.whenStable();
  });

  it('reads the cart on load and lists a row for each line', async () => {
    await load(cart([line(), line({ eventId: SECOND_EVENT, eventTitle: 'Winter Stand-up' })]));

    expect(rows()).toHaveLength(2);
    expect(text()).toContain('Autumn Live Session');
    expect(text()).toContain('Winter Stand-up');
  });

  it('says the cart is empty rather than showing an empty list', async () => {
    await load(cart([]));

    expect(rows()).toHaveLength(0);
    expect(text()).toContain('There is nothing in your cart yet.');
  });

  it('offers the most-liked-events carousel once it has something to show', async () => {
    await load(cart([]));

    http.expectOne((r) => r.url === `${environment.apiBaseUrl}/api/events/trending`).flush([
      {
        id: FIRST_EVENT,
        title: 'Autumn Live Session',
        categoryName: 'Concert',
        categorySlug: 'concert',
        venueName: 'Main Auditorium',
        venueCity: 'Istanbul',
        startDate: '2026-11-10T10:00:00+00:00',
        price: 150,
        coverImageUrl: 'https://cdn.example.com/events/cover.jpg',
        favouriteCount: 3,
      },
    ]);
    await fixture.whenStable();

    expect(text()).toContain('Most liked events');
    expect(text()).toContain('Autumn Live Session');
  });

  it('shows the server total rather than one it added up itself', async () => {
    // The lines deliberately do not add up to the total the server sent. The screen must
    // print what it was given: if it ever starts summing the lines locally, it will disagree
    // with the server the first time a price moves between two calls.
    await load({ lines: [line()], totalQuantity: 2, totalPrice: 999 });

    expect(text()).toContain('999');
    expect(text()).not.toContain('300,00');
  });

  /**
   * All three figures, not only the unit price. The first version of this test asserted that
   * "Free" appeared somewhere, which the unit price satisfied on its own while the line total
   * beside it still read `0.00 ₺` - a row saying "Free each" over a formatted zero, which is
   * the doubt ADR-0020 §3 exists to remove. A browser found it; this pins it.
   */
  it('prints Free rather than a formatted zero, for the unit, the line and the total', async () => {
    await load(cart([line({ unitPrice: 0, lineTotal: 0 })]));

    const row = rows()[0];
    expect(row.querySelector('.cart-line__unit')!.textContent).toContain('Free');
    expect(row.querySelector('.cart-line__total')!.textContent).toContain('Free');
    expect(root().querySelector('.cart__total')!.textContent).toContain('Free');
    expect(text()).not.toContain('0.00');
  });

  it('still shows a real total when only some of the cart is free', async () => {
    await load(cart([line({ unitPrice: 0, lineTotal: 0 }), line({ eventId: SECOND_EVENT })]));

    // The control for the test above: "Free" must not swallow a cart that does cost something.
    expect(root().querySelector('.cart__total')!.textContent).toContain('300');
  });

  it('counts one ticket in the singular', async () => {
    await load(cart([line({ quantity: 1 })]));

    expect(text()).toContain('1 ticket');
    expect(text()).not.toContain('1 tickets');
    expect(rows()[0].querySelector('.stepper__value')!.getAttribute('aria-label')).toBe(
      '1 ticket for Autumn Live Session',
    );
  });

  it('counts more than one in the plural', async () => {
    await load(cart([line({ quantity: 3 })]));

    expect(text()).toContain('3 tickets');
    expect(rows()[0].querySelector('.stepper__value')!.getAttribute('aria-label')).toBe(
      '3 tickets for Autumn Live Session',
    );
  });

  it('sets the new quantity on the wire when the plus is pressed', async () => {
    await load(cart([line({ quantity: 2 })]));

    steppers(rows()[0])[1].click();
    await fixture.whenStable();

    const request = http.expectOne({ method: 'PUT', url: `${CART_URL}/${FIRST_EVENT}` });
    expect(request.request.body).toEqual({ quantity: 3 });

    request.flush(cart([line({ quantity: 3, lineTotal: 450 })]));
    await fixture.whenStable();

    expect(text()).toContain('450');
  });

  it('will not step below one, and asks for nothing when it cannot', async () => {
    await load(cart([line({ quantity: 1 })]));

    const minus = steppers(rows()[0])[0];
    expect(minus.disabled).toBe(true);

    minus.click();
    await fixture.whenStable();

    // Zero is not a quantity the API accepts - removing is its own verb - so the stepper must
    // not send one. `expectNone` is the assertion that matters; the disabled flag above only
    // says the button looks unavailable.
    http.expectNone({ method: 'PUT', url: `${CART_URL}/${FIRST_EVENT}` });
  });

  it('will not step above the line maximum, and asks for nothing when it cannot', async () => {
    await load(cart([line({ quantity: 10 })]));

    const plus = steppers(rows()[0])[1];
    expect(plus.disabled).toBe(true);

    plus.click();
    await fixture.whenStable();

    http.expectNone({ method: 'PUT', url: `${CART_URL}/${FIRST_EVENT}` });
  });

  it('removes a line with DELETE and shows what came back', async () => {
    await load(cart([line(), line({ eventId: SECOND_EVENT, eventTitle: 'Winter Stand-up' })]));

    removeButton(rows()[0]).click();
    await fixture.whenStable();

    http
      .expectOne({ method: 'DELETE', url: `${CART_URL}/${FIRST_EVENT}` })
      .flush(cart([line({ eventId: SECOND_EVENT, eventTitle: 'Winter Stand-up' })]));
    await fixture.whenStable();

    expect(rows()).toHaveLength(1);
    expect(text()).not.toContain('Autumn Live Session');
  });

  it('marks a line whose event is no longer on sale, and leaves a published one alone', async () => {
    await load(
      cart([
        line({ eventStatus: 'RegistrationClosed' }),
        line({ eventId: SECOND_EVENT, eventTitle: 'Winter Stand-up', eventStatus: 'Published' }),
      ]),
    );

    // The published sibling is the control: without it, a selector matching every row would
    // pass this test while saying nothing about the status at all.
    expect(rows()[0].classList).toContain('cart-line--unbuyable');
    expect(rows()[1].classList).not.toContain('cart-line--unbuyable');
    expect(text()).toContain('This event is no longer on sale.');
  });

  it('keeps the rest of the cart usable while one line is in flight', async () => {
    await load(cart([line(), line({ eventId: SECOND_EVENT, eventTitle: 'Winter Stand-up' })]));

    steppers(rows()[0])[1].click();
    await fixture.whenStable();
    http.expectOne({ method: 'PUT', url: `${CART_URL}/${FIRST_EVENT}` });

    expect(removeButton(rows()[0]).disabled).toBe(true);
    expect(removeButton(rows()[1]).disabled).toBe(false);
  });

  it('says a change failed on the row it failed on', async () => {
    await load(cart([line(), line({ eventId: SECOND_EVENT, eventTitle: 'Winter Stand-up' })]));

    removeButton(rows()[0]).click();
    await fixture.whenStable();
    http
      .expectOne({ method: 'DELETE', url: `${CART_URL}/${FIRST_EVENT}` })
      .flush({ detail: 'nope' }, { status: 409, statusText: 'Conflict' });
    await fixture.whenStable();

    expect(rows()[0].querySelector('.cart-line__error')).not.toBeNull();
    expect(rows()[1].querySelector('.cart-line__error')).toBeNull();
  });

  it('says so when the cart itself cannot be loaded', async () => {
    http
      .expectOne({ method: 'GET', url: CART_URL })
      .flush('boom', { status: 500, statusText: 'Server Error' });
    await fixture.whenStable();

    expect(text()).toContain('Your cart could not be loaded.');
  });

  describe('the category on a line', () => {
    it('reads in the chosen language for a category the product ships', async () => {
      // #169. The line printed the stored name, so the same event read "Sinema" on the
      // discovery tile that led to it and "Cinema" once it was in the basket - ADR-0208's
      // exact failure, one click further along than #116 caught it.
      await load(cart([line()]));

      await TestBed.inject(TranslationService).setLanguage('tr');
      fixture.detectChanges();

      expect(text(), '"Concert" survived the switch to Turkish').not.toContain('Concert');
      expect(text()).toContain('Konser');
    });

    it('shows an Admin-added category exactly as it was typed', async () => {
      // The other half of ADR-0208, and why this delegates rather than translating everything:
      // a category somebody typed is data, in whatever language they chose.
      await load(cart([line({ categoryName: 'Sahaf Bulusmasi', categorySlug: null })]));

      await TestBed.inject(TranslationService).setLanguage('tr');
      fixture.detectChanges();

      expect(text()).toContain('Sahaf Bulusmasi');
    });
  });

  it('sends the cart on to the checkout screen', async () => {
    await load(cart([line()]));

    const checkout = root().querySelector('.cart__summary a.button')!;
    expect(checkout.getAttribute('href')).toBe('/checkout');
  });

  /**
   * The line is unbuyable, and the way on is still offered. The checkout screen names that
   * line and offers to remove it (ADR-0507); a button that will not press here would only
   * make the participant work out which of five lines is the problem for themselves.
   */
  it('still offers checkout when a line is no longer on sale', async () => {
    await load(cart([line({ eventStatus: 'RegistrationClosed' })]));

    expect(root().querySelector('.cart__summary a.button')).not.toBeNull();
  });
});
