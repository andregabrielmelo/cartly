import { Injectable, inject } from '@angular/core';
import { HttpClient } from '@angular/common/http';
import type { Observable } from 'rxjs';
import { API_BASE } from '../../../core/constants/api-paths';
import type { AcceptedInvitation, InvitationPreview } from '../types/invitations-model';

/** Opening an invitation by its token, which always goes in a POST body, never in a URL. */
@Injectable({ providedIn: 'root' })
export class InvitationsService {
  private readonly http = inject(HttpClient);

  preview(token: string): Observable<InvitationPreview> {
    return this.http.post<InvitationPreview>(`${API_BASE}/invitations/preview`, { token });
  }

  /** Joins the list the preview named: accepting an invitation creates your membership. */
  accept(listId: string, token: string): Observable<AcceptedInvitation> {
    return this.http.post<AcceptedInvitation>(`${API_BASE}/shopping-lists/${listId}/members`, {
      invitationToken: token,
    });
  }
}
