import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { provideZonelessChangeDetection } from '@angular/core';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';
import { beforeEach, describe, expect, it } from 'vitest';
import { environment } from '../../../../environments/environment';
import { AddToCartButton } from './add-to-cart-button';

const CART_URL = `${environment.apiBaseUrl}/api/cart`;
const EVENT_ID = '0199a1b2-c3d4-7e5f-8a9b-0c1d2e3f4a5b';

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

    http = TestBed.inject(HttpTestingController);
    fixture = TestBed.createComponent(AddToCartButton);
    fixture.componentRef.setInput('eventId', EVENT_ID);
    await fixture.whenStable();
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
   */
  it('shows what the server said when it refuses', async () => {
    await press(addButton());
    http.expectOne({ method: 'POST', url: CART_URL }).flush(
      { detail: 'Registration for this event is not open.' },
      { status: 409, statusText: 'Conflict' },
    );
    await fixture.whenStable();

    expect(text()).toContain('Registration for this event is not open.');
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
});
