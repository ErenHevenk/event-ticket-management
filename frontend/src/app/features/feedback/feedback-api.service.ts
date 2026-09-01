import { HttpClient, HttpParams } from '@angular/common/http';
import { Injectable, inject } from '@angular/core';
import { Observable } from 'rxjs';
import { environment } from '../../../environments/environment';
import {
  Feedback,
  FeedbackSummaryStats,
  PagedResult,
  SubmitFeedbackRequest,
} from './feedback.models';

@Injectable({ providedIn: 'root' })
export class FeedbackApiService {
  private readonly http = inject(HttpClient);

  private url(eventId: string, suffix = ''): string {
    return `${environment.apiBaseUrl}/api/events/${eventId}/feedback${suffix}`;
  }

  submit(eventId: string, body: SubmitFeedbackRequest): Observable<Feedback> {
    return this.http.post<Feedback>(this.url(eventId), body);
  }

  list(eventId: string, page = 1, pageSize = 20): Observable<PagedResult<Feedback>> {
    const params = new HttpParams()
      .set('page', page)
      .set('pageSize', pageSize);

    return this.http.get<PagedResult<Feedback>>(this.url(eventId), { params });
  }

  summary(eventId: string): Observable<FeedbackSummaryStats> {
    return this.http.get<FeedbackSummaryStats>(this.url(eventId, '/summary'));
  }
}
