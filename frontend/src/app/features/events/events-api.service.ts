import { HttpClient, HttpParams } from '@angular/common/http';
import { Injectable, inject } from '@angular/core';
import { Observable } from 'rxjs';
import { PagedResult } from '../../core/api/paged-result';
import { environment } from '../../../environments/environment';
import {
  EventDetail,
  EventListItem,
  EventStatus,
  EventWriteRequest,
  OrganizerReport,
  PublicEventFilters,
} from './events.models';

/**
 * Every call the event screens make. One place, so a screen never builds a URL and the
 * query parameter names live next to the contract they came from.
 */
@Injectable({ providedIn: 'root' })
export class EventsApiService {
  private readonly http = inject(HttpClient);

  private readonly base = `${environment.apiBaseUrl}/api/events`;

  /** The participant-facing list. Drafts are excluded by the API, not by this. */
  list(filters: PublicEventFilters = {}): Observable<PagedResult<EventListItem>> {
    let params = new HttpParams()
      .set('page', filters.page ?? 1)
      .set('pageSize', filters.pageSize ?? 12);

    if (filters.search) params = params.set('search', filters.search);
    if (filters.categoryId) params = params.set('categoryId', filters.categoryId);
    if (filters.venueId) params = params.set('venueId', filters.venueId);
    if (filters.status) params = params.set('status', filters.status);
    if (filters.startingFrom) params = params.set('startingFrom', filters.startingFrom);
    if (filters.startingBefore) params = params.set('startingBefore', filters.startingBefore);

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

  /**
   * The same events as `mine`, with what each one filled, admitted and scored, and the
   * totals for the whole filtered set - which is not the same set as the page in `items`.
   */
  report(
    search: string | null = null,
    status: EventStatus | null = null,
    page = 1,
    pageSize = 20,
  ): Observable<OrganizerReport> {
    let params = new HttpParams().set('page', page).set('pageSize', pageSize);

    if (search) params = params.set('search', search);
    if (status) params = params.set('status', status);

    return this.http.get<OrganizerReport>(`${this.base}/reports`, { params });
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

  publish(id: string): Observable<EventDetail> {
    return this.action(id, 'publish');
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
