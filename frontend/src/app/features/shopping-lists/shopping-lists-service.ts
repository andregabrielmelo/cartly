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
  Ownership,
  CompleteShoppingListRequest,
  CompleteShoppingListResponse,
  CreateShoppingListRequest,
  ListStatus,
  ShoppingList,
  ShoppingListPage,
  UpdateItemRequest,
  UpdateShoppingListRequest,
} from './shopping-lists-model';

const BASE = `${API_BASE}/lists`;

/** An If-Match header for the list version the caller saw, so a stale change fails (412). */
function ifMatch(version: number | undefined): { headers?: HttpHeaders } {
  return version === undefined ? {} : { headers: new HttpHeaders({ 'If-Match': `"${version}"` }) };
}

/**
 * The shopping lists API. Every write returns the whole list, which callers use as the new
 * state. List metadata and lifecycle changes send the version they were made against.
 */
@Injectable({ providedIn: 'root' })
export class ShoppingListsService {
  private readonly http = inject(HttpClient);

  list(
    status: ListStatus,
    page: number,
    perPage: number,
    ownership: Ownership = 'all',
  ): Observable<ShoppingListPage> {
    return this.http.get<ShoppingListPage>(BASE, {
      params: { status, ownership, page, per_page: perPage },
    });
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

  complete(
    id: string,
    request: CompleteShoppingListRequest,
    version?: number,
  ): Observable<CompleteShoppingListResponse> {
    return this.http.post<CompleteShoppingListResponse>(
      `${BASE}/${id}/complete`,
      request,
      ifMatch(version),
    );
  }

  changeStatus(
    id: string,
    transition: 'reopen' | 'archive' | 'restore',
    version?: number,
  ): Observable<ShoppingList> {
    return this.http.post<ShoppingList>(`${BASE}/${id}/${transition}`, null, ifMatch(version));
  }

  duplicate(id: string): Observable<ShoppingList> {
    return this.http.post<ShoppingList>(`${BASE}/${id}/duplicate`, null);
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
    const action = checked ? 'check' : 'uncheck';
    return this.http.post<ShoppingList>(`${BASE}/${listId}/items/${itemId}/${action}`, null);
  }

  move(listId: string, itemId: string, afterItemId: string | null): Observable<ShoppingList> {
    return this.http.put<ShoppingList>(`${BASE}/${listId}/items/${itemId}/position`, {
      afterItemId,
    });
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

  changeRole(listId: string, userId: number, role: string): Observable<ShoppingList> {
    return this.http.put<ShoppingList>(`${BASE}/${listId}/members/${userId}`, { role });
  }

  removeMember(listId: string, userId: number): Observable<ShoppingList> {
    return this.http.delete<ShoppingList>(`${BASE}/${listId}/members/${userId}`);
  }

  leave(listId: string): Observable<void> {
    return this.http.post<void>(`${BASE}/${listId}/leave`, null);
  }

  // Invitations, by token: always in a POST body, never in a URL.

  previewInvitation(token: string): Observable<InvitationPreview> {
    return this.http.post<InvitationPreview>(`${API_BASE}/invitations/preview`, { token });
  }

  acceptInvitation(token: string): Observable<AcceptedInvitation> {
    return this.http.post<AcceptedInvitation>(`${API_BASE}/invitations/accept`, { token });
  }
}
