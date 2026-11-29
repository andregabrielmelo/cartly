import {
  ChangeDetectionStrategy,
  Component,
  computed,
  inject,
  input,
  output,
  signal,
} from '@angular/core';
import { HttpErrorResponse } from '@angular/common/http';
import { rxResource } from '@angular/core/rxjs-interop';
import { NonNullableFormBuilder, ReactiveFormsModule, Validators } from '@angular/forms';
import {
  Invitation,
  MEMBER_ROLES,
  ShoppingList,
  ShoppingListPerson,
  invitationLink,
} from '../shopping-lists-model';
import { ShoppingListsService } from '../shopping-lists-service';

/**
 * The owner's sharing controls: who's on the list and their roles, inviting someone by email or
 * with a link, and the invitations still open. A new invitation's link is shown once, since
 * only its hash is kept.
 */
@Component({
  selector: 'app-share-panel',
  imports: [ReactiveFormsModule],
  changeDetection: ChangeDetectionStrategy.OnPush,
  templateUrl: './share-panel.html',
})
export class SharePanel {
  private readonly service = inject(ShoppingListsService);
  private readonly fb = inject(NonNullableFormBuilder);

  readonly list = input.required<ShoppingList>();
  /** The list after a member change, to show instead of the one passed in. */
  readonly changed = output<ShoppingList>();

  protected readonly roles = MEMBER_ROLES;
  protected readonly members = computed(() =>
    this.list().people.filter((person) => person.role !== 'Owner'),
  );

  protected readonly invitations = rxResource({
    params: () => ({ id: this.list().id }),
    stream: ({ params }) => this.service.invitations(params.id),
  });

  protected readonly link = signal<string | null>(null);
  protected readonly emailNote = signal<string | null>(null);
  protected readonly error = signal<string | null>(null);
  protected readonly copied = signal(false);

  protected readonly inviteForm = this.fb.group({
    email: ['', Validators.email],
    role: ['Editor'],
    maxUses: [1, [Validators.min(1), Validators.max(20)]],
  });

  invite(): void {
    if (this.inviteForm.invalid) {
      this.inviteForm.markAllAsTouched();
      return;
    }
    const { email, role, maxUses } = this.inviteForm.getRawValue();
    const byEmail = email.trim() !== '';
    this.error.set(null);
    this.copied.set(false);
    this.service
      .invite(this.list().id, {
        role,
        email: byEmail ? email.trim() : null,
        maxUses: byEmail ? null : maxUses,
      })
      .subscribe({
        next: (created) => {
          this.link.set(invitationLink(created.token));
          this.emailNote.set(
            !byEmail
              ? null
              : created.emailSent
                ? `We emailed the invitation to ${email.trim()}.`
                : "We couldn't send the email. Share this link with them instead.",
          );
          this.inviteForm.controls.email.reset('');
          this.invitations.reload();
        },
        error: (error: HttpErrorResponse) => this.failed(error),
      });
  }

  async copyLink(): Promise<void> {
    const link = this.link();
    if (link) {
      await navigator.clipboard?.writeText(link);
      this.copied.set(true);
    }
  }

  revoke(invitation: Invitation): void {
    this.service.revokeInvitation(this.list().id, invitation.id).subscribe({
      next: () => this.invitations.reload(),
      error: (error: HttpErrorResponse) => this.failed(error),
    });
  }

  changeRole(person: ShoppingListPerson, role: string): void {
    this.service.changeRole(this.list().id, person.userId, role).subscribe({
      next: (list) => this.changed.emit(list),
      error: (error: HttpErrorResponse) => this.failed(error),
    });
  }

  remove(person: ShoppingListPerson): void {
    this.service.removeMember(this.list().id, person.userId).subscribe({
      next: (list) => this.changed.emit(list),
      error: (error: HttpErrorResponse) => this.failed(error),
    });
  }

  describe(invitation: Invitation): string {
    const who = invitation.inviteeEmail ?? `Link, used ${invitation.uses} of ${invitation.maxUses}`;
    return `${who} · ${invitation.role} · until ${invitation.expiresAtUtc.slice(0, 10)}`;
  }

  private failed(error: HttpErrorResponse): void {
    this.error.set(
      error.status === 409 && typeof error.error?.detail === 'string'
        ? error.error.detail
        : error.status === 429
          ? 'Too many invitations. Try again in a minute.'
          : 'Something went wrong. Try again.',
    );
  }
}
