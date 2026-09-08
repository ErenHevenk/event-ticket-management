import { HttpClient } from '@angular/common/http';
import { Injectable, inject } from '@angular/core';
import { Observable } from 'rxjs';
import { environment } from '../../../environments/environment';
import { AddToCartRequest, Cart, SetCartQuantityRequest } from './cart.models';

/**
 * The caller's own cart. No method takes a user id: the server reads the caller from the
 * bearer token, so there is no shape of call here that could touch somebody else's cart.
 *
 * Every method answers with the whole cart rather than the line it changed, which is why they
 * all return `Observable<Cart>` and why the store can simply replace what it holds.
 */
@Injectable({ providedIn: 'root' })
export class CartApiService {
  private readonly http = inject(HttpClient);

  private readonly url = `${environment.apiBaseUrl}/api/cart`;

  mine(): Observable<Cart> {
    return this.http.get<Cart>(this.url);
  }

  add(eventId: string, quantity: number): Observable<Cart> {
    return this.http.post<Cart>(this.url, { eventId, quantity } satisfies AddToCartRequest);
  }

  /** Sets the line to exactly this quantity. Zero is not a removal - `remove` is its own verb. */
  setQuantity(eventId: string, quantity: number): Observable<Cart> {
    return this.http.put<Cart>(`${this.url}/${eventId}`, { quantity } satisfies SetCartQuantityRequest);
  }

  remove(eventId: string): Observable<Cart> {
    return this.http.delete<Cart>(`${this.url}/${eventId}`);
  }
}
