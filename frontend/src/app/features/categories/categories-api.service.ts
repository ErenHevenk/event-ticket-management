import { HttpClient } from '@angular/common/http';
import { Injectable, inject } from '@angular/core';
import { Observable } from 'rxjs';
import { environment } from '../../../environments/environment';
import { Category, CategoryWriteRequest } from './categories.models';

@Injectable({ providedIn: 'root' })
export class CategoriesApiService {
  private readonly http = inject(HttpClient);

  /** The whole vocabulary, alphabetical. Not paged - it fills a dropdown and a filter bar. */
  list(): Observable<Category[]> {
    return this.http.get<Category[]>(`${environment.apiBaseUrl}/api/categories`);
  }

  /**
   * Admin only — enforced by the API, not by this. The management screen hides the form from
   * everybody else as a courtesy; the refusal that matters is the server's.
   */
  create(body: CategoryWriteRequest): Observable<Category> {
    return this.http.post<Category>(`${environment.apiBaseUrl}/api/categories`, body);
  }

  update(id: string, body: CategoryWriteRequest): Observable<Category> {
    return this.http.put<Category>(`${environment.apiBaseUrl}/api/categories/${id}`, body);
  }
}
