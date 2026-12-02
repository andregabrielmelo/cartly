import { TestBed } from '@angular/core/testing';
import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { Router, provideRouter } from '@angular/router';
import { vi } from 'vitest';
import { LISTS_LOADED, ShoppingListsPage } from './shopping-lists-page';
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

const listsUrl = `api/shopping-lists?page=1&per_page=${LISTS_LOADED}`;
const aPage = (items: ShoppingListSummary[]) => ({
  items,
  page: 1,
  perPage: LISTS_LOADED,
  totalCount: items.length,
  totalPages: 1,
});

/** The column of each cell in a row: select, name, store, in cart, total, owner, updated, actions. */
const Name = 1;
const Store = 2;
const InCart = 3;
const Total = 4;
const Owner = 5;

describe('ShoppingListsPage', () => {
  afterEach(() => clearToasts());

  async function setup(items: ShoppingListSummary[]) {
    TestBed.configureTestingModule({
      imports: [ShoppingListsPage],
      providers: [provideRouter([]), provideHttpClient(), provideHttpClientTesting()],
    });
    const fixture = TestBed.createComponent(ShoppingListsPage);
    const httpMock = TestBed.inject(HttpTestingController);
    TestBed.tick();
    httpMock.expectOne(listsUrl).flush(aPage(items));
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
    return { fixture, httpMock, element, rows, names, header, openMenu };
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

  it('opens a list from its menu rather than a link on its name', async () => {
    const { element, openMenu } = await setup([aSummary()]);
    const navigate = vi.spyOn(TestBed.inject(Router), 'navigate').mockResolvedValue(true);
    expect(element.querySelector('table a')).toBeNull();

    await openMenu('Groceries');
    menuItem('View')!.click();

    expect(navigate).toHaveBeenCalledWith(['/lists', 'list-1']);
  });

  it('says when there are no lists yet', async () => {
    const { rows } = await setup([]);

    expect(rows()).toEqual([['No lists yet. Create your first list.']]);
  });

  it('says who owns a list shared with the user', async () => {
    const { rows } = await setup([aSummary({ yourRole: 'Member', ownerName: 'Grace Hopper' })]);

    expect(rows()[0][Owner]).toBe('Grace Hopper');
  });

  it('filters the lists by name, store or owner', async () => {
    const { fixture, element, rows, names } = await setup([
      aSummary({ id: 'a', name: 'Groceries' }),
      aSummary({ id: 'b', name: 'Party', store: 'Atacadão' }),
    ]);
    const filter = element.querySelector<HTMLInputElement>('input[aria-label="Filter lists"]')!;

    filter.value = 'atac';
    filter.dispatchEvent(new Event('input'));
    await fixture.whenStable();
    expect(names()).toEqual(['Party']);

    filter.value = 'nothing like it';
    filter.dispatchEvent(new Event('input'));
    await fixture.whenStable();
    expect(rows()).toEqual([['No results match the filter.']]);
  });

  it('sorts by the total, largest first, when its header is clicked', async () => {
    const { fixture, names, header } = await setup([
      aSummary({ id: 'a', name: 'Small', total: 5, updatedAtUtc: '2026-11-17T13:00:00Z' }),
      aSummary({ id: 'b', name: 'Big', total: 300 }),
    ]);

    header('Total').querySelector('button')!.click();
    await fixture.whenStable();
    expect(header('Total').getAttribute('aria-sort')).toBe('descending');
    expect(names()).toEqual(['Big', 'Small']);

    header('Total').querySelector('button')!.click();
    await fixture.whenStable();
    expect(header('Total').getAttribute('aria-sort')).toBe('ascending');
    expect(names()).toEqual(['Small', 'Big']);
  });

  it('sorts by store, with lists that have none last', async () => {
    const { fixture, names, header } = await setup([
      aSummary({ id: 'a', name: 'No store' }),
      aSummary({ id: 'b', name: 'At Zaffari', store: 'Zaffari' }),
      aSummary({ id: 'c', name: 'At Atacadão', store: 'Atacadão' }),
    ]);

    header('Store').querySelector('button')!.click();
    await fixture.whenStable();

    expect(names()).toEqual(['At Atacadão', 'At Zaffari', 'No store']);
  });

  it('shows ten lists a page, and the next ones on the next page', async () => {
    const many = Array.from({ length: 12 }, (_, index) =>
      aSummary({ id: `list-${index}`, name: `List ${index}` }),
    );
    const { fixture, element, rows } = await setup(many);
    expect(rows()).toHaveLength(10);
    expect(element.textContent).toContain('Page 1 of 2');

    button(element, 'Next')!.click();
    await fixture.whenStable();

    expect(rows()).toHaveLength(2);
    expect(element.textContent).toContain('Page 2 of 2');
  });

  it('hides a column from the Columns menu', async () => {
    const { fixture, element, header } = await setup([aSummary()]);

    button(element, 'Columns')!.click();
    await fixture.whenStable();
    menuItem('Store')!.click();
    await fixture.whenStable();

    expect(header('Store')).toBeUndefined();
  });

  describe('the row menu', () => {
    it('offers the owner everything they can do with their list', async () => {
      const { openMenu } = await setup([aSummary()]);

      await openMenu('Groceries');

      expect(menuItemNames()).toEqual(['View', 'Edit', 'Share', 'Delete']);
    });

    it('offers a member to view or leave the list', async () => {
      const { openMenu } = await setup([aSummary({ yourRole: 'Member' })]);

      await openMenu('Groceries');

      expect(menuItemNames()).toEqual(['View', 'Leave']);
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
      httpMock.expectOne('api/shopping-lists/list-1').flush(aList());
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

      expect(element.textContent).toContain('2 of 2 row(s) selected');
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
      expect(element.textContent).toContain('0 of 0 row(s) selected');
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
