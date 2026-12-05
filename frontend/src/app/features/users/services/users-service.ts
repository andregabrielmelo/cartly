import { Injectable, inject } from '@angular/core';
import { HttpClient } from '@angular/common/http';
import type { Observable } from 'rxjs';
import type { UserPage } from '../types/users-model';
import { API_BASE } from '../../../core/constants/api-paths';
import { type TableQuery, toQueryParams } from '../../../shared/components/data-table/table-query';

const BASE = `${API_BASE}/users`;

/** The users API (reached through the dev server proxy, see API_BASE). */
@Injectable({ providedIn: 'root' })
export class UsersService {
  private readonly http = inject(HttpClient);

  /** One page of the collection, sorted and searched by the API. */
  list(query: TableQuery): Observable<UserPage> {
    return this.http.get<UserPage>(BASE, { params: toQueryParams(query) });
  }

  delete(id: number): Observable<void> {
    return this.http.delete<void>(`${BASE}/${id}`);
  }
}
