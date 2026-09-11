import { HttpClient } from '@angular/common/http';
import { Injectable, inject } from '@angular/core';
import { Observable } from 'rxjs';
import { environment } from '../../../environments/environment';
import { CheckoutLineRequest, CheckoutRequest, CheckoutResult } from './checkout.models';

/**
 * The one call that turns an order into tickets.
 *
 * **No card number is a parameter here, and there is deliberately nowhere to put one**
 * (ADR-0020 §6). The card is decided in the browser by `payment.ts` and never travels; this
 * service carries the order and nothing else, so a PAN cannot reach a request, a log or the
 * audit trail through this file.
 */
@Injectable({ providedIn: 'root' })
export class CheckoutApiService {
  private readonly http = inject(HttpClient);

  /**
   * All or none: every line becomes tickets, or the whole order is refused and nothing is.
   *
   * `idempotencyKey`, when the caller has one, travels as the `Idempotency-Key` header rather
   * than the body - ADR-0313, `CheckoutPage` generates one per attempt and resends the same
   * value for every retry of it, so a resubmitted order answers with the first attempt's own
   * result instead of buying a second time.
   */
  place(lines: CheckoutLineRequest[], idempotencyKey?: string | null): Observable<CheckoutResult> {
    return this.http.post<CheckoutResult>(
      `${environment.apiBaseUrl}/api/checkout`,
      { lines } satisfies CheckoutRequest,
      idempotencyKey ? { headers: { 'Idempotency-Key': idempotencyKey } } : {},
    );
  }
}
