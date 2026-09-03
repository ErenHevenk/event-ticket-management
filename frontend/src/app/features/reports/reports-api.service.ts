import { HttpClient } from '@angular/common/http';
import { Injectable, inject } from '@angular/core';
import { Observable } from 'rxjs';
import { environment } from '../../../environments/environment';
import { OrganizerReport } from './reports.models';

@Injectable({ providedIn: 'root' })
export class ReportsApiService {
  private readonly http = inject(HttpClient);

  /** Totals across every event the caller runs. An admin gets every event in the system. */
  report(): Observable<OrganizerReport> {
    return this.http.get<OrganizerReport>(`${environment.apiBaseUrl}/api/organizer-reports`);
  }
}
