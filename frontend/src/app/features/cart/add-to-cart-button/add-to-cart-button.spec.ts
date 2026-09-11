import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { provideZonelessChangeDetection } from '@angular/core';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';
import { afterEach, beforeEach, describe, expect, it } from 'vitest';
import { environment } from '../../../../environments/environment';
import { AuthService } from '../../../core/auth/auth.service';
import { TranslationService } from '../../../core/i18n/translation.service';
import { AddToCartButton } from './add-to-cart-button';

const CART_URL = `${environment.apiBaseUrl}/api/cart`;
const EVENT_ID = '0199a1b2-c3d4-7e5f-8a9b-0c1d2e3f4a5b';

/** A token good enough for AuthService, which reads the claims without verifying them. */
function signInAsParticipant(): void {
  TestBed.inject(AuthService).setAccessToken(
    'header.' +
      btoa(
        JSON.stringify({
          sub: '0199a1b2-c3d4-7e5f-8a9b-000000000001',
          name: 'Pat Participant',
          email: 'pat@eventticket.local',
          role: 'Participant',
          exp: Math.floor(Date.now() / 1000) + 3600,
        }),
      ) +
      '.signature',
  );
}

describe('AddToCartButton', () => {
  let fixture: ComponentFixture<AddToCartButton>;
  let http: HttpTestingController;

  const text = () => fixture.nativeElement.textContent ?? '';

  /** Scoped to the component's own root so nothing the harness renders can be mistaken for it. */
  const root = (): HTMLElement => fixture.nativeElement.querySelector('.add-to-cart');
  const steppers = (): HTMLButtonElement[] => Array.from(root().querySelectorAll('button.stepper'));
  const minus = () => steppers()[0];
  const plus = () => steppers()[1];
  const addButton = (): HTMLButtonElement => root().querySelector('button.button')!;
  const signInLink = (): HTMLAnchorElement | null => root().querySelector('a.button');

  async function press(button: HTMLButtonElement): Promise<void> {
    button.click();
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

    // Every test below exercises the signed-in controls; the signed-out case has its own
    // describe block further down. Without this, a signed-out visitor would see the "sign in
    // to buy" link instead and every button lookup here would come back null.
    signInAsParticipant();

    http = TestBed.inject(HttpTestingController);

    // The choice is persisted and `setLanguage` is asynchronous since #183, so a spec that
    // switches would otherwise decide what the next one reads.
    await TestBed.inject(TranslationService).setLanguage('en');

    fixture = TestBed.createComponent(AddToCartButton);
    fixture.componentRef.setInput('eventId', EVENT_ID);
    await fixture.whenStable();
  });

  afterEach(() => {
    // setAccessToken persists to localStorage, which outlives this TestBed - without clearing
    // it, this file's signed-in setup would decide what the next file sees too.
    localStorage.clear();
  });

  it('asks for one ticket by default', async () => {
    await press(addButton());

    const request = http.expectOne({ method: 'POST', url: CART_URL });
    expect(request.request.body).toEqual({ eventId: EVENT_ID, quantity: 1 });
  });

  it('sends the quantity the stepper is showing', async () => {
    await press(plus());
    await press(plus());

    await press(addButton());

    const request = http.expectOne({ method: 'POST', url: CART_URL });
    expect(request.request.body).toEqual({ eventId: EVENT_ID, quantity: 3 });
  });

  it('will not step below one', async () => {
    expect(minus().disabled).toBe(true);

    await press(minus());
    await press(addButton());

    // The floor is one, not zero: a quantity of zero is not something the API accepts.
    const request = http.expectOne({ method: 'POST', url: CART_URL });
    expect(request.request.body).toEqual({ eventId: EVENT_ID, quantity: 1 });
  });

  it('will not step above ten', async () => {
    for (let i = 0; i < 12; i += 1) {
      await press(plus());
    }

    expect(plus().disabled).toBe(true);

    await press(addButton());

    const request = http.expectOne({ method: 'POST', url: CART_URL });
    expect(request.request.body).toEqual({ eventId: EVENT_ID, quantity: 10 });
  });

  it('confirms, and offers the cart, once the line is in', async () => {
    await press(addButton());
    http.expectOne({ method: 'POST', url: CART_URL }).flush({
      lines: [],
      totalQuantity: 1,
      totalPrice: 150,
    });
    await fixture.whenStable();

    expect(text()).toContain('Added to your cart.');
    expect(root().querySelector('a[href="/cart"]')).not.toBeNull();
  });

  /**
   * A 409 here is a real answer - the window closed, or the line would go over ten - and the
   * server's own sentence says more than one invented message for all of them would.
   *
   * This is now the **fall-through**: a refusal that carries no `errorCode`. Both of the ones
   * this endpoint actually gives carry one since #191, and the two tests after it are what
   * check they are read rather than printed.
   */
  it('shows what the server said when it refuses without a code', async () => {
    await press(addButton());
    http.expectOne({ method: 'POST', url: CART_URL }).flush(
      { detail: 'Something we have no key for.' },
      { status: 409, statusText: 'Conflict' },
    );
    await fixture.whenStable();

    expect(text()).toContain('Something we have no key for.');
  });

  /** ADR-0511's rate limiter, read the same way a coded 409 is - a translated message, not the
   * server's own body (a 429 carries none here regardless). */
  it('shows a rate-limited message on a 429, not the generic failure', async () => {
    await press(addButton());
    http
      .expectOne({ method: 'POST', url: CART_URL })
      .flush('Too Many Requests', { status: 429, statusText: 'Too Many Requests' });
    await fixture.whenStable();

    expect(text()).toContain('Too many attempts. Please wait a few minutes and try again.');
    expect(text()).not.toContain('That could not be added to your cart.');
  });

  it('reads a coded refusal in the reader\'s language instead of printing the English', async () => {
    await press(addButton());
    http.expectOne({ method: 'POST', url: CART_URL }).flush(
      {
        detail: 'Registration is not open for this event.',
        errorCode: 'REGISTRATION_NOT_OPEN',
        eventId: EVENT_ID,
      },
      { status: 409, statusText: 'Conflict' },
    );
    await fixture.whenStable();

    expect(text()).toContain('This event is no longer open for registration.');
    // The half that matters: the server's own sentence is *not* what the participant reads.
    // Without it this passes on the version that prints `detail`, since both are English.
    expect(text()).not.toContain('Registration is not open for this event.');
  });

  it('says the coded refusal in Turkish on a Turkish page', async () => {
    await TestBed.inject(TranslationService).setLanguage('tr');
    await press(addButton());
    http.expectOne({ method: 'POST', url: CART_URL }).flush(
      { detail: 'Registration is not open for this event.', errorCode: 'REGISTRATION_NOT_OPEN' },
      { status: 409, statusText: 'Conflict' },
    );
    await fixture.whenStable();

    // #83's family: one English sentence in the middle of a translated page is the whole bug
    // this closes, and only a non-English assertion can tell the two versions apart.
    expect(text()).toContain('Bu etkinlik artık kayıda açık değil.');
  });

  it('keeps the numbers when the line would go over the maximum', async () => {
    await press(addButton());
    http.expectOne({ method: 'POST', url: CART_URL }).flush(
      {
        // Deliberately *not* the sentence the server really sends. If it were, this test could
        // not tell "read the code and the numbers" apart from "print detail" - the two would
        // produce the same string and the assertion would pass either way.
        detail: 'The server would say this, and this screen must not.',
        errorCode: 'CART_LINE_QUANTITY_EXCEEDED',
        cartLineQuantity: 9,
      },
      { status: 409, statusText: 'Conflict' },
    );
    await fixture.whenStable();

    // The translated wording says as much as the English one did, which is why the held
    // quantity travels on the refusal rather than being left out of it.
    expect(text()).toContain('A cart line holds at most 10 tickets, and this one already holds 9.');
    expect(text()).not.toContain('The server would say this');
  });

  it('falls back to its own wording when the refusal carries no detail', async () => {
    await press(addButton());
    http
      .expectOne({ method: 'POST', url: CART_URL })
      .flush('boom', { status: 500, statusText: 'Server Error' });
    await fixture.whenStable();

    expect(text()).toContain('That could not be added to your cart.');
  });

  it('does not send a second time while the first is still in flight', async () => {
    await press(addButton());
    http.expectOne({ method: 'POST', url: CART_URL });

    expect(addButton().disabled).toBe(true);

    await press(addButton());

    // The open request is the only one. A second POST here would add the line twice for one
    // impatient double-click.
    http.expectNone({ method: 'POST', url: CART_URL });
  });

  /**
   * #160's last row: a signed-out visitor had nothing to press at all, so there was nothing
   * that could send them to sign-in and back. `signInAsParticipant` in the outer `beforeEach`
   * is undone here on purpose - this is the one place in the file that wants the visitor
   * signed out.
   */
  describe('signed out', () => {
    beforeEach(async () => {
      localStorage.clear();
      TestBed.inject(AuthService).setAccessToken(null);
      fixture = TestBed.createComponent(AddToCartButton);
      fixture.componentRef.setInput('eventId', EVENT_ID);
      await fixture.whenStable();
    });

    it('offers a sign-in link instead of the usual controls', () => {
      expect(steppers()).toHaveLength(0);
      expect(root().querySelector('button.button')).toBeNull();
      expect(signInLink()).not.toBeNull();
      expect(text()).toContain('Sign in to buy');
    });

    it('sends nothing to the API - there is nothing to click that would', () => {
      http.expectNone({ method: 'POST', url: CART_URL });
    });

    it('carries a returnUrl back to this exact event', () => {
      const link = signInLink()!;

      expect(link.getAttribute('href')).toBe(`/sign-in?returnUrl=%2Fevents%2F${EVENT_ID}`);
    });
  });
});
