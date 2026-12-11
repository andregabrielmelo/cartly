import { Injectable, inject } from '@angular/core';
import { HttpClient, HttpHeaders } from '@angular/common/http';
import type { Observable } from 'rxjs';
import { API_BASE } from '../../../core/constants/api-paths';
import type {
  AddItemRequest,
  CreateInvitationRequest,
  CreatedInvitation,
  Invitation,
  CreateShoppingListRequest,
  ShoppingList,
  ShoppingListPage,
  UpdateItemRequest,
  UpdateShoppingListRequest,
} from '../types/shopping-lists-model';
import { type TableQuery, toQueryParams } from '../../../shared/components/data-table/table-query';

const BASE = `${API_BASE}/shopping-lists`;

/** An If-Match header for the list version the caller saw, so a stale change fails (412). */
function ifMatch(version: number | undefined): { headers?: HttpHeaders } {
  return version === undefined ? {} : { headers: new HttpHeaders({ 'If-Match': `"${version}"` }) };
}

/**
 * The shopping lists API. Every write returns the whole list, which callers use as the new
 * state. List changes and deletes send the version they were made against.
 */
@Injectable({ providedIn: 'root' })
export class ShoppingListsService {
  private readonly http = inject(HttpClient);

  /** One page of the collection, sorted and searched by the API. */
  list(query: TableQuery): Observable<ShoppingListPage> {
    return this.http.get<ShoppingListPage>(BASE, { params: toQueryParams(query) });
  }

  /**
   * The list, with its owner's and members' names: the API leaves them out unless asked
   * (`expand`), and the detail page and the share dialog show them.
   */
  get(id: string): Observable<ShoppingList> {
    return this.http.get<ShoppingList>(`${BASE}/${id}`, {
      params: { expand: 'owner,members' },
    });
  }

  create(request: CreateShoppingListRequest): Observable<ShoppingList> {
    return this.http.post<ShoppingList>(BASE, request);
  }

  update(
    id: string,
    request: UpdateShoppingListRequest,
    version?: number,
  ): Observable<ShoppingList> {
    return this.http.patch<ShoppingList>(`${BASE}/${id}`, request, ifMatch(version));
  }

  delete(id: string, version?: number): Observable<void> {
    return this.http.delete<void>(`${BASE}/${id}`, ifMatch(version));
  }

  addItem(listId: string, request: AddItemRequest): Observable<ShoppingList> {
    return this.http.post<ShoppingList>(`${BASE}/${listId}/items`, request);
  }

  updateItem(listId: string, itemId: string, request: UpdateItemRequest): Observable<ShoppingList> {
    return this.http.patch<ShoppingList>(`${BASE}/${listId}/items/${itemId}`, request);
  }

  removeItem(listId: string, itemId: string): Observable<ShoppingList> {
    return this.http.delete<ShoppingList>(`${BASE}/${listId}/items/${itemId}`);
  }

  setChecked(listId: string, itemId: string, checked: boolean): Observable<ShoppingList> {
    return this.updateItem(listId, itemId, { checked });
  }

  // Sharing (owner only, except leave)

  invitations(listId: string): Observable<Invitation[]> {
    return this.http.get<Invitation[]>(`${BASE}/${listId}/invitations`);
  }

  invite(listId: string, request: CreateInvitationRequest): Observable<CreatedInvitation> {
    return this.http.post<CreatedInvitation>(`${BASE}/${listId}/invitations`, request);
  }

  revokeInvitation(listId: string, invitationId: string): Observable<void> {
    return this.http.delete<void>(`${BASE}/${listId}/invitations/${invitationId}`);
  }

  removeMember(listId: string, userId: number): Observable<ShoppingList> {
    return this.http.delete<ShoppingList>(`${BASE}/${listId}/members/${userId}`);
  }

  leave(listId: string): Observable<void> {
    return this.http.delete<void>(`${BASE}/${listId}/members/me`);
  }
}
