import { TestBed } from '@angular/core/testing';
import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { Router, provideRouter } from '@angular/router';
import { vi } from 'vitest';
import { ShoppingListsPage } from './shopping-lists-page';
import { SearchDelayMs } from '../../../../shared/components/data-table/data-table';
import type { ShoppingListSummary } from '../../types/shopping-lists-model';
import {
  button,
  dialog,
  menuItem,
  menuItemNames,
  option,
} from '../../../../shared/testing/overlay';
import { settle } from '../../../../shared/testing/settle';
import { clearToasts, toastTitles } from '../../../../shared/testing/toasts';
import { aList } from '../../testing/shopping-lists-testing';

function aSummary(overrides: Partial<ShoppingListSummary> = {}): ShoppingListSummary {
  return {
    id: 'list-1',
    name: 'Groceries',
    store: null,
    currency: 'BRL',
    updatedAtUtc: '2026-11-17T12:00:00Z',
    itemCount: 3,
    checkedItemCount: 1,
    pricedItemCount: 3,
    total: 95,
    cartTotal: 10,
    yourRole: 'Owner',
    ownerName: 'Ada Lovelace',
    ...overrides,
  };
}

const listsUrl = 'api/shopping-lists?page=1&per_page=10';
const aPage = (items: ShoppingListSummary[], totalCount = items.length) => ({
  items,
  page: 1,
  perPage: 10,
  totalCount,
  totalPages: Math.ceil(totalCount / 10),
});

/** The column of each cell in a row: select, name, store, in cart, total, owner, updated, actions. */
const Name = 1;
const Store = 2;
const InCart = 3;
const Total = 4;
const Owner = 5;

describe('ShoppingListsPage', () => {
  afterEach(() => clearToasts());

  async function setup(
    items: ShoppingListSummary[],
    options: { url?: Record<string, unknown>; expectedUrl?: string; totalCount?: number } = {},
  ) {
    TestBed.configureTestingModule({
      imports: [ShoppingListsPage],
      providers: [provideRouter([]), provideHttpClient(), provideHttpClientTesting()],
    });
    const fixture = TestBed.createComponent(ShoppingListsPage);
    const httpMock = TestBed.inject(HttpTestingController);
    for (const [name, value] of Object.entries(options.url ?? {})) {
      fixture.componentRef.setInput(name, value);
    }
    TestBed.tick();
    httpMock
      .expectOne(options.expectedUrl ?? listsUrl)
      .flush(aPage(items, options.totalCount ?? items.length));
    await fixture.whenStable();
    const element = fixture.nativeElement as HTMLElement;
    const rows = () =>
      [...element.querySelectorAll('table[aria-label="Shopping lists"] tbody tr')].map((row) =>
        [...row.querySelectorAll('td')].map((cell) => cell.textContent.trim()),
      );
    const names = () => rows().map((row) => row[Name]);
    const header = (text: string) =>
      [...element.querySelectorAll('th')].find((th) => th.textContent.includes(text))!;
    const openMenu = async (name: string) => {
      button(element, `Actions for ${name}`)!.click();
      await fixture.whenStable();
    };
    /** Spies on navigation, which the page uses to change its URL; the inputs stay as set. */
    const navigation = () => {
      const navigate = vi.spyOn(TestBed.inject(Router), 'navigate').mockResolvedValue(true);
      return () => (navigate.mock.lastCall?.[1] as { queryParams?: unknown }).queryParams;
    };
    return { fixture, httpMock, element, rows, names, header, openMenu, navigation };
  }

  it('shows each list as a row with its progress and total', async () => {
    const { rows } = await setup([aSummary()]);

    const row = rows()[0];
    expect(row[Name]).toBe('Groceries');
    expect(row[Store]).toBe('');
    expect(row[InCart]).toBe('1/3');
    expect(row[Total]).toMatch(/95[.,]00/);
    expect(row[Owner]).toBe('You');
  });

  it('opens a list from the link on its name', async () => {
    const { element } = await setup([aSummary()]);

    const link = element.querySelector<HTMLAnchorElement>('table a')!;

    expect(link.textContent.trim()).toBe('Groceries');
    expect(link.getAttribute('href')).toBe('/lists/list-1');
  });

  it('says when the lists could not be loaded, instead of saying there are none', async () => {
    TestBed.configureTestingModule({
      imports: [ShoppingListsPage],
      providers: [provideRouter([]), provideHttpClient(), provideHttpClientTesting()],
    });
    const fixture = TestBed.createComponent(ShoppingListsPage);
    TestBed.tick();
    TestBed.inject(HttpTestingController)
      .expectOne(listsUrl)
      .flush(null, { status: 500, statusText: 'Server Error' });
    await fixture.whenStable();
    const element = fixture.nativeElement as HTMLElement;

    expect(element.querySelector('tbody [role="alert"]')?.textContent.trim()).toBe(
      'Could not load your lists.',
    );
    expect(element.textContent).not.toContain('No lists yet');
  });

  it('says when there are no lists yet', async () => {
    const { rows } = await setup([]);

    expect(rows()).toEqual([['No lists yet. Create your first list.']]);
  });

  it('says who owns a list shared with the user', async () => {
    const { rows } = await setup([aSummary({ yourRole: 'Member', ownerName: 'Grace Hopper' })]);

    expect(rows()[0][Owner]).toBe('Grace Hopper');
  });

  it('searches every list through the URL, after a pause', async () => {
    const { fixture, element, navigation } = await setup([aSummary()]);
    const queryParams = navigation();
    const search = element.querySelector<HTMLInputElement>('input[aria-label="Search lists"]')!;

    search.value = 'atac';
    search.dispatchEvent(new Event('input'));
    await new Promise((resolve) => setTimeout(resolve, SearchDelayMs + 50));
    await fixture.whenStable();

    expect(queryParams()).toEqual({ q: 'atac', page: null });
  });

  it('says when a search finds nothing', async () => {
    const { rows } = await setup([], {
      url: { q: 'nothing like it' },
      expectedUrl: `${listsUrl}&q=nothing%20like%20it`,
    });

    expect(rows()).toHaveLength(1);
    expect(rows()[0][0]).toMatch(/^No lists match your search\.\s+Clear search$/);
  });

  it('sorts by the name through the URL', async () => {
    const { fixture, header, navigation } = await setup([aSummary()]);
    const queryParams = navigation();
    expect(header('Updated').getAttribute('aria-sort')).toBe('descending');

    header('Name').querySelector('button')!.click();
    await fixture.whenStable();

    expect(queryParams()).toEqual({ sort: 'name', page: null });
  });

  it("doesn't sort by the total", async () => {
    const { header } = await setup([aSummary()]);

    expect(header('Total').querySelector('button')).toBeNull();
  });

  it("shows and asks for the URL's sort", async () => {
    const { header } = await setup([aSummary()], {
      url: { sort: 'store' },
      expectedUrl: `${listsUrl}&sort=store`,
    });

    expect(header('Store').getAttribute('aria-sort')).toBe('ascending');
    expect(header('Updated').getAttribute('aria-sort')).toBe('none');
  });

  it('pages through the URL, counting every list that matches', async () => {
    const many = Array.from({ length: 10 }, (_, index) =>
      aSummary({ id: `list-${index}`, name: `List ${index}` }),
    );
    const { fixture, element, rows, navigation } = await setup(many, { totalCount: 12 });
    const queryParams = navigation();
    expect(rows()).toHaveLength(10);
    expect(element.textContent).toContain('Page 1 of 2');

    button(element, 'Next')!.click();
    await fixture.whenStable();

    expect(queryParams()).toEqual({ page: 2 });
  });

  it('right-aligns the amounts and hides the less important columns on small screens', async () => {
    const { header } = await setup([aSummary()]);

    expect(header('Total').getAttribute('data-align')).toBe('end');
    expect(header('In cart').getAttribute('data-hide-below')).toBe('md');
    expect(header('Owner').getAttribute('data-hide-below')).toBe('md');
    expect(header('Store').getAttribute('data-hide-below')).toBe('sm');
    expect(header('Name').getAttribute('data-hide-below')).toBeNull();
  });

  it('hides a column from the Columns menu', async () => {
    const { fixture, element, header } = await setup([aSummary()]);

    button(element, 'Columns')!.click();
    await fixture.whenStable();
    expect(menuItemNames()).not.toContain('Name');
    menuItem('Store')!.click();
    await fixture.whenStable();

    expect(header('Store')).toBeUndefined();
  });

  describe('the row menu', () => {
    it('offers the owner everything they can do with their list', async () => {
      const { openMenu } = await setup([aSummary()]);

      await openMenu('Groceries');

      expect(menuItemNames()).toEqual(['Edit', 'Share', 'Delete']);
    });

    it('offers a member to leave the list', async () => {
      const { openMenu } = await setup([aSummary({ yourRole: 'Member' })]);

      await openMenu('Groceries');

      expect(menuItemNames()).toEqual(['Leave']);
    });

    it('edits the name and store in the settings dialog', async () => {
      const { fixture, httpMock, openMenu } = await setup([aSummary({ store: 'Market' })]);

      await openMenu('Groceries');
      menuItem('Edit')!.click();
      await fixture.whenStable();
      const open = dialog('List settings')!;
      expect(open.querySelector<HTMLInputElement>('#list-name')!.value).toBe('Groceries');
      expect(open.querySelector<HTMLInputElement>('#list-store')!.value).toBe('Market');
      const name = open.querySelector<HTMLInputElement>('#list-name')!;
      name.value = 'Party';
      name.dispatchEvent(new Event('input'));
      open.querySelector('form[aria-label="List settings"]')!.dispatchEvent(new Event('submit'));

      const request = httpMock.expectOne({ method: 'PATCH', url: 'api/shopping-lists/list-1' });
      expect(request.request.body).toEqual({ name: 'Party', store: 'Market', clearStore: false });
      expect(request.request.headers.has('If-Match')).toBe(false);
    });

    it('loads the list to share it', async () => {
      const { fixture, httpMock, openMenu } = await setup([aSummary()]);

      await openMenu('Groceries');
      menuItem('Share')!.click();
      httpMock.expectOne('api/shopping-lists/list-1?expand=owner,members').flush(aList());
      fixture.detectChanges();
      httpMock.expectOne('api/shopping-lists/list-1/invitations').flush([]);
      await fixture.whenStable();

      expect(dialog('Share Groceries')).toBeDefined();
    });

    it('deletes a list only once confirmed', async () => {
      const { fixture, httpMock, openMenu } = await setup([aSummary()]);

      await openMenu('Groceries');
      menuItem('Delete')!.click();
      await fixture.whenStable();
      httpMock.expectNone({ method: 'DELETE', url: 'api/shopping-lists/list-1' });
      button(dialog('Delete Groceries?')!, 'Delete list')!.click();
      httpMock.expectOne({ method: 'DELETE', url: 'api/shopping-lists/list-1' }).flush(null);
      await settle();
      httpMock.expectOne(listsUrl).flush(aPage([]));
      await fixture.whenStable();

      expect(toastTitles()).toEqual(['Deleted Groceries']);
    });

    it('leaves a shared list only once confirmed', async () => {
      const { fixture, httpMock, openMenu } = await setup([aSummary({ yourRole: 'Member' })]);

      await openMenu('Groceries');
      menuItem('Leave')!.click();
      await fixture.whenStable();
      button(dialog('Leave Groceries?')!, 'Leave list')!.click();
      httpMock.expectOne('api/shopping-lists/list-1/members/me').flush(null);
      await settle();
      httpMock.expectOne(listsUrl).flush(aPage([]));
      await fixture.whenStable();

      expect(toastTitles()).toEqual(['Left Groceries']);
    });
  });

  describe('selected rows', () => {
    const owned = aSummary({ id: 'mine', name: 'Mine' });
    const shared = aSummary({ id: 'theirs', name: 'Theirs', yourRole: 'Member' });

    async function selectAll() {
      const page = await setup([owned, shared]);
      page.element
        .querySelector<HTMLElement>(
          '[aria-label="Select all rows on this page"] button, [aria-label="Select all rows on this page"]',
        )!
        .click();
      await page.fixture.whenStable();
      return page;
    }

    it('counts the selected rows and offers to delete or leave them', async () => {
      const { element } = await selectAll();

      expect(element.textContent).toContain('2 of 2 row(s) on this page selected');
      expect(button(element, 'Delete or leave (2)')).toBeDefined();
    });

    it('deletes the lists the user owns and leaves the others, once confirmed', async () => {
      const { fixture, element, httpMock } = await selectAll();

      button(element, 'Delete or leave (2)')!.click();
      await fixture.whenStable();
      const confirm = dialog('Delete 1 list you own and leave 1 list shared with you?')!;
      expect(confirm).toBeDefined();
      button(confirm, 'Delete or leave')!.click();
      httpMock.expectOne({ method: 'DELETE', url: 'api/shopping-lists/mine' }).flush(null);
      httpMock.expectOne('api/shopping-lists/theirs/members/me').flush(null);
      await settle();
      httpMock.expectOne(listsUrl).flush(aPage([]));
      await fixture.whenStable();

      expect(toastTitles()).toEqual(['Done: deleted 1 list and left 1 list']);
      expect(element.textContent).toContain('0 of 0 row(s) on this page selected');
    });

    it('clears the selection on another page', async () => {
      const { fixture, element, httpMock } = await selectAll();

      fixture.componentRef.setInput('page', 2);
      TestBed.tick();
      httpMock
        .expectOne('api/shopping-lists?page=2&per_page=10')
        .flush({ ...aPage([owned, shared]), page: 2 });
      await fixture.whenStable();

      expect(element.textContent).toContain('0 of 2 row(s) on this page selected');
      expect(button(element, 'Delete or leave (2)')).toBeUndefined();
    });
  });

  async function openNewListDialog(
    fixture: { whenStable(): Promise<unknown> },
    element: HTMLElement,
  ) {
    button(element, 'New list')!.click();
    await fixture.whenStable();
    const open = dialog('New list');
    expect(open).toBeDefined();
    return open!;
  }

  async function submitNewList(
    fixture: { whenStable(): Promise<unknown> },
    open: HTMLElement,
    currency?: string,
  ) {
    const name = open.querySelector<HTMLInputElement>('#list-name')!;
    name.value = 'Weekly';
    name.dispatchEvent(new Event('input'));
    if (currency) {
      open.querySelector<HTMLButtonElement>('#list-currency')!.click();
      await fixture.whenStable();
      option(currency)!.click();
      await fixture.whenStable();
    }
    open.querySelector('form[aria-label="New list"]')!.dispatchEvent(new Event('submit'));
  }

  it('creates a list in BRL by default, then opens it with a toast', async () => {
    const { fixture, element, httpMock } = await setup([]);
    const navigate = vi.spyOn(TestBed.inject(Router), 'navigate').mockResolvedValue(true);
    const open = await openNewListDialog(fixture, element);

    await submitNewList(fixture, open);
    const request = httpMock.expectOne({ method: 'POST', url: 'api/shopping-lists' });
    expect(request.request.body).toEqual({ name: 'Weekly', store: null, currency: 'BRL' });
    request.flush(aList({ id: 'new-list', name: 'Weekly' }));
    await fixture.whenStable();

    expect(navigate).toHaveBeenCalledWith(['/lists', 'new-list']);
    expect(toastTitles()).toEqual(['Created Weekly']);
    expect(dialog('New list')).toBeUndefined();
  });

  it('creates a list in the currency chosen', async () => {
    const { fixture, element, httpMock } = await setup([]);
    const open = await openNewListDialog(fixture, element);

    await submitNewList(fixture, open, 'USD');

    expect(
      (
        httpMock.expectOne({ method: 'POST', url: 'api/shopping-lists' }).request.body as {
          currency: string;
        }
      ).currency,
    ).toBe('USD');
  });

  it("keeps the dialog open with the API's errors under their fields", async () => {
    const { fixture, element, httpMock } = await setup([]);
    const open = await openNewListDialog(fixture, element);

    await submitNewList(fixture, open);
    httpMock
      .expectOne({ method: 'POST', url: 'api/shopping-lists' })
      .flush(
        { errors: { name: ['Name is too long.', 'Name has a forbidden character.'] } },
        { status: 400, statusText: 'Bad Request' },
      );
    await fixture.whenStable();

    const errors = [...dialog('New list')!.querySelectorAll('#list-name-errors li')].map((li) =>
      li.textContent.trim(),
    );
    expect(errors).toEqual(['Name is too long.', 'Name has a forbidden character.']);
  });

  it('keeps the dialog open with a message when the API fails', async () => {
    const { fixture, element, httpMock } = await setup([]);
    const open = await openNewListDialog(fixture, element);

    await submitNewList(fixture, open);
    httpMock
      .expectOne({ method: 'POST', url: 'api/shopping-lists' })
      .flush(null, { status: 500, statusText: 'Server Error' });
    await fixture.whenStable();

    expect(dialog('New list')?.querySelector('[role="alert"]')?.textContent).toContain(
      'Could not create the list.',
    );
  });

  it('asks for a name before sending anything', async () => {
    const { fixture, element, httpMock } = await setup([]);
    const open = await openNewListDialog(fixture, element);

    open.querySelector('form[aria-label="New list"]')!.dispatchEvent(new Event('submit'));
    await fixture.whenStable();

    httpMock.expectNone({ method: 'POST', url: 'api/shopping-lists' });
    expect(open.textContent).toContain('Give the list a name.');
  });

  it('closes on Cancel', async () => {
    const { fixture, element } = await setup([]);
    const open = await openNewListDialog(fixture, element);

    button(open, 'Cancel')!.click();
    await fixture.whenStable();

    expect(dialog('New list')).toBeUndefined();
  });
});
