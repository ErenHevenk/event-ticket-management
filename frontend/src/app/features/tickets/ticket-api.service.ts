import { HttpClient } from '@angular/common/http';
import { Injectable, inject } from '@angular/core';
import { Observable } from 'rxjs';
import { environment } from '../../../environments/environment';
import { AttendeeInput, TicketDetails, TicketListItem } from './ticket.models';

@Injectable({ providedIn: 'root' })
export class TicketApiService {
  private readonly http = inject(HttpClient);

  /**
   * One ticket per attendee, all or none (ADR-0300/ADR-0306) - an empty or omitted list claims
   * a single, unattributed seat, which is what this endpoint did before attendee details existed
   * (docs/API_CONTRACTS.md).
   */
  register(eventId: string, attendees: AttendeeInput[] = []): Observable<TicketDetails[]> {
    return this.http.post<TicketDetails[]>(
      `${environment.apiBaseUrl}/api/events/${eventId}/tickets`,
      { attendees },
    );
  }

  mine(): Observable<TicketListItem[]> {
    return this.http.get<TicketListItem[]>(`${environment.apiBaseUrl}/api/tickets/mine`);
  }

  byId(id: string): Observable<TicketDetails> {
    return this.http.get<TicketDetails>(`${environment.apiBaseUrl}/api/tickets/${id}`);
  }

  cancel(id: string): Observable<void> {
    return this.http.post<void>(`${environment.apiBaseUrl}/api/tickets/${id}/cancel`, {});
  }
}
