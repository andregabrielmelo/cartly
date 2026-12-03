import {
  ChangeDetectionStrategy,
  Component,
  computed,
  inject,
  input,
  output,
  signal,
  viewChild,
} from '@angular/core';
import { HttpErrorResponse } from '@angular/common/http';
import { rxResource } from '@angular/core/rxjs-interop';
import { NonNullableFormBuilder, ReactiveFormsModule, Validators } from '@angular/forms';
import { NgIcon, provideIcons } from '@ng-icons/core';
import { lucideCopy, lucideUserMinus } from '@ng-icons/lucide';
import { toast } from '@spartan-ng/brain/sonner';
import { HlmAlertDialog, HlmAlertDialogImports } from '@spartan-ng/helm/alert-dialog';
import { HlmButton } from '@spartan-ng/helm/button';
import { HlmFieldImports } from '@spartan-ng/helm/field';
import { HlmInput } from '@spartan-ng/helm/input';
import {
  Invitation,
  ShoppingList,
  ShoppingListMember,
  personName,
  invitationLink,
} from '../shopping-lists-model';
import { ShoppingListsService } from '../shopping-lists-service';

/**
 * The owner's sharing controls, shown in the list page's Share dialog: who's on the list
 * (removing someone is confirmed first), inviting someone by email or with a link, and the
 * invitations still open. A new invitation's link is shown once, since only its hash is kept,
 * and never put in a toast.
 */
@Component({
  selector: 'app-share-panel',
  imports: [
    ReactiveFormsModule,
    NgIcon,
    HlmAlertDialogImports,
    HlmButton,
    HlmFieldImports,
    HlmInput,
  ],
  providers: [provideIcons({ lucideCopy, lucideUserMinus })],
  changeDetection: ChangeDetectionStrategy.OnPush,
  templateUrl: './share-panel.html',
})
export class SharePanel {
  private readonly service = inject(ShoppingListsService);
  private readonly fb = inject(NonNullableFormBuilder);

  readonly list = input.required<ShoppingList>();
  /** The list after a member change, to show instead of the one passed in. */
  readonly changed = output<ShoppingList>();

  protected readonly members = computed(() => this.list().members);

  protected readonly invitations = rxResource({
    params: () => ({ id: this.list().id }),
    stream: ({ params }) => this.service.invitations(params.id),
  });

  protected readonly link = signal<string | null>(null);
  protected readonly emailNote = signal<string | null>(null);
  protected readonly error = signal<string | null>(null);
  /** The member the remove confirmation is about. */
  protected readonly removing = signal<ShoppingListMember | null>(null);
  private readonly removeDialog = viewChild.required<HlmAlertDialog>('removeDialog');

  protected readonly inviteForm = this.fb.group({
    email: ['', Validators.email],
    maxUses: [1, [Validators.min(1), Validators.max(20)]],
  });

  invite(): void {
    if (this.inviteForm.invalid) {
      this.inviteForm.markAllAsTouched();
      return;
    }
    const { email, maxUses } = this.inviteForm.getRawValue();
    const byEmail = email.trim() !== '';
    this.error.set(null);
    this.service
      .invite(this.list().id, {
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
      toast.success('Copied the link');
    }
  }

  revoke(invitation: Invitation): void {
    this.service.revokeInvitation(this.list().id, invitation.id).subscribe({
      next: () => this.invitations.reload(),
      error: (error: HttpErrorResponse) => this.failed(error),
    });
  }

  confirmRemove(member: ShoppingListMember): void {
    this.removing.set(member);
    this.removeDialog().open();
  }

  remove(close: () => void): void {
    const member = this.removing();
    if (member === null) {
      return;
    }
    const name = this.name(member);
    this.service.removeMember(this.list().id, member.userId).subscribe({
      next: (list) => {
        close();
        this.changed.emit(list);
        toast.success(`Removed ${name}`);
      },
      error: (error: HttpErrorResponse) => {
        close();
        this.failed(error);
      },
    });
  }

  protected name(member: ShoppingListMember): string {
    return personName(this.list(), member.userId);
  }

  describe(invitation: Invitation): string {
    const who = invitation.inviteeEmail ?? `Link, used ${invitation.uses} of ${invitation.maxUses}`;
    return `${who} · until ${invitation.expiresAtUtc.slice(0, 10)}`;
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
