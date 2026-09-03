import { HttpClient, HttpErrorResponse } from '@angular/common/http';
import { Injectable, inject } from '@angular/core';
import { Observable, catchError, from, map, switchMap, throwError } from 'rxjs';
import { environment } from '../../../environments/environment';

export interface AttendeeExport {
  blob: Blob;
  fileName: string;
}

const DEFAULT_FILE_NAME = 'attendees.csv';
const GENERIC_ERROR = 'The attendee list could not be exported.';

@Injectable({ providedIn: 'root' })
export class AttendeeExportApiService {
  private readonly http = inject(HttpClient);

  export(eventId: string): Observable<AttendeeExport> {
    return this.http
      .get(`${environment.apiBaseUrl}/api/events/${eventId}/attendees/export`, {
        responseType: 'blob',
        observe: 'response',
      })
      .pipe(
        map((response) => ({
          blob: response.body as Blob,
          fileName: parseFileName(response.headers.get('Content-Disposition')),
        })),
        catchError((error: HttpErrorResponse) => {
          // With responseType: 'blob', a non-2xx body still arrives as a Blob - even though the
          // server wrote application/problem+json - so the usual `error.error.detail` read
          // never sees the JSON. Read the blob's text and parse it by hand instead.
          if (error.error instanceof Blob) {
            return from(error.error.text()).pipe(
              switchMap((text) => throwError(() => detailFrom(text))),
            );
          }

          return throwError(() => GENERIC_ERROR);
        }),
      );
  }
}

/** `attachment; filename="attendees-foo.csv"` -> `attendees-foo.csv`. Falls back if absent or unparsable. */
export function parseFileName(header: string | null): string {
  const match = header ? /filename="?([^";]+)"?/.exec(header) : null;

  return match?.[1] ?? DEFAULT_FILE_NAME;
}

function detailFrom(blobText: string): string {
  try {
    const parsed = JSON.parse(blobText) as { detail?: string };

    return parsed.detail ?? GENERIC_ERROR;
  } catch {
    return GENERIC_ERROR;
  }
}
