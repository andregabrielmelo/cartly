import { TestBed } from '@angular/core/testing';
import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { provideRouter } from '@angular/router';
import { PAGE_SIZE, UserListPage } from './user-list-page';
import type { UserPage } from '../../types/users-model';
import { CurrentUserService } from '../../../../core/services/current-user-service';
import { Permission } from '../../../../core/enums/permissions';
import { button, dialog } from '../../../../shared/testing/overlay';
import { clearToasts, toastTitles } from '../../../../shared/testing/toasts';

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
    options: { page?: unknown; expectedPage?: number; totalPages?: number } = {},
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
    if (options.page !== undefined) {
      fixture.componentRef.setInput('page', options.page);
    }
    const expectedPage = options.expectedPage ?? 1;
    TestBed.tick();
    httpMock
      .expectOne(`api/users?page=${expectedPage}&per_page=${PAGE_SIZE}`)
      .flush(aPage(expectedPage, options.totalPages ?? 1));
    await fixture.whenStable();
    fixture.detectChanges();
    return { fixture, httpMock, element: fixture.nativeElement as HTMLElement };
  }

  function link(element: HTMLElement, text: string): HTMLAnchorElement | undefined {
    return Array.from(element.querySelectorAll('a')).find((a) => a.textContent.trim() === text);
  }

  it('lists the first page without delete buttons for read-only users', async () => {
    const { element } = await setup([Permission.UsersRead]);

    expect(element.querySelector('table[aria-label="Users"]')?.textContent).toContain(
      'Ada Lovelace 1',
    );
    expect(element.querySelector('button[aria-label^="Delete"]')).toBeNull();
    // A single page needs no page links.
    expect(element.querySelector('nav')).toBeNull();
  });

  it('filters the users on the page shown', async () => {
    const { fixture, element } = await setup([Permission.UsersRead]);
    const filter = element.querySelector<HTMLInputElement>(
      'input[aria-label="Filter users on this page"]',
    )!;

    filter.value = 'nobody';
    filter.dispatchEvent(new Event('input'));
    await fixture.whenStable();

    expect(element.querySelector('table[aria-label="Users"]')?.textContent).toContain(
      'No results match the filter.',
    );
  });

  it('loads the page in the URL and links to its neighbours', async () => {
    const { element } = await setup([Permission.UsersRead], {
      page: 2,
      expectedPage: 2,
      totalPages: 3,
    });

    expect(element.textContent).toContain('Ada Lovelace 2');
    expect(element.textContent).toContain('Page 2 of 3');
    expect(link(element, 'Previous')?.getAttribute('href')).toContain('page=1');
    expect(link(element, 'Next')?.getAttribute('href')).toContain('page=3');
  });

  it('has no next link on the last page', async () => {
    const { element } = await setup([Permission.UsersRead], {
      page: 3,
      expectedPage: 3,
      totalPages: 3,
    });

    expect(link(element, 'Next')).toBeUndefined();
    expect(link(element, 'Previous')).toBeDefined();
  });

  it('treats a page that is not a positive number as the first', async () => {
    const { element } = await setup([Permission.UsersRead], { page: 'abc', expectedPage: 1 });

    expect(element.textContent).toContain('Ada Lovelace 1');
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

    expect((fixture.nativeElement as HTMLElement).textContent).toContain('Could not load users.');
  });
});
