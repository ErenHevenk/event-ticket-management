import { HttpClient } from '@angular/common/http';
import { Injectable, inject } from '@angular/core';
import { Observable } from 'rxjs';
import { environment } from '../../../environments/environment';
import { TicketDetails, TicketListItem } from './ticket.models';

@Injectable({ providedIn: 'root' })
export class TicketApiService {
  private readonly http = inject(HttpClient);

  register(eventId: string): Observable<TicketDetails> {
    return this.http.post<TicketDetails>(
      `${environment.apiBaseUrl}/api/events/${eventId}/tickets`,
      {},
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
