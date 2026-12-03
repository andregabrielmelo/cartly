import {
  ChangeDetectionStrategy,
  Component,
  computed,
  inject,
  input,
  numberAttribute,
  signal,
  TemplateRef,
  viewChild,
} from '@angular/core';
import { HttpErrorResponse } from '@angular/common/http';
import { rxResource } from '@angular/core/rxjs-interop';
import { RouterLink } from '@angular/router';
import { NgIcon, provideIcons } from '@ng-icons/core';
import { lucideTrash2 } from '@ng-icons/lucide';
import { toast } from '@spartan-ng/brain/sonner';
import { HlmAlertDialog, HlmAlertDialogImports } from '@spartan-ng/helm/alert-dialog';
import { HlmButton } from '@spartan-ng/helm/button';
import { createColumnHelper, injectTable } from '@tanstack/angular-table';
import { CurrentUserService } from '../../core/auth/current-user-service';
import { Permission } from '../../core/auth/permissions';
import {
  DataTable,
  type DataTableFeatures,
  dataTableFeatures,
} from '../../shared/data-table/data-table';
import { UserRow } from './users-model';
import { UsersService } from './users-service';

/** Users per page; the API's default page size. */
export const PAGE_SIZE = 10;

const column = createColumnHelper<DataTableFeatures, UserRow>();

/** `?page=` as a page number: a positive integer, or 1 when it's missing or anything else. */
function toPage(value: unknown): number {
  const page = numberAttribute(value, 1);
  return Number.isInteger(page) && page >= 1 ? page : 1;
}

/**
 * User administration. Reaching it requires users:read; deleting requires users:delete and is
 * confirmed first. The page number lives in the URL (`/users?page=2`, bound by
 * withComponentInputBinding), so reloading, going back or sharing the link keeps it. The API
 * pages the users, so the table doesn't sort them.
 */
@Component({
  selector: 'app-users-page',
  imports: [RouterLink, NgIcon, HlmAlertDialogImports, HlmButton, DataTable],
  providers: [provideIcons({ lucideTrash2 })],
  changeDetection: ChangeDetectionStrategy.OnPush,
  templateUrl: './users-page.html',
})
export class UsersPage {
  private readonly usersService = inject(UsersService);
  private readonly currentUser = inject(CurrentUserService);

  readonly page = input(1, { transform: toPage });

  /** The current page of users, loaded again whenever the page changes. */
  protected readonly users = rxResource({
    params: () => ({ page: this.page() }),
    stream: ({ params }) => this.usersService.list(params.page, PAGE_SIZE),
  });

  private readonly rows = computed(() => (this.users.hasValue() ? this.users.value().items : []));

  protected readonly deleteError = signal<string | null>(null);
  protected readonly canDelete = computed(() =>
    this.currentUser.hasPermission(Permission.UsersDelete),
  );
  /** The user the delete confirmation is about. */
  protected readonly deleting = signal<UserRow | null>(null);
  private readonly deleteDialog = viewChild.required<HlmAlertDialog>('deleteDialog');

  private readonly actionsCell = viewChild.required<TemplateRef<unknown>>('actionsCell');
  private readonly actionsHeader = viewChild.required<TemplateRef<unknown>>('actionsHeader');

  private readonly readColumns = column.columns([
    column.accessor('id', { header: '#', enableSorting: false }),
    column.accessor('name', { header: 'Name', enableSorting: false }),
  ]);
  private readonly deleteColumns = column.columns([
    ...this.readColumns,
    column.display({
      id: 'actions',
      header: () => this.actionsHeader(),
      cell: () => this.actionsCell(),
    }),
  ]);

  protected readonly table = injectTable(() => ({
    features: dataTableFeatures,
    columns: this.canDelete() ? this.deleteColumns : this.readColumns,
    data: this.rows(),
    getRowId: (user) => String(user.id),
  }));

  confirmDelete(user: UserRow): void {
    this.deleting.set(user);
    this.deleteDialog().open();
  }

  deleteUser(close: () => void): void {
    const user = this.deleting();
    if (user === null) {
      return;
    }
    this.deleteError.set(null);
    this.usersService.delete(user.id).subscribe({
      next: () => {
        close();
        toast.success(`Deleted ${user.name}`);
        // Reload the page, so the next user moves up into it.
        this.users.reload();
      },
      error: (error: HttpErrorResponse) => {
        close();
        this.deleteError.set(
          error.status === 403
            ? "You don't have permission to delete users."
            : `Could not delete ${user.name}.`,
        );
      },
    });
  }
}
