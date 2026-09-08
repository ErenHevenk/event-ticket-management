import { HttpClient } from '@angular/common/http';
import { Injectable, inject } from '@angular/core';
import { Observable, shareReplay } from 'rxjs';
import { environment } from '../../../environments/environment';
import { City } from './cities.models';

/**
 * The 81 provinces. Read-only: they are reference data the product ships, and no screen adds
 * one (ADR-0210).
 *
 * The response is shared and replayed rather than re-fetched, because two screens want the
 * same 81 rows - the venue form and the event list's filter - and the list does not change
 * between them. One request per page load, not one per screen.
 */
@Injectable({ providedIn: 'root' })
export class CitiesApiService {
  private readonly http = inject(HttpClient);

  private readonly cities$ = this.http
    .get<City[]>(`${environment.apiBaseUrl}/api/cities`)
    .pipe(shareReplay({ bufferSize: 1, refCount: false }));

  list(): Observable<City[]> {
    return this.cities$;
  }
}
