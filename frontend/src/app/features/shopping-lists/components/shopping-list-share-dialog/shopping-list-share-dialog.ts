import {
  ChangeDetectionStrategy,
  Component,
  computed,
  inject,
  output,
  signal,
  viewChild,
} from '@angular/core';
import { HttpErrorResponse } from '@angular/common/http';
import { rxResource } from '@angular/core/rxjs-interop';
import { FormField, email, form, required, submit } from '@angular/forms/signals';
import { NgIcon, provideIcons } from '@ng-icons/core';
import { lucideCopy, lucideLink, lucideMail, lucideUserMinus } from '@ng-icons/lucide';
import { Permission } from '../../../../core/enums/permissions';
import { CurrentUserService } from '../../../../core/services/current-user-service';
import { toast } from '@spartan-ng/brain/sonner';
import type { HlmAlertDialog } from '@spartan-ng/helm/alert-dialog';
import { HlmAlertDialogImports } from '@spartan-ng/helm/alert-dialog';
import { HlmBadge } from '@spartan-ng/helm/badge';
import { HlmButton } from '@spartan-ng/helm/button';
import { HlmDialog, HlmDialogImports } from '@spartan-ng/helm/dialog';
import { HlmInput } from '@spartan-ng/helm/input';
import { HlmSelectImports } from '@spartan-ng/helm/select';
import { firstValueFrom } from 'rxjs';
import { problemMessage } from '../../../../core/types/problem';
import { FieldErrors } from '../../../../shared/components/field-errors/field-errors';
import { fieldErrorsFrom } from '../../../../shared/validators/server-errors';
import type {
  Invitation,
  ShoppingList,
  ShoppingListMember,
} from '../../types/shopping-lists-model';
import { invitationLink, personName, withKnownUsers } from '../../types/shopping-lists-model';
import { ShoppingListsService } from '../../services/shopping-lists-service';

/** How many people an invite link can let in (the API allows 1 to 20). */
export const LinkUses = [1, 5, 10, 20] as const;
/** How long an invite link lasts, in days (the API allows 1 to 30). */
export const LinkDays = [1, 7, 30] as const;

/**
 * The owner's Share dialog, for the list page and the lists page, after GitHub's collaborators
 * and Google Docs' sharing (`open(list)`; `changed` gives the list after a member change, with
 * the names it already knew):
 * - **Invite by email:** one address at a time; the invitation is emailed, and only that
 *   address's account can accept it. The API doesn't say whether the email went out, so its link
 *   is shown too, to copy in case it doesn't arrive.
 * - **People with access:** the owner, the members (removing one is confirmed first) and the
 *   pending email invitations, which can be cancelled.
 * - **Invite link:** a link anyone can join with, for up to a number of people until it
 *   expires. Only its hash is kept, so a new link is shown once to copy; open links can be
 *   revoked, and a lost one is replaced by creating another. Links never go in a toast.
 */
@Component({
  selector: 'app-shopping-list-share-dialog',
  imports: [
    HlmDialogImports,
    FormField,
    FieldErrors,
    NgIcon,
    HlmAlertDialogImports,
    HlmBadge,
    HlmButton,
    HlmInput,
    HlmSelectImports,
  ],
  providers: [provideIcons({ lucideCopy, lucideLink, lucideMail, lucideUserMinus })],
  changeDetection: ChangeDetectionStrategy.OnPush,
  templateUrl: './shopping-list-share-dialog.html',
})
export class ShoppingListShareDialog {
  private readonly service = inject(ShoppingListsService);
  private readonly currentUser = inject(CurrentUserService);

  private readonly dialog = viewChild.required(HlmDialog);

  /** The list being shared, set when the dialog opens. */
  protected readonly list = signal<ShoppingList | null>(null);
  /** The list after a member change, to show instead of the one passed in. */
  readonly changed = output<ShoppingList>();
  /** Someone was invited, which changed the list's version: the one passed in is stale. */
  readonly invited = output();

  open(list: ShoppingList): void {
    this.list.set(list);
    // The links shown once belong to the last list shared.
    this.emailed.set(null);
    this.newLink.set(null);
    this.dialog().open();
  }

  protected readonly members = computed(() => this.list()?.members ?? []);
  protected readonly ownerName = computed(() => this.list()?.owner?.name ?? 'You');

  /** The shared list's id: the invitations load again for another list, not after each change. */
  private readonly listId = computed(() => this.list()?.id);

  protected readonly invitations = rxResource({
    params: () => this.listId(),
    stream: ({ params: id }) => this.service.invitations(id),
  });
  private readonly openInvitations = computed(() =>
    this.invitations.hasValue() ? this.invitations.value() : [],
  );
  /** Email invitations not yet accepted. */
  protected readonly pendingEmails = computed(() =>
    this.openInvitations().filter((invitation) => invitation.inviteeEmail),
  );
  /** Invite links still usable. */
  protected readonly openLinks = computed(() =>
    this.openInvitations().filter((invitation) => !invitation.inviteeEmail),
  );

  /** Guests can't make Cartly send email, so they invite by link only (the API refuses too). */
  protected readonly canInviteByEmail = computed(() =>
    this.currentUser.hasPermission(Permission.InvitationsEmail),
  );

  protected readonly error = signal<string | null>(null);

  // Invite by email

  /** The invitation just emailed: its link, to copy if the email doesn't arrive (shown once). */
  protected readonly emailed = signal<{ id: string; address: string; link: string } | null>(null);

  protected readonly emailModel = signal({ email: '' });
  protected readonly emailForm = form(this.emailModel, (path) => {
    required(path.email, { message: 'Enter an email address.' });
    email(path.email, { message: 'Enter a valid email address.' });
  });

  inviteByEmail(event?: Event): Promise<boolean> {
    event?.preventDefault();
    return submit(this.emailForm, async () => {
      const address = this.emailModel().email.trim();
      this.error.set(null);
      this.emailed.set(null);
      try {
        const created = await firstValueFrom(
          this.service.invite(this.current().id, {
            email: address,
            maxUses: null,
            expiresInDays: null,
          }),
        );
        this.invited.emit();
        this.emailForm().reset({ email: '' });
        this.emailed.set({
          id: created.invitation.id,
          address,
          link: invitationLink(created.token),
        });
        toast.success(`Invited ${address}`);
        this.invitations.reload();
        return undefined;
      } catch (error) {
        if (!(error instanceof HttpErrorResponse)) {
          throw error;
        }
        const fieldErrors = fieldErrorsFrom(error, { email: this.emailForm.email });
        if (fieldErrors.length === 0) {
          this.failed(error);
        }
        return fieldErrors;
      }
    });
  }

  // Invite link

  protected readonly linkUses = LinkUses;
  protected readonly linkDays = LinkDays;
  protected readonly maxUses = signal<number>(5);
  protected readonly expiresInDays = signal<number>(7);
  /** An option's text, also shown by the closed select: "1 person", "5 people". */
  protected readonly peopleText = (count: number) => (count === 1 ? '1 person' : `${count} people`);
  /** An option's text, also shown by the closed select: "1 day", "7 days". */
  protected readonly daysText = (count: number) => (count === 1 ? '1 day' : `${count} days`);
  /** What the link will do, before it's created: "The link lets up to 5 people join until 12/8/2026." */
  protected readonly linkSummary = computed(() => {
    const until = new Date(Date.now() + this.expiresInDays() * 24 * 60 * 60 * 1000);
    const who = this.maxUses() === 1 ? '1 person' : `up to ${this.maxUses()} people`;
    return `The link lets ${who} join until ${until.toLocaleDateString()}.`;
  });
  /** The link just created, to copy now (shown once). */
  protected readonly newLink = signal<string | null>(null);
  protected readonly creatingLink = signal(false);

  createLink(): void {
    this.error.set(null);
    this.creatingLink.set(true);
    this.service
      .invite(this.current().id, {
        email: null,
        maxUses: this.maxUses(),
        expiresInDays: this.expiresInDays(),
      })
      .subscribe({
        next: (created) => {
          this.creatingLink.set(false);
          this.newLink.set(invitationLink(created.token));
          this.invited.emit();
          this.invitations.reload();
        },
        error: (error: HttpErrorResponse) => {
          this.creatingLink.set(false);
          this.failed(error);
        },
      });
  }

  protected setMaxUses(value: number | null | undefined): void {
    if (typeof value === 'number') {
      this.maxUses.set(value);
    }
  }

  protected setExpiresInDays(value: number | null | undefined): void {
    if (typeof value === 'number') {
      this.expiresInDays.set(value);
    }
  }

  async copy(link: string): Promise<void> {
    // Outside a secure context (and in jsdom) there's no clipboard, though the types say there is.
    // eslint-disable-next-line @typescript-eslint/no-unnecessary-condition
    await navigator.clipboard?.writeText(link);
    toast.success('Copied the link');
  }

  // Changing who has access

  /** Cancels an email invitation or revokes a link. */
  revoke(invitation: Invitation): void {
    this.service.revokeInvitation(this.current().id, invitation.id).subscribe({
      next: () => {
        toast.success(
          invitation.inviteeEmail
            ? `Cancelled the invite to ${invitation.inviteeEmail}`
            : 'Revoked the link',
        );
        if (this.emailed()?.id === invitation.id) {
          this.emailed.set(null);
        }
        this.invitations.reload();
      },
      error: (error: HttpErrorResponse) => this.failed(error),
    });
  }

  /** The member the remove confirmation is about. */
  protected readonly removing = signal<ShoppingListMember | null>(null);
  private readonly removeDialog = viewChild.required<HlmAlertDialog>('removeDialog');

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
    this.service.removeMember(this.current().id, member.userId).subscribe({
      next: (list) => {
        close();
        const shown = withKnownUsers(list, this.current());
        this.list.set(shown);
        this.changed.emit(shown);
        toast.success(`Removed ${name}`);
      },
      error: (error: HttpErrorResponse) => {
        close();
        this.failed(error);
      },
    });
  }

  protected name(member: ShoppingListMember): string {
    return personName(this.current(), member.userId);
  }

  /** The list being shared; only read while the dialog is open. */
  private current(): ShoppingList {
    const list = this.list();
    if (list === null) {
      throw new Error('The share dialog has no list: open() it first.');
    }
    return list;
  }

  protected formatDate(isoDate: string): string {
    return new Date(isoDate).toLocaleDateString();
  }

  private failed(error: HttpErrorResponse): void {
    this.error.set(problemMessage(error, 'Something went wrong. Try again.'));
  }
}
