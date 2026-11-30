import { TestBed } from '@angular/core/testing';
import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { Router, provideRouter } from '@angular/router';
import { vi } from 'vitest';
import { ListsPage, PAGE_SIZE } from './lists-page';
import { ShoppingListSummary } from '../shopping-lists-model';
import { button, dialog, option } from '../../../shared/testing/overlay';
import { clearToasts, toastTitles } from '../../../shared/testing/toasts';
import { aList } from '../testing';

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

describe('ListsPage', () => {
  afterEach(() => clearToasts());

  async function setup(items: ShoppingListSummary[]) {
    TestBed.configureTestingModule({
      imports: [ListsPage],
      providers: [provideRouter([]), provideHttpClient(), provideHttpClientTesting()],
    });
    const fixture = TestBed.createComponent(ListsPage);
    const httpMock = TestBed.inject(HttpTestingController);
    TestBed.tick();
    httpMock
      .expectOne(`api/shopping-lists?page=1&per_page=${PAGE_SIZE}`)
      .flush({ items, page: 1, perPage: PAGE_SIZE, totalCount: items.length, totalPages: 1 });
    await fixture.whenStable();
    const element = fixture.nativeElement as HTMLElement;
    const rows = () =>
      [...element.querySelectorAll('table[aria-label="Shopping lists"] tbody tr')].map((row) =>
        [...row.querySelectorAll('td')].map((cell) => (cell.textContent ?? '').trim()),
      );
    return { fixture, httpMock, element, rows };
  }

  it('shows each list as a row with its progress and total', async () => {
    const { element, rows } = await setup([aSummary()]);

    const [name, store, inCart, total, owner] = rows()[0];
    expect(name).toBe('Groceries');
    expect(store).toBe('');
    expect(inCart).toBe('1/3');
    expect(total).toMatch(/95[.,]00/);
    expect(owner).toBe('You');
    expect(element.querySelector('a[href="/lists/list-1"]')).not.toBeNull();
  });

  it('says when there are no lists yet', async () => {
    const { rows } = await setup([]);

    expect(rows()).toEqual([['No lists yet. Create your first list.']]);
  });

  it('says who owns a list shared with the user', async () => {
    const { rows } = await setup([aSummary({ yourRole: 'Member', ownerName: 'Grace Hopper' })]);

    expect(rows()[0][4]).toBe('Grace Hopper');
  });

  it('filters the lists by name, store or owner', async () => {
    const { fixture, element, rows } = await setup([
      aSummary({ id: 'a', name: 'Groceries' }),
      aSummary({ id: 'b', name: 'Party', store: 'Atacadão' }),
    ]);
    const filter = element.querySelector<HTMLInputElement>('input[aria-label="Filter lists"]')!;

    filter.value = 'atac';
    filter.dispatchEvent(new Event('input'));
    await fixture.whenStable();
    expect(rows().map((row) => row[0])).toEqual(['Party']);

    filter.value = 'nothing like it';
    filter.dispatchEvent(new Event('input'));
    await fixture.whenStable();
    expect(rows()).toEqual([['No lists match the filter.']]);
  });

  it('sorts by the total, largest first, when its header is clicked', async () => {
    const { fixture, element, rows } = await setup([
      aSummary({ id: 'a', name: 'Small', total: 5, updatedAtUtc: '2026-11-17T13:00:00Z' }),
      aSummary({ id: 'b', name: 'Big', total: 300 }),
    ]);
    const header = [...element.querySelectorAll('th')].find((th) =>
      th.textContent?.includes('Total'),
    )!;

    header.querySelector('button')!.click();
    await fixture.whenStable();

    expect(header.getAttribute('aria-sort')).toBe('descending');
    expect(rows().map((row) => row[0])).toEqual(['Big', 'Small']);

    header.querySelector('button')!.click();
    await fixture.whenStable();

    expect(header.getAttribute('aria-sort')).toBe('ascending');
    expect(rows().map((row) => row[0])).toEqual(['Small', 'Big']);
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
    const name = open.querySelector<HTMLInputElement>('#new-list-name')!;
    name.value = 'Weekly';
    name.dispatchEvent(new Event('input'));
    if (currency) {
      open.querySelector<HTMLButtonElement>('#new-list-currency')!.click();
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
      httpMock.expectOne({ method: 'POST', url: 'api/shopping-lists' }).request.body.currency,
    ).toBe('USD');
  });

  it('keeps the dialog open with the error when the API refuses', async () => {
    const { fixture, element, httpMock } = await setup([]);
    const open = await openNewListDialog(fixture, element);

    await submitNewList(fixture, open);
    httpMock
      .expectOne({ method: 'POST', url: 'api/shopping-lists' })
      .flush({ title: 'Bad Request' }, { status: 400, statusText: 'Bad Request' });
    await fixture.whenStable();

    expect(dialog('New list')?.querySelector('[role="alert"]')?.textContent).toContain(
      'Check the name.',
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
