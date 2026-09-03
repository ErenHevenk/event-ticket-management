import { HttpClient } from '@angular/common/http';
import { Injectable, inject } from '@angular/core';
import { Observable } from 'rxjs';
import { environment } from '../../../environments/environment';
import { WaitlistEntry } from './waitlist.models';

@Injectable({ providedIn: 'root' })
export class WaitlistApiService {
  private readonly http = inject(HttpClient);

  join(eventId: string): Observable<WaitlistEntry> {
    return this.http.post<WaitlistEntry>(
      `${environment.apiBaseUrl}/api/events/${eventId}/waitlist`,
      {},
    );
  }

  mine(): Observable<WaitlistEntry[]> {
    return this.http.get<WaitlistEntry[]>(`${environment.apiBaseUrl}/api/waitlist/mine`);
  }

  leave(eventId: string): Observable<void> {
    return this.http.delete<void>(`${environment.apiBaseUrl}/api/events/${eventId}/waitlist`);
  }
}
