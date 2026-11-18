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
    budget: 100,
    status: 'Active',
    updatedAtUtc: '2026-11-17T12:00:00Z',
    shoppedOn: null,
    itemCount: 3,
    checkedItemCount: 1,
    pricedItemCount: 3,
    plannedTotal: 95,
    cartTotal: 10,
    budgetStatus: 'Near',
    yourRole: 'Owner',
    ownerName: 'Ada Lovelace',
    ...overrides,
  };
}

describe('ListsPage', () => {
  async function setup(status: string | undefined, items: ShoppingListSummary[]) {
    TestBed.configureTestingModule({
      imports: [ListsPage],
      providers: [provideRouter([]), provideHttpClient(), provideHttpClientTesting()],
    });
    const fixture = TestBed.createComponent(ListsPage);
    const httpMock = TestBed.inject(HttpTestingController);
    if (status !== undefined) {
      fixture.componentRef.setInput('status', status);
    }
    TestBed.tick();
    const expected = status === 'Completed' ? 'Completed' : 'Active';
    httpMock
      .expectOne(`api/lists?status=${expected}&ownership=all&page=1&per_page=${PAGE_SIZE}`)
      .flush({ items, page: 1, perPage: PAGE_SIZE, totalCount: items.length, totalPages: 1 });
    await fixture.whenStable();
    fixture.detectChanges();
    return { fixture, httpMock, element: fixture.nativeElement as HTMLElement };
  }

  it('shows the active lists with their progress and a budget warning', async () => {
    const { element } = await setup(undefined, [aSummary()]);

    expect(element.textContent).toContain('Groceries');
    expect(element.textContent).toContain('1/3 items');
    expect(element.textContent).toContain('Near budget');
    expect(element.querySelector('form[aria-label="New list"]')).not.toBeNull();
  });

  it('shows the history with its total and a way to shop again', async () => {
    const { element } = await setup('Completed', [
      aSummary({ status: 'Completed', shoppedOn: '2026-11-10', plannedTotal: 40 }),
      aSummary({ id: 'list-2', status: 'Completed', shoppedOn: '2026-11-03', plannedTotal: 60 }),
    ]);

    expect(element.textContent).toContain('2026-11-10');
    expect(element.textContent).toContain('Spent in these trips');
    expect(element.textContent).toMatch(/100[.,]00/);
    expect(element.textContent).toContain('Shop again');
    expect(element.querySelector('form[aria-label="New list"]')).toBeNull();
  });

  it('treats an unknown status as the active lists', async () => {
    const { element } = await setup('Lost', []);

    expect(element.textContent).toContain('No lists yet');
  });

  it('says who shared a list that is not yours', async () => {
    const { element } = await setup(undefined, [
      aSummary({ yourRole: 'Editor', ownerName: 'Grace Hopper' }),
    ]);

    expect(element.textContent).toContain('Shared by Grace Hopper');
  });
});
