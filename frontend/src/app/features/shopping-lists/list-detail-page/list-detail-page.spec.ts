import { TestBed } from '@angular/core/testing';
import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { provideRouter } from '@angular/router';
import { ListDetailPage } from './list-detail-page';
import { ShoppingList } from '../shopping-lists-model';
import { aList, anItem } from '../testing';

describe('ListDetailPage', () => {
  async function setup(list: ShoppingList) {
    TestBed.configureTestingModule({
      imports: [ListDetailPage],
      providers: [provideRouter([]), provideHttpClient(), provideHttpClientTesting()],
    });
    const fixture = TestBed.createComponent(ListDetailPage);
    const httpMock = TestBed.inject(HttpTestingController);
    fixture.componentRef.setInput('id', list.id);
    TestBed.tick();
    httpMock.expectOne(`api/lists/${list.id}`).flush(list);
    await fixture.whenStable();
    fixture.detectChanges();
    const element = fixture.nativeElement as HTMLElement;
    const render = async () => {
      await fixture.whenStable();
      fixture.detectChanges();
    };
    return { fixture, httpMock, element, render };
  }

  const shopping = aList({
    budget: 50,
    totals: {
      plannedTotal: 48,
      cartTotal: 4.5,
      itemCount: 2,
      pricedItemCount: 2,
      budgetStatus: 'Near',
    },
    items: [
      anItem({ id: 'milk', name: 'Milk', category: 'Dairy', lineTotal: 4.5, state: 'InCart' }),
      anItem({ id: 'apples', name: 'Apples', category: 'Produce', position: 2, lineTotal: 43.5 }),
    ],
  });

  it('groups the items to buy by category and puts the cart at the bottom', async () => {
    const { element } = await setup(shopping);

    const headings = Array.from(element.querySelectorAll('h2, h3')).map((h) =>
      h.textContent?.trim(),
    );
    expect(headings).toEqual(['Produce', 'In the cart']);
    expect(element.textContent).toContain('Near budget');
    expect(element.querySelector('[role="progressbar"]')?.getAttribute('aria-valuenow')).toBe('96');
  });

  it('checks an item at once and keeps the server answer', async () => {
    const { element, httpMock, render } = await setup(shopping);

    (element.querySelector('#item-apples') as HTMLInputElement).click();
    await render();
    expect(element.querySelector('section[aria-label="In the cart"]')?.textContent).toContain(
      'Apples',
    );

    httpMock.expectOne('api/lists/list-1/items/apples/check').flush({
      ...shopping,
      version: 8,
      items: shopping.items.map((item) => ({ ...item, state: 'InCart' })),
    });
    await render();
    expect(element.querySelector('section[aria-label="Produce"]')).toBeNull();
    httpMock.verify();
  });

  it('undoes a refused check by loading the list again, and says why', async () => {
    const { element, httpMock, render } = await setup(shopping);

    (element.querySelector('#item-apples') as HTMLInputElement).click();
    await render();
    httpMock
      .expectOne('api/lists/list-1/items/apples/check')
      .flush({ detail: 'The list is archived.' }, { status: 409, statusText: 'Conflict' });
    TestBed.tick();
    httpMock.expectOne('api/lists/list-1').flush(shopping);
    await render();

    expect(element.querySelector('[role="alert"]')?.textContent).toContain('The list is archived.');
    expect(element.querySelector('section[aria-label="Produce"]')?.textContent).toContain('Apples');
    httpMock.verify();
  });

  it('adds an item with an id it made, before the server answers', async () => {
    const { element, httpMock, render, fixture } = await setup(aList());

    const input = element.querySelector('#new-item-name') as HTMLInputElement;
    input.value = 'Bread';
    input.dispatchEvent(new Event('input'));
    (element.querySelector('form[aria-label="Add an item"]') as HTMLFormElement).dispatchEvent(
      new Event('submit'),
    );
    await render();

    expect(fixture.nativeElement.textContent).toContain('Bread');
    const request = httpMock.expectOne('api/lists/list-1/items');
    expect(request.request.body.name).toBe('Bread');
    expect(request.request.body.itemId).toMatch(/^[0-9a-f-]{36}$/);
  });

  it('completes the trip against the version it shows', async () => {
    const { element, httpMock, render } = await setup(shopping);

    (
      Array.from(element.querySelectorAll('button')).find((b) =>
        b.textContent?.includes('Finish shopping'),
      ) as HTMLButtonElement
    ).click();
    await render();
    (
      element.querySelector('form[aria-label="Complete the trip"]') as HTMLFormElement
    ).dispatchEvent(new Event('submit'));

    const request = httpMock.expectOne('api/lists/list-1/complete');
    expect(request.request.headers.get('If-Match')).toBe('"7"');
    expect(request.request.body.carryOver).toBe(true);
    request.flush({
      list: { ...shopping, status: 'Completed', shoppedOn: '2026-11-17' },
      carryOverListId: 'list-2',
    });
    await render();

    expect(element.textContent).toContain('Shopped on 2026-11-17');
    expect(element.querySelector('a[href="/lists/list-2"]')).not.toBeNull();
  });

  it('shows a viewer the list read only, with a way to leave', async () => {
    const { element } = await setup({
      ...shopping,
      yourRole: 'Viewer',
      people: [
        { userId: 1, name: 'Ada Lovelace', role: 'Owner' },
        { userId: 2, name: 'Grace Hopper', role: 'Viewer' },
      ],
    });

    expect(element.textContent).toContain('Shared by Ada Lovelace');
    expect(element.querySelector('form[aria-label="Add an item"]')).toBeNull();
    expect((element.querySelector('#item-apples') as HTMLInputElement).disabled).toBe(true);
    const buttons = Array.from(element.querySelectorAll('button')).map((b) =>
      b.textContent?.trim(),
    );
    expect(buttons).toContain('Leave list');
    expect(buttons).not.toContain('Delete');
    expect(buttons).not.toContain('Share');
  });

  it('names who checked an item on a shared list, or a former member', async () => {
    const { element } = await setup({
      ...shopping,
      items: [
        anItem({ id: 'milk', name: 'Milk', state: 'InCart', checkedBy: 2 }),
        anItem({ id: 'eggs', name: 'Eggs', state: 'InCart', checkedBy: 9, position: 2 }),
      ],
      people: [
        { userId: 1, name: 'Ada Lovelace', role: 'Owner' },
        { userId: 2, name: 'Grace Hopper', role: 'Editor' },
      ],
    });

    expect(element.textContent).toContain('by Grace Hopper');
    expect(element.textContent).toContain('by a former member');
  });
});
