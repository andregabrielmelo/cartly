import { Injectable, inject } from '@angular/core';
import { HttpClient } from '@angular/common/http';
import type { Observable } from 'rxjs';
import { API_BASE } from '../../../core/constants/api-paths';
import type { UpdateProfileRequest, UpdateProfileResponse } from '../types/profile-model';

/** The signed-in user's profile: saving it is a PUT of their own user. */
@Injectable({ providedIn: 'root' })
export class ProfileService {
  private readonly http = inject(HttpClient);

  update(userId: number, request: UpdateProfileRequest): Observable<UpdateProfileResponse> {
    return this.http.put<UpdateProfileResponse>(`${API_BASE}/users/${userId}`, request);
  }
}
