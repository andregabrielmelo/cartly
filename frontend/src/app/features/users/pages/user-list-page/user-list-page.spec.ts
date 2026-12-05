import { TestBed } from '@angular/core/testing';
import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { Router, provideRouter } from '@angular/router';
import { vi } from 'vitest';
import { UserListPage } from './user-list-page';
import { SearchDelayMs } from '../../../../shared/components/data-table/data-table';
import type { UserPage } from '../../types/users-model';
import { CurrentUserService } from '../../../../core/services/current-user-service';
import { Permission } from '../../../../core/enums/permissions';
import { button, dialog, menuItemNames } from '../../../../shared/testing/overlay';
import { clearToasts, toastTitles } from '../../../../shared/testing/toasts';

const PAGE_SIZE = 10;

function aPage(page: number, totalPages: number): UserPage {
  return {
    items: [{ id: page * 10 + 7, name: `Ada Lovelace ${page}`, phoneNumber: null }],
    page,
    perPage: PAGE_SIZE,
    totalCount: totalPages * PAGE_SIZE,
    totalPages,
  };
}

describe('UserListPage', () => {
  afterEach(() => clearToasts());

  async function setup(
    permissions: string[],
    options: { url?: Record<string, unknown>; expectedUrl?: string; totalPages?: number } = {},
  ) {
    TestBed.configureTestingModule({
      imports: [UserListPage],
      providers: [
        provideRouter([]),
        provideHttpClient(),
        provideHttpClientTesting(),
        {
          provide: CurrentUserService,
          useValue: { hasPermission: (p: string) => permissions.includes(p) },
        },
      ],
    });
    const fixture = TestBed.createComponent(UserListPage);
    const httpMock = TestBed.inject(HttpTestingController);
    // The page navigates to change its URL; the inputs stay as each test sets them.
    const navigate = vi.spyOn(TestBed.inject(Router), 'navigate').mockResolvedValue(true);
    for (const [name, value] of Object.entries(options.url ?? {})) {
      fixture.componentRef.setInput(name, value);
    }
    TestBed.tick();
    const page = Number(options.url?.['page'] ?? 1) || 1;
    httpMock
      .expectOne(options.expectedUrl ?? `api/users?page=1&per_page=${PAGE_SIZE}`)
      .flush(aPage(page, options.totalPages ?? 1));
    await fixture.whenStable();
    fixture.detectChanges();
    const element = fixture.nativeElement as HTMLElement;
    const queryParams = () =>
      (navigate.mock.lastCall?.[1] as { queryParams?: unknown }).queryParams;
    return { fixture, httpMock, element, queryParams };
  }

  it('lists the first page without delete buttons for read-only users', async () => {
    const { element } = await setup([Permission.UsersRead]);

    expect(element.querySelector('table[aria-label="Users"]')?.textContent).toContain(
      'Ada Lovelace 1',
    );
    expect(element.querySelector('button[aria-label^="Delete"]')).toBeNull();
    expect(element.textContent).toContain('Page 1 of 1');
    expect(button(element, 'Next')!.disabled).toBe(true);
  });

  it('loads the page, sort and search in the URL', async () => {
    const { element } = await setup([Permission.UsersRead], {
      url: { page: 2, sort: '-name', q: 'ada' },
      expectedUrl: `api/users?page=2&per_page=${PAGE_SIZE}&sort=-name&q=ada`,
      totalPages: 3,
    });

    expect(element.textContent).toContain('Ada Lovelace 2');
    expect(element.textContent).toContain('Page 2 of 3');
    expect(element.querySelector<HTMLInputElement>('input[aria-label="Search users"]')!.value).toBe(
      'ada',
    );
    const name = [...element.querySelectorAll('th')].find((th) => th.textContent.trim() === 'Name');
    expect(name!.getAttribute('aria-sort')).toBe('descending');
  });

  it('searches every user through the URL, after a pause', async () => {
    const { fixture, element, queryParams } = await setup([Permission.UsersRead]);
    const search = element.querySelector<HTMLInputElement>('input[aria-label="Search users"]')!;

    search.value = 'Ada';
    search.dispatchEvent(new Event('input'));
    await new Promise((resolve) => setTimeout(resolve, SearchDelayMs + 50));
    await fixture.whenStable();

    expect(queryParams()).toEqual({ q: 'Ada', page: null });
  });

  it('sorts by name and pages through the URL', async () => {
    const { fixture, element, queryParams } = await setup([Permission.UsersRead], {
      totalPages: 3,
    });

    button(element, 'Name')!.click();
    await fixture.whenStable();
    expect(queryParams()).toEqual({ sort: 'name', page: null });

    button(element, 'Next')!.click();
    await fixture.whenStable();
    expect(queryParams()).toEqual({ page: 2 });
  });

  it('treats a page that is not a positive number as the first', async () => {
    const { element } = await setup([Permission.UsersRead], { url: { page: 'abc' } });

    expect(element.textContent).toContain('Ada Lovelace 1');
  });

  it("doesn't offer to hide the name", async () => {
    const { fixture, element } = await setup([Permission.UsersRead]);

    button(element, 'Columns')!.click();
    await fixture.whenStable();

    expect(menuItemNames()).toEqual(['#']);
  });

  it('deletes a user once confirmed, then reloads the page', async () => {
    const { fixture, httpMock, element } = await setup([
      Permission.UsersRead,
      Permission.UsersDelete,
    ]);

    button(element, 'Delete Ada Lovelace 1')!.click();
    await fixture.whenStable();
    httpMock.expectNone('api/users/17');
    button(dialog('Delete Ada Lovelace 1?')!, 'Delete')!.click();
    httpMock.expectOne('api/users/17').flush(null, { status: 204, statusText: 'No Content' });
    TestBed.tick();
    httpMock
      .expectOne(`api/users?page=1&per_page=${PAGE_SIZE}`)
      .flush({ ...aPage(1, 1), items: [] });
    await fixture.whenStable();
    fixture.detectChanges();

    expect(element.textContent).not.toContain('Ada Lovelace');
    expect(element.textContent).toContain('No users.');
    expect(toastTitles()).toEqual(['Deleted Ada Lovelace 1']);
  });

  it('explains a 403 from the API', async () => {
    const { fixture, httpMock, element } = await setup([
      Permission.UsersRead,
      Permission.UsersDelete,
    ]);

    button(element, 'Delete Ada Lovelace 1')!.click();
    await fixture.whenStable();
    button(dialog('Delete Ada Lovelace 1?')!, 'Delete')!.click();
    httpMock
      .expectOne('api/users/17')
      .flush(
        { detail: "You don't have permission to delete users." },
        { status: 403, statusText: 'Forbidden' },
      );
    await fixture.whenStable();

    expect(element.textContent).toContain("You don't have permission to delete users.");
    expect(element.textContent).toContain('Ada Lovelace 1');
  });

  it('says when the users could not be loaded', async () => {
    TestBed.configureTestingModule({
      imports: [UserListPage],
      providers: [
        provideRouter([]),
        provideHttpClient(),
        provideHttpClientTesting(),
        { provide: CurrentUserService, useValue: { hasPermission: () => false } },
      ],
    });
    const fixture = TestBed.createComponent(UserListPage);
    const httpMock = TestBed.inject(HttpTestingController);
    TestBed.tick();
    httpMock
      .expectOne(`api/users?page=1&per_page=${PAGE_SIZE}`)
      .flush(null, { status: 500, statusText: 'Server Error' });
    await fixture.whenStable();
    fixture.detectChanges();

    const element = fixture.nativeElement as HTMLElement;
    expect(element.querySelector('tbody [role="alert"]')?.textContent.trim()).toBe(
      'Could not load users.',
    );
    expect(element.textContent).not.toContain('No users.');
  });
});
