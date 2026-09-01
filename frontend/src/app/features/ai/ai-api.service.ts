import { HttpClient } from '@angular/common/http';
import { Injectable, inject } from '@angular/core';
import { Observable, of } from 'rxjs';
import { catchError } from 'rxjs/operators';
import { environment } from '../../../environments/environment';
import { AiAssistResponse, GenerateDescriptionRequest } from './ai.models';

/**
 * The two assist calls.
 *
 * The API answers 200 even when the assist failed, with the reason in the body. The
 * catchError here covers the layer below that - the network being down, or the API itself
 * being unreachable - so that a caller never has to handle an error path at all. Whatever
 * happens, it gets an AiAssistResponse.
 */
@Injectable({ providedIn: 'root' })
export class AiApiService {
  private readonly http = inject(HttpClient);

  private static readonly UNREACHABLE: AiAssistResponse = {
    success: false,
    text: null,
    failureReason: 'ProviderError',
  };

  generateEventDescription(body: GenerateDescriptionRequest): Observable<AiAssistResponse> {
    return this.http
      .post<AiAssistResponse>(`${environment.apiBaseUrl}/api/ai/event-description`, body)
      .pipe(catchError(() => of(AiApiService.UNREACHABLE)));
  }

  summarizeFeedbacks(eventId: string): Observable<AiAssistResponse> {
    return this.http
      .post<AiAssistResponse>(
        `${environment.apiBaseUrl}/api/ai/events/${eventId}/feedback-summary`,
        {},
      )
      .pipe(catchError(() => of(AiApiService.UNREACHABLE)));
  }
}
