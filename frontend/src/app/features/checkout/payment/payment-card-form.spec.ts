import { provideZonelessChangeDetection } from '@angular/core';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { beforeEach, describe, expect, it } from 'vitest';
import { TranslationService } from '../../../core/i18n/translation.service';
import { PaymentCardForm, PaymentResult } from './payment-card-form';

const APPROVED = '4242424242424242';
const DECLINED = '4000000000000002';

describe('PaymentCardForm', () => {
  let fixture: ComponentFixture<PaymentCardForm>;
  let http: HttpTestingController;

  // Scoped to the component's own root, because the app shell has a form and a submit button
  // of its own and a bare querySelector finds those first.
  const root = (): HTMLElement => fixture.nativeElement.querySelector('.payment-card');
  const field = (autocomplete: string): HTMLInputElement =>
    root().querySelector<HTMLInputElement>(`input[autocomplete="${autocomplete}"]`)!;
  const buttons = (): HTMLButtonElement[] => Array.from(root().querySelectorAll('button'));
  const buttonContaining = (text: string): HTMLButtonElement | undefined =>
    buttons().find((b) => b.textContent?.includes(text));
  const errors = (): string[] =>
    Array.from(root().querySelectorAll('.payment-card__error')).map(
      (node) => node.textContent?.trim() ?? '',
    );

  function type(autocomplete: string, value: string): void {
    const input = field(autocomplete);
    input.value = value;
    input.dispatchEvent(new Event('input'));
  }

  async function fillValidCard(number = APPROVED): Promise<void> {
    type('cc-number', number);
    type('cc-name', 'Pat Participant');
    type('cc-exp', '1230');
    type('cc-csc', '123');
    await fixture.whenStable();
  }

  async function submit(): Promise<void> {
    root().dispatchEvent(new Event('submit'));
    await fixture.whenStable();
  }

  beforeEach(async () => {
    TestBed.configureTestingModule({
      providers: [
        provideZonelessChangeDetection(),
        provideHttpClient(),
        provideHttpClientTesting(),
      ],
    });

    http = TestBed.inject(HttpTestingController);
    fixture = TestBed.createComponent(PaymentCardForm);
    fixture.componentRef.setInput('formattedTotal', '₺240.00');
    await fixture.whenStable();
  });

  it('says it is a simulation, before anything is typed', async () => {
    const notice = root().querySelector('.payment-card__simulation');

    expect(notice?.textContent).toContain('simulation');
  });

  it('groups the card number as it is typed', async () => {
    type('cc-number', '4242424242424242');
    await fixture.whenStable();

    expect(field('cc-number').value).toBe('4242 4242 4242 4242');
  });

  it('formats the expiry into MM/YY', async () => {
    type('cc-exp', '1230');
    await fixture.whenStable();

    expect(field('cc-exp').value).toBe('12/30');
  });

  it('keeps the CVV to digits, and to four of them', async () => {
    type('cc-csc', '12a3456');
    await fixture.whenStable();

    expect(field('cc-csc').value).toBe('1234');
  });

  it('shows nothing red until the first submit', async () => {
    type('cc-number', '1111');
    await fixture.whenStable();

    expect(errors()).toEqual([]);
  });

  it('refuses to pay with an invalid card, and says which field', async () => {
    const results: PaymentResult[] = [];
    fixture.componentInstance.paid.subscribe((value) => results.push(value));

    type('cc-number', '4242424242424243'); // one digit off
    type('cc-name', 'Pat Participant');
    type('cc-exp', '1230');
    type('cc-csc', '123');
    await fixture.whenStable();

    await submit();

    expect(results).toEqual([]);
    expect(errors().length).toBe(1);
    expect(errors()[0]).toContain('card number');
  });

  it('refuses an expiry that has passed', async () => {
    const results: PaymentResult[] = [];
    fixture.componentInstance.paid.subscribe((value) => results.push(value));

    type('cc-number', APPROVED);
    type('cc-name', 'Pat Participant');
    type('cc-exp', '0120');
    type('cc-csc', '123');
    await fixture.whenStable();

    await submit();

    expect(results).toEqual([]);
    expect(errors().some((message) => message.includes('expiry'))).toBe(true);
  });

  it('emits an approval and only the last four digits', async () => {
    const results: PaymentResult[] = [];
    fixture.componentInstance.paid.subscribe((value) => results.push(value));

    await fillValidCard();
    await submit();

    expect(results).toEqual([{ outcome: 'approved', maskedCardNumber: '•••• 4242' }]);
  });

  it('emits the outcome the test number names, not always an approval', async () => {
    const results: PaymentResult[] = [];
    fixture.componentInstance.paid.subscribe((value) => results.push(value));

    await fillValidCard(DECLINED);
    await submit();

    expect(results.map((r) => r.outcome)).toEqual(['declined']);
  });

  it('never sends the card anywhere', async () => {
    // The point of ADR-0020 6, asserted rather than assumed: this component has no API of its
    // own, so a PAN cannot be logged, stored or audited by it. If a request ever appears here,
    // the guarantee is gone whatever the request happens to contain.
    await fillValidCard();
    await submit();

    http.verify();
  });

  it('emits nothing but the outcome and the mask', async () => {
    const results: PaymentResult[] = [];
    fixture.componentInstance.paid.subscribe((value) => results.push(value));

    await fillValidCard();
    await submit();

    // Guards against somebody later adding the raw number "just for the receipt".
    expect(Object.keys(results[0]).sort()).toEqual(['maskedCardNumber', 'outcome']);
    expect(JSON.stringify(results)).not.toContain('4242424242424242');
  });

  it('fills itself from a test card, so a failure path is one click', async () => {
    const results: PaymentResult[] = [];
    fixture.componentInstance.paid.subscribe((value) => results.push(value));

    buttonContaining('test cards')!.click();
    await fixture.whenStable();

    buttonContaining(DECLINED)!.click();
    await fixture.whenStable();

    await submit();

    expect(results.map((r) => r.outcome)).toEqual(['declined']);
  });

  it('disables everything while the host is placing the order', async () => {
    fixture.componentRef.setInput('busy', true);
    await fixture.whenStable();

    expect(field('cc-number').disabled).toBe(true);
    expect(buttonContaining('Paying')?.disabled).toBe(true);
  });

  it('translates, rather than hard-coding English', async () => {
    await TestBed.inject(TranslationService).setLanguage('tr');
    await fixture.whenStable();

    expect(root().querySelector('.payment-card__heading')?.textContent).toContain('Ödeme');
    expect(root().querySelector('.payment-card__simulation')?.textContent).toContain('simülasyon');
  });

  it('translates the field errors too, not only the labels', async () => {
    // A visually complete translation still ships English in the places only shown on failure.
    await TestBed.inject(TranslationService).setLanguage('tr');
    type('cc-number', '4242424242424243');
    await fixture.whenStable();

    await submit();

    expect(errors()[0]).toContain('geçerli değil');
  });
});
