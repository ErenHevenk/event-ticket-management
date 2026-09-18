import { HttpClient, HttpParams } from '@angular/common/http';
import { Injectable, inject } from '@angular/core';
import { Observable } from 'rxjs';
import { City } from '../cities/cities.models';
import { PagedResult } from '../../core/api/paged-result';
import { environment } from '../../../environments/environment';
import {
  EventDetail,
  EventListItem,
  EventStatus,
  EventWriteRequest,
  PublicEventFilters,
  TrendingEvent,
} from './events.models';

/**
 * Every call the event screens make. One place, so a screen never builds a URL and the
 * query parameter names live next to the contract they came from.
 */
@Injectable({ providedIn: 'root' })
export class EventsApiService {
  private readonly http = inject(HttpClient);

  private readonly base = `${environment.apiBaseUrl}/api/events`;

  /**
   * The provinces something is actually on in, for the list's city filter.
   *
   * Not the venue list, which is what this used to be built from: that is the admin's
   * catalogue, it holds rooms nothing is booked in, and reading it needs an account - so the
   * filter came out empty for anybody signed out (#177).
   */
  cities(): Observable<City[]> {
    return this.http.get<City[]>(`${this.base}/cities`);
  }

  /**
   * The most-favourited published events, most first - the carousel that appears on My
   * favourites and on the cart, both as social proof and as a nudge toward something the
   * caller has not already claimed for themselves.
   */
  trending(take = 12): Observable<TrendingEvent[]> {
    const params = new HttpParams().set('take', take);
    return this.http.get<TrendingEvent[]>(`${this.base}/trending`, { params });
  }

  /** The participant-facing list. Drafts are excluded by the API, not by this. */
  list(filters: PublicEventFilters = {}): Observable<PagedResult<EventListItem>> {
    let params = new HttpParams()
      .set('page', filters.page ?? 1)
      .set('pageSize', filters.pageSize ?? 12);

    if (filters.search) params = params.set('search', filters.search);
    if (filters.categoryId) params = params.set('categoryId', filters.categoryId);
    if (filters.venueId) params = params.set('venueId', filters.venueId);
    if (filters.city) params = params.set('city', filters.city);
    if (filters.status) params = params.set('status', filters.status);
    if (filters.startingFrom) params = params.set('startingFrom', filters.startingFrom);
    if (filters.startingBefore) params = params.set('startingBefore', filters.startingBefore);

    // Tested against null, not for truthiness: maxPrice=0 is 'free events only' and is the
    // bound somebody is most likely to ask for, so a falsy check would drop exactly the one
    // query the filter exists to answer.
    if (filters.minPrice != null) params = params.set('minPrice', filters.minPrice);
    if (filters.maxPrice != null) params = params.set('maxPrice', filters.maxPrice);

    if (filters.timeframe) params = params.set('timeframe', filters.timeframe);

    return this.http.get<PagedResult<EventListItem>>(this.base, { params });
  }

  /** The caller's own events, drafts included. An admin gets all of them. */
  mine(
    search: string | null = null,
    status: EventStatus | null = null,
    page = 1,
    pageSize = 12,
  ): Observable<PagedResult<EventListItem>> {
    let params = new HttpParams().set('page', page).set('pageSize', pageSize);

    if (search) params = params.set('search', search);
    if (status) params = params.set('status', status);

    return this.http.get<PagedResult<EventListItem>>(`${this.base}/mine`, { params });
  }

  /** One event. A draft answers 404 to anybody but its organizer and an admin. */
  byId(id: string): Observable<EventDetail> {
    return this.http.get<EventDetail>(`${this.base}/${id}`);
  }

  create(body: EventWriteRequest): Observable<EventDetail> {
    return this.http.post<EventDetail>(this.base, body);
  }

  update(id: string, body: EventWriteRequest): Observable<EventDetail> {
    return this.http.put<EventDetail>(`${this.base}/${id}`, body);
  }

  /** Sends a draft to an Admin, and claims its venue. Approving is the Admin's call. */
  submitForApproval(id: string): Observable<EventDetail> {
    return this.action(id, 'submit-for-approval');
  }

  /** Events waiting for a decision. Admin only. The detail shape, so the queue can decide. */
  pendingApproval(page = 1, pageSize = 12): Observable<PagedResult<EventDetail>> {
    const params = new HttpParams().set('page', page).set('pageSize', pageSize);

    return this.http.get<PagedResult<EventDetail>>(`${this.base}/pending-approval`, { params });
  }

  /** Lets a submitted event through. Admin only. No body: the route is the decision. */
  approve(id: string): Observable<EventDetail> {
    return this.action(id, 'approve');
  }

  /** Sends a submitted event back to Draft. The reason is what the organizer acts on. */
  reject(id: string, reason: string): Observable<EventDetail> {
    return this.http.post<EventDetail>(`${this.base}/${id}/reject`, { reason });
  }

  closeRegistration(id: string): Observable<EventDetail> {
    return this.action(id, 'close-registration');
  }

  complete(id: string): Observable<EventDetail> {
    return this.action(id, 'complete');
  }

  cancel(id: string): Observable<EventDetail> {
    return this.action(id, 'cancel');
  }

  /**
   * The events already standing in a venue over a window, so the form can warn about a
   * clash while it is being filled in. The API refuses the save either way; this only
   * means the organizer finds out before they press it.
   */
  venueSchedule(
    venueId: string,
    startingFrom: string,
    startingBefore: string,
  ): Observable<PagedResult<EventListItem>> {
    return this.list({ venueId, startingFrom, startingBefore, pageSize: 100 });
  }

  private action(id: string, suffix: string): Observable<EventDetail> {
    return this.http.post<EventDetail>(`${this.base}/${id}/${suffix}`, {});
  }
}
