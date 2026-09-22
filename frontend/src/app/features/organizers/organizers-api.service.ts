import { HttpClient, HttpParams } from '@angular/common/http';
import { Injectable, inject } from '@angular/core';
import { Observable } from 'rxjs';
import { environment } from '../../../environments/environment';
import { PagedResult } from '../../core/api/paged-result';
import { OrganizerListItem } from './organizers.models';

@Injectable({ providedIn: 'root' })
export class OrganizersApiService {
  private readonly http = inject(HttpClient);
  private readonly base = `${environment.apiBaseUrl}/api/organizers`;

  /** Every Organizer account. Omit `isApproved` to see everybody, pending first. */
  list(page = 1, pageSize = 20, isApproved?: boolean): Observable<PagedResult<OrganizerListItem>> {
    let params = new HttpParams().set('page', page).set('pageSize', pageSize);
    if (isApproved !== undefined) {
      params = params.set('isApproved', isApproved);
    }

    return this.http.get<PagedResult<OrganizerListItem>>(this.base, { params });
  }

  approve(id: string): Observable<OrganizerListItem> {
    return this.http.post<OrganizerListItem>(`${this.base}/${id}/approve`, {});
  }
}
