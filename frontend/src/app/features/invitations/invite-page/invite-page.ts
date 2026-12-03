import { ChangeDetectionStrategy, Component, OnInit, inject, signal } from '@angular/core';
import { HttpErrorResponse } from '@angular/common/http';
import { Router, RouterLink } from '@angular/router';
import { AuthService } from '../../../core/auth/auth-service';
import { InvitationPreview } from '../../shopping-lists/shopping-lists-model';
import { ShoppingListsService } from '../../shopping-lists/shopping-lists-service';
import { HlmButton } from '@spartan-ng/helm/button';
import { HlmCardImports } from '@spartan-ng/helm/card';

/** Where the token waits while its holder signs in: this tab only, and cleared once used. */
export const INVITE_TOKEN_KEY = 'cartly.invite-token';

function readStoredToken(): string | null {
  try {
    return sessionStorage.getItem(INVITE_TOKEN_KEY);
  } catch {
    return null;
  }
}

function storeToken(token: string | null): void {
  try {
    if (token === null) {
      sessionStorage.removeItem(INVITE_TOKEN_KEY);
    } else {
      sessionStorage.setItem(INVITE_TOKEN_KEY, token);
    }
  } catch {
    // Storage can be off (private windows); the token is then only good for this page view.
  }
}

/**
 * Opens a list invitation from its link, `/invite#t={token}`. The token comes in the fragment,
 * which browsers never send to a server; it's moved to sessionStorage and taken out of the
 * address at once. Someone signed out goes through sign-in and comes back here. The invitation
 * is previewed, and joined only when they choose to (a POST, never on page load).
 */
@Component({
  selector: 'app-invite-page',
  imports: [RouterLink, HlmButton, HlmCardImports],
  changeDetection: ChangeDetectionStrategy.OnPush,
  templateUrl: './invite-page.html',
})
export class InvitePage implements OnInit {
  private readonly auth = inject(AuthService);
  private readonly service = inject(ShoppingListsService);
  private readonly router = inject(Router);

  protected readonly preview = signal<InvitationPreview | null>(null);
  protected readonly error = signal<string | null>(null);
  protected readonly busy = signal(false);
  private token: string | null = null;

  ngOnInit(): void {
    const fromLink = new URLSearchParams(window.location.hash.slice(1)).get('t');
    if (fromLink) {
      storeToken(fromLink);
      history.replaceState(history.state, '', window.location.pathname);
    }
    this.token = fromLink ?? readStoredToken();
    if (!this.token) {
      this.error.set('This invitation link is incomplete. Ask for a new one.');
      return;
    }
    this.auth.ensureSession().subscribe((signedIn) => {
      if (!signedIn) {
        this.router.navigate(['/auth/login'], { queryParams: { returnUrl: '/invite' } });
        return;
      }
      this.service.previewInvitation(this.token!).subscribe({
        next: (preview) => this.preview.set(preview),
        error: (error: HttpErrorResponse) => this.failed(error),
      });
    });
  }

  accept(): void {
    const preview = this.preview();
    if (!this.token || !preview) {
      return;
    }
    this.busy.set(true);
    this.service.acceptInvitation(preview.listId, this.token).subscribe({
      next: (accepted) => {
        storeToken(null);
        this.router.navigate(['/lists', accepted.listId]);
      },
      error: (error: HttpErrorResponse) => {
        this.busy.set(false);
        this.failed(error);
      },
    });
  }

  decline(): void {
    storeToken(null);
    this.router.navigate(['/lists']);
  }

  private failed(error: HttpErrorResponse): void {
    // Someone else joined at the same moment (a lost race): the invitation may still work, so
    // keep it and let the visitor try again.
    if (error.status === 409) {
      this.error.set('Someone used this invitation at the same time. Try again.');
      return;
    }
    if (error.status !== 429) {
      storeToken(null);
    }
    this.preview.set(null);
    this.error.set(
      error.status === 403 && typeof error.error?.detail === 'string'
        ? error.error.detail
        : error.status === 429
          ? 'Too many attempts. Try again in a minute.'
          : 'This invitation is not valid any more. Ask for a new one.',
    );
  }
}
