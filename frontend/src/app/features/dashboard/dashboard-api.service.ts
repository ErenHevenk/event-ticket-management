import { HttpClient, HttpErrorResponse } from '@angular/common/http';
import { Injectable, inject } from '@angular/core';
import { Observable, throwError } from 'rxjs';
import { catchError } from 'rxjs/operators';
import { environment } from '../../../environments/environment';
import { EventDashboardDistributions, EventDashboardMetrics } from '../check-in/check-in.models';

@Injectable({ providedIn: 'root' })
export class DashboardApiService {
  private readonly http = inject(HttpClient);

  load(eventId: string): Observable<EventDashboardMetrics> {
    return this.http
      .get<EventDashboardMetrics>(`${environment.apiBaseUrl}/api/events/${eventId}/dashboard`)
      .pipe(
        catchError((error: HttpErrorResponse) =>
          throwError(
            () =>
              (error.error as { detail?: string } | null)?.detail ??
              'The dashboard could not be loaded.',
          ),
        ),
      );
  }

  loadDistributions(eventId: string): Observable<EventDashboardDistributions> {
    return this.http
      .get<EventDashboardDistributions>(
        `${environment.apiBaseUrl}/api/events/${eventId}/dashboard/distributions`,
      )
      .pipe(
        catchError((error: HttpErrorResponse) =>
          throwError(
            () =>
              (error.error as { detail?: string } | null)?.detail ??
              'The distributions could not be loaded.',
          ),
        ),
      );
  }
}
