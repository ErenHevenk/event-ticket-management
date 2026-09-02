import { HttpClient, HttpErrorResponse } from '@angular/common/http';
import { Injectable, inject } from '@angular/core';
import { Observable, throwError } from 'rxjs';
import { catchError } from 'rxjs/operators';
import { environment } from '../../../environments/environment';
import { CheckInResult } from './check-in.models';

export interface CheckInProblem {
  status: number;
  detail: string;
  errorCode: string | null;
}

@Injectable({ providedIn: 'root' })
export class CheckInApiService {
  private readonly http = inject(HttpClient);

  admit(qrToken: string): Observable<CheckInResult> {
    return this.http
      .post<CheckInResult>(`${environment.apiBaseUrl}/api/check-ins`, { qrToken })
      .pipe(catchError((error: HttpErrorResponse) => throwError(() => readProblem(error))));
  }
}

function readProblem(error: HttpErrorResponse): CheckInProblem {
  const body = error.error as { detail?: string; errorCode?: string } | null;
  return {
    status: error.status,
    detail: body?.detail ?? 'The ticket could not be checked in.',
    errorCode: body?.errorCode ?? null,
  };
}
