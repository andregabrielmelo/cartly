import { TestBed } from '@angular/core/testing';
import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { provideRouter } from '@angular/router';
import { ListsPage, PAGE_SIZE } from './lists-page';
import { ShoppingListSummary } from '../shopping-lists-model';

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
    fixture.detectChanges();
    return { fixture, httpMock, element: fixture.nativeElement as HTMLElement };
  }

  it('shows the lists with their progress and total', async () => {
    const { element } = await setup([aSummary()]);

    expect(element.textContent).toContain('Groceries');
    expect(element.textContent).toContain('1/3 items');
    expect(element.textContent).toMatch(/95[.,]00/);
    expect(element.querySelector('form[aria-label="New list"]')).not.toBeNull();
  });

  it('says when there are no lists yet', async () => {
    const { element } = await setup([]);

    expect(element.textContent).toContain('No lists yet');
  });

  it('says who shared a list that is not yours', async () => {
    const { element } = await setup([aSummary({ yourRole: 'Member', ownerName: 'Grace Hopper' })]);

    expect(element.textContent).toContain('Shared by Grace Hopper');
  });

  async function submitNewList(element: HTMLElement, currency?: string) {
    const form = element.querySelector('form[aria-label="New list"]') as HTMLFormElement;
    const name = form.querySelector('input[formcontrolname="name"]') as HTMLInputElement;
    name.value = 'Weekly';
    name.dispatchEvent(new Event('input'));
    if (currency) {
      const select = form.querySelector('select[formcontrolname="currency"]') as HTMLSelectElement;
      select.value = currency;
      select.dispatchEvent(new Event('change'));
    }
    form.dispatchEvent(new Event('submit'));
  }

  it('creates a list in BRL by default', async () => {
    const { element, httpMock } = await setup([]);

    await submitNewList(element);

    expect(httpMock.expectOne({ method: 'POST', url: 'api/shopping-lists' }).request.body).toEqual({
      name: 'Weekly',
      store: null,
      currency: 'BRL',
    });
  });

  it('creates a list in the currency chosen', async () => {
    const { element, httpMock } = await setup([]);

    await submitNewList(element, 'USD');

    expect(
      httpMock.expectOne({ method: 'POST', url: 'api/shopping-lists' }).request.body.currency,
    ).toBe('USD');
  });
});
