import { signal } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { provideRouter } from '@angular/router';
import { ListDetailPage } from './list-detail-page';
import { ShoppingList } from '../shopping-lists-model';
import { aList, anItem } from '../testing';
import { CurrentUserService } from '../../../core/auth/current-user-service';

describe('ListDetailPage', () => {
  /** Opens `list` as the signed-in user `userId` (1, the owner of `aList()`, by default). */
  async function setup(list: ShoppingList, userId = 1) {
    TestBed.configureTestingModule({
      imports: [ListDetailPage],
      providers: [
        provideRouter([]),
        provideHttpClient(),
        provideHttpClientTesting(),
        {
          provide: CurrentUserService,
          useValue: {
            profile: signal({ id: userId, name: 'Someone', email: '', permissions: [] }),
          },
        },
      ],
    });
    const fixture = TestBed.createComponent(ListDetailPage);
    const httpMock = TestBed.inject(HttpTestingController);
    fixture.componentRef.setInput('id', list.id);
    TestBed.tick();
    httpMock.expectOne(`api/shopping-lists/${list.id}`).flush(list);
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
    totals: { total: 48, cartTotal: 4.5, itemCount: 2, pricedItemCount: 2 },
    items: [
      anItem({ id: 'milk', name: 'Milk', lineTotal: 4.5, isChecked: true }),
      anItem({ id: 'apples', name: 'Apples', lineTotal: 43.5 }),
    ],
  });

  it('shows the items to buy, the cart at the bottom, and the totals', async () => {
    const { element } = await setup(shopping);

    expect(element.querySelector('section[aria-label="To buy"]')?.textContent).toContain('Apples');
    expect(element.querySelector('section[aria-label="In the cart"]')?.textContent).toContain(
      'Milk',
    );
    const totals = element.querySelector('section[aria-label="Totals"]')?.textContent ?? '';
    expect(totals).toMatch(/48[.,]00/);
    expect(totals).toMatch(/4[.,]50/);
  });

  it('checks an item at once and keeps the server answer', async () => {
    const { element, httpMock, render } = await setup(shopping);

    (element.querySelector('#item-apples') as HTMLInputElement).click();
    await render();
    expect(element.querySelector('section[aria-label="In the cart"]')?.textContent).toContain(
      'Apples',
    );

    const check = httpMock.expectOne('api/shopping-lists/list-1/items/apples');
    expect(check.request.body).toEqual({ checked: true });
    check.flush({
      ...shopping,
      version: 8,
      items: shopping.items.map((item) => ({ ...item, isChecked: true })),
    });
    await render();
    expect(element.querySelector('section[aria-label="To buy"]')).toBeNull();
    httpMock.verify();
  });

  it('undoes a refused check by loading the list again, and says why', async () => {
    const { element, httpMock, render } = await setup(shopping);

    (element.querySelector('#item-apples') as HTMLInputElement).click();
    await render();
    httpMock
      .expectOne('api/shopping-lists/list-1/items/apples')
      .flush(
        { detail: 'The list changed at the same time.' },
        { status: 409, statusText: 'Conflict' },
      );
    TestBed.tick();
    httpMock.expectOne('api/shopping-lists/list-1').flush(shopping);
    await render();

    expect(element.querySelector('[role="alert"]')?.textContent).toContain(
      'The list changed at the same time.',
    );
    expect(element.querySelector('section[aria-label="To buy"]')?.textContent).toContain('Apples');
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
    const request = httpMock.expectOne('api/shopping-lists/list-1/items');
    expect(request.request.body.name).toBe('Bread');
    expect(request.request.body.itemId).toMatch(/^[0-9a-f-]{36}$/);
  });

  it('lets a member change items and leave, but not manage the list', async () => {
    const { element } = await setup(
      {
        ...shopping,
        members: [
          { userId: 2, joinedAtUtc: '2026-11-17T12:00:00Z', user: { id: 2, name: 'Grace Hopper' } },
        ],
      },
      2,
    );

    expect(element.textContent).toContain('Shared by Ada Lovelace');
    expect(element.querySelector('form[aria-label="Add an item"]')).not.toBeNull();
    expect((element.querySelector('#item-apples') as HTMLInputElement).disabled).toBe(false);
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
        anItem({ id: 'milk', name: 'Milk', isChecked: true, checkedBy: 2 }),
        anItem({ id: 'eggs', name: 'Eggs', isChecked: true, checkedBy: 9 }),
      ],
      members: [
        { userId: 2, joinedAtUtc: '2026-11-17T12:00:00Z', user: { id: 2, name: 'Grace Hopper' } },
      ],
    });

    expect(element.textContent).toContain('by Grace Hopper');
    expect(element.textContent).toContain('by a former member');
  });

  describe('the item editor', () => {
    const priced = aList({
      items: [anItem({ id: 'eggs', name: 'Eggs', quantity: 3, unit: 'Piece' })],
    });

    async function openEditor() {
      const page = await setup(priced);
      (page.element.querySelector('[aria-label="Edit Eggs"]') as HTMLButtonElement).click();
      await page.render();
      const field = (name: string) =>
        page.element.querySelector(
          `form[aria-label="Edit Eggs"] [formControlName="${name}"]`,
        ) as HTMLInputElement;
      const type = async (name: string, value: string) => {
        field(name).value = value;
        field(name).dispatchEvent(new Event('input'));
        await page.render();
      };
      return { ...page, field, type };
    }

    it('fills the total from the unit price and the quantity', async () => {
      const { field, type } = await openEditor();

      await type('unitPrice', '5');

      expect(field('total').value).toBe('15');
    });

    it('fills the unit price from a total', async () => {
      const { field, type } = await openEditor();

      await type('total', '15');

      expect(field('unitPrice').value).toBe('5');
    });

    it('rounds a unit price that does not divide evenly to the currency', async () => {
      const { field, type } = await openEditor();

      await type('total', '10');

      expect(field('unitPrice').value).toBe('3.33');
    });

    it('updates the total when the quantity changes', async () => {
      const { field, type } = await openEditor();
      await type('unitPrice', '5');

      await type('quantity', '4');

      expect(field('total').value).toBe('20');
    });

    it('saves only the unit price', async () => {
      const { element, httpMock, type } = await openEditor();
      await type('total', '15');

      (element.querySelector('form[aria-label="Edit Eggs"]') as HTMLFormElement).dispatchEvent(
        new Event('submit'),
      );

      const request = httpMock.expectOne('api/shopping-lists/list-1/items/eggs');
      expect(request.request.method).toBe('PATCH');
      expect(request.request.body).toEqual({ unitPrice: 5 });
    });

    it('shows a priced item as a receipt line', async () => {
      const { element } = await setup(
        aList({
          items: [
            anItem({
              id: 'potatoes',
              name: 'Potatoes',
              quantity: 2.083,
              unit: 'Kilogram',
              unitPrice: 5.99,
              lineTotal: 12.48,
            }),
          ],
        }),
      );

      const text = element.querySelector('section[aria-label="To buy"]')?.textContent ?? '';
      expect(text).toMatch(/2\.083 kg × R\$\s?5[.,]99\/kg = R\$\s?12[.,]48/);
    });
  });
});
