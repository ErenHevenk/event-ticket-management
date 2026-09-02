import { HttpClient, HttpParams } from '@angular/common/http';
import { Injectable, inject } from '@angular/core';
import { Observable } from 'rxjs';
import { PagedResult } from '../../core/api/paged-result';
import { environment } from '../../../environments/environment';
import { Venue } from './venues.models';

@Injectable({ providedIn: 'root' })
export class VenuesApiService {
  private readonly http = inject(HttpClient);

  /**
   * The venue list. The page size is deliberately generous: this fills a selector, and an
   * organizer choosing a room should not have to page through it.
   */
  list(search: string | null = null, pageSize = 100): Observable<PagedResult<Venue>> {
    let params = new HttpParams().set('page', 1).set('pageSize', pageSize);

    if (search) {
      params = params.set('search', search);
    }

    return this.http.get<PagedResult<Venue>>(`${environment.apiBaseUrl}/api/venues`, { params });
  }
}
