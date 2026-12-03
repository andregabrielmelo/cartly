import { Injectable, inject } from '@angular/core';
import { HttpClient, HttpHeaders } from '@angular/common/http';
import { Observable } from 'rxjs';
import { API_BASE } from '../../core/api/api-paths';
import {
  AcceptedInvitation,
  AddItemRequest,
  CreateInvitationRequest,
  CreatedInvitation,
  Invitation,
  InvitationPreview,
  CreateShoppingListRequest,
  ShoppingList,
  ShoppingListPage,
  UpdateItemRequest,
  UpdateShoppingListRequest,
} from './shopping-lists-model';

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

  list(page: number, perPage: number): Observable<ShoppingListPage> {
    return this.http.get<ShoppingListPage>(BASE, { params: { page, per_page: perPage } });
  }

  get(id: string): Observable<ShoppingList> {
    return this.http.get<ShoppingList>(`${BASE}/${id}`);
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

  // Invitations, by token: always in a POST body, never in a URL.

  previewInvitation(token: string): Observable<InvitationPreview> {
    return this.http.post<InvitationPreview>(`${API_BASE}/invitations/preview`, { token });
  }

  /** Joins the list the preview named: accepting an invitation creates your membership. */
  acceptInvitation(listId: string, token: string): Observable<AcceptedInvitation> {
    return this.http.post<AcceptedInvitation>(`${BASE}/${listId}/members`, {
      invitationToken: token,
    });
  }
}
