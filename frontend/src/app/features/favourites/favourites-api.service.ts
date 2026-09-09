import { HttpClient } from '@angular/common/http';
import { Injectable, inject } from '@angular/core';
import { Observable } from 'rxjs';
import { environment } from '../../../environments/environment';
import { Favourite } from './favourites.models';

/**
 * The caller's own favourites. No method takes a user id: the server reads the caller from
 * the bearer token, so there is no shape of call here that could touch somebody else's list.
 */
@Injectable({ providedIn: 'root' })
export class FavouritesApiService {
  private readonly http = inject(HttpClient);

  private readonly base = `${environment.apiBaseUrl}/api`;

  mine(): Observable<Favourite[]> {
    return this.http.get<Favourite[]>(`${this.base}/favourites/mine`);
  }

  add(eventId: string): Observable<Favourite[]> {
    return this.http.post<Favourite[]>(`${this.base}/events/${eventId}/favourite`, null);
  }

  remove(eventId: string): Observable<Favourite[]> {
    return this.http.delete<Favourite[]>(`${this.base}/events/${eventId}/favourite`);
  }
}
