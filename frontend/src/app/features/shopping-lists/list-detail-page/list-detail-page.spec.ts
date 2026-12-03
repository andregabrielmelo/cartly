import { signal } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { Router, provideRouter } from '@angular/router';
import { vi } from 'vitest';
import { ListDetailPage } from './list-detail-page';
import { ShoppingList } from '../shopping-lists-model';
import { aList, anItem } from '../testing';
import { CurrentUserService } from '../../../core/auth/current-user-service';
import { button, dialog, menuItem, menuItemNames } from '../../../shared/testing/overlay';
import { clearToasts, toastTitles } from '../../../shared/testing/toasts';

describe('ListDetailPage', () => {
  afterEach(() => clearToasts());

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
    const element = fixture.nativeElement as HTMLElement;
    const render = () => fixture.whenStable();
    /** The rows of the table with this accessible name, as their cells' text. */
    const rows = (table: string) =>
      [...element.querySelectorAll(`table[aria-label="${table}"] tbody tr`)].map((row) =>
        [...row.querySelectorAll('td')].map((cell) => (cell.textContent ?? '').trim()),
      );
    const table = (name: string) => element.querySelector(`table[aria-label="${name}"]`);
    /** Opens the "…" menu of the item named `name`. */
    const openItemMenu = async (name: string) => {
      button(element, `Actions for ${name}`)!.click();
      await render();
    };
    return { fixture, httpMock, element, render, rows, table, openItemMenu };
  }

  const shopping = aList({
    totals: { total: 48, cartTotal: 4.5, itemCount: 2, pricedItemCount: 2 },
    items: [
      anItem({ id: 'milk', name: 'Milk', lineTotal: 4.5, isChecked: true }),
      anItem({ id: 'apples', name: 'Apples', lineTotal: 43.5 }),
    ],
  });

  it('shows the items to buy, the cart below, and the totals', async () => {
    const { element, rows } = await setup(shopping);

    expect(rows('To buy').map((row) => row[1])).toEqual(['Apples']);
    expect(rows('In the cart').map((row) => row[1])).toEqual(['Milk']);
    const totals = element.querySelector('section[aria-label="Totals"]')?.textContent ?? '';
    expect(totals).toMatch(/48[.,]00/);
    expect(totals).toMatch(/4[.,]50/);
  });

  it('goes back to the lists', async () => {
    const { element } = await setup(shopping);

    const back = element.querySelector('a[aria-label="Back to lists"]');
    expect(back?.getAttribute('href')).toBe('/lists');
  });

  it('shows a priced item as a receipt does', async () => {
    const { rows } = await setup(
      aList({
        items: [
          anItem({
            id: 'potatoes',
            name: 'Potatoes',
            note: 'Washed',
            quantity: 2.083,
            unit: 'Kilogram',
            unitPrice: 5.99,
            lineTotal: 12.48,
          }),
        ],
      }),
    );

    const [, item, quantity, unitPrice, total] = rows('To buy')[0];
    expect(item).toMatch(/Potatoes\s+Washed/);
    expect(quantity).toBe('2.083 kg');
    expect(unitPrice).toMatch(/R\$\s?5[.,]99\/kg/);
    expect(total).toMatch(/R\$\s?12[.,]48/);
  });

  it('says when the list is empty', async () => {
    const { rows, table } = await setup(aList());

    expect(rows('To buy')).toEqual([['The list is empty. Add your first item.']]);
    expect(table('In the cart')).toBeNull();
  });

  it('checks an item at once and keeps the server answer', async () => {
    const { element, httpMock, render, rows, table } = await setup(shopping);

    (element.querySelector('#item-apples') as HTMLInputElement).click();
    await render();
    expect(rows('In the cart').map((row) => row[1])).toEqual(['Milk', 'Apples']);

    const check = httpMock.expectOne('api/shopping-lists/list-1/items/apples');
    expect(check.request.body).toEqual({ checked: true });
    check.flush({
      ...shopping,
      version: 8,
      items: shopping.items.map((item) => ({ ...item, isChecked: true })),
    });
    await render();
    expect(rows('To buy')).toEqual([['Everything is in the cart.']]);
    expect(table('In the cart')).not.toBeNull();
    httpMock.verify();
  });

  it('undoes a refused check by loading the list again, and says why', async () => {
    const { element, httpMock, render, rows } = await setup(shopping);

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
    expect(rows('To buy').map((row) => row[1])).toEqual(['Apples']);
    httpMock.verify();
  });

  it('removes an item from its menu', async () => {
    const { httpMock, render, rows, openItemMenu } = await setup(shopping);

    await openItemMenu('Apples');
    expect(menuItemNames()).toEqual(['Edit', 'Remove']);
    menuItem('Remove')!.click();
    await render();

    expect(rows('To buy')).toEqual([['Everything is in the cart.']]);
    const request = httpMock.expectOne('api/shopping-lists/list-1/items/apples');
    expect(request.request.method).toBe('DELETE');
    request.flush({ ...shopping, items: [shopping.items[0]] });
    await render();
    expect(toastTitles()).toEqual(['Removed Apples']);
  });

  describe('adding an item', () => {
    async function openAddDialog() {
      const page = await setup(aList());
      button(page.element, 'Add item')!.click();
      await page.render();
      const open = dialog('Add item')!;
      const type = async (id: string, value: string) => {
        const input = open.querySelector<HTMLInputElement>(`#${id}`)!;
        input.value = value;
        input.dispatchEvent(new Event('input'));
        await page.render();
      };
      const submit = () =>
        open.querySelector('form[aria-label="Add item"]')!.dispatchEvent(new Event('submit'));
      return { ...page, open, type, submit };
    }

    it('sends every field, with an id it made', async () => {
      const { httpMock, type, submit } = await openAddDialog();
      await type('item-name', 'Bread');
      await type('item-note', 'Whole grain');
      await type('item-quantity', '2');
      await type('item-unit-price', '7.5');

      submit();

      const request = httpMock.expectOne('api/shopping-lists/list-1/items');
      expect(request.request.body).toEqual({
        itemId: expect.stringMatching(/^[0-9a-f-]{36}$/),
        name: 'Bread',
        note: 'Whole grain',
        quantity: 2,
        unit: 'Piece',
        unitPrice: 7.5,
      });
    });

    it('sends only the name when that is all there is', async () => {
      const { httpMock, type, submit } = await openAddDialog();
      await type('item-name', 'Bread');

      submit();

      expect(httpMock.expectOne('api/shopping-lists/list-1/items').request.body).toEqual({
        itemId: expect.any(String),
        name: 'Bread',
        note: null,
        quantity: null,
        unit: null,
        unitPrice: null,
      });
    });

    it('closes and shows the list the API answered with', async () => {
      const { httpMock, type, submit, render, rows } = await openAddDialog();
      await type('item-name', 'Bread');

      submit();
      httpMock
        .expectOne('api/shopping-lists/list-1/items')
        .flush(aList({ items: [anItem({ id: 'bread', name: 'Bread' })] }));
      await render();

      expect(dialog('Add item')).toBeUndefined();
      expect(rows('To buy').map((row) => row[1])).toEqual(['Bread']);
      expect(toastTitles()).toEqual(['Added Bread']);
    });

    it('keeps the dialog open with the reason when the API refuses', async () => {
      const { httpMock, type, submit, render } = await openAddDialog();
      await type('item-name', 'Bread');

      submit();
      httpMock
        .expectOne('api/shopping-lists/list-1/items')
        .flush({}, { status: 400, statusText: 'Bad Request' });
      TestBed.tick();
      httpMock.expectOne('api/shopping-lists/list-1').flush(aList());
      await render();

      expect(dialog('Add item')?.querySelector('[role="alert"]')?.textContent).toContain(
        'Check the values and try again.',
      );
    });

    it('asks for a name before sending anything', async () => {
      const { httpMock, submit, render, open } = await openAddDialog();

      submit();
      await render();

      httpMock.expectNone('api/shopping-lists/list-1/items');
      expect(open.textContent).toContain('Give the item a name.');
    });
  });

  describe('editing an item', () => {
    const priced = aList({
      items: [anItem({ id: 'eggs', name: 'Eggs', quantity: 3, unit: 'Piece' })],
    });

    async function openEditor() {
      const page = await setup(priced);
      await page.openItemMenu('Eggs');
      menuItem('Edit')!.click();
      await page.render();
      const open = dialog('Edit item')!;
      const field = (id: string) => open.querySelector<HTMLInputElement>(`#${id}`)!;
      const type = async (id: string, value: string) => {
        field(id).value = value;
        field(id).dispatchEvent(new Event('input'));
        await page.render();
      };
      return { ...page, open, field, type };
    }

    it('starts from the item', async () => {
      const { field } = await openEditor();

      expect(field('item-name').value).toBe('Eggs');
      expect(field('item-quantity').value).toBe('3');
    });

    it('fills the total from the unit price and the quantity', async () => {
      const { field, type } = await openEditor();

      await type('item-unit-price', '5');

      expect(field('item-total').value).toBe('15');
    });

    it('fills the unit price from a total', async () => {
      const { field, type } = await openEditor();

      await type('item-total', '15');

      expect(field('item-unit-price').value).toBe('5');
    });

    it('rounds a unit price that does not divide evenly to the currency', async () => {
      const { field, type } = await openEditor();

      await type('item-total', '10');

      expect(field('item-unit-price').value).toBe('3.33');
    });

    it('updates the total when the quantity changes', async () => {
      const { field, type } = await openEditor();
      await type('item-unit-price', '5');

      await type('item-quantity', '4');

      expect(field('item-total').value).toBe('20');
    });

    it('saves only what changed', async () => {
      const { open, httpMock, type } = await openEditor();
      await type('item-total', '15');

      open.querySelector('form[aria-label="Edit item"]')!.dispatchEvent(new Event('submit'));

      const request = httpMock.expectOne('api/shopping-lists/list-1/items/eggs');
      expect(request.request.method).toBe('PATCH');
      expect(request.request.body).toEqual({ unitPrice: 5 });
    });

    it('closes without a request when nothing changed', async () => {
      const { open, httpMock, render } = await openEditor();

      open.querySelector('form[aria-label="Edit item"]')!.dispatchEvent(new Event('submit'));
      await render();

      httpMock.expectNone('api/shopping-lists/list-1/items/eggs');
      expect(dialog('Edit item')).toBeUndefined();
    });
  });

  describe('as the owner', () => {
    async function openListMenu() {
      const page = await setup(shopping);
      button(page.element, 'More list actions')!.click();
      await page.render();
      return page;
    }

    it('offers the settings and deleting in the list menu', async () => {
      await openListMenu();

      expect(menuItemNames()).toEqual(['List settings', 'Delete list']);
    });

    it('saves the settings with the list version', async () => {
      const { httpMock, render } = await openListMenu();
      menuItem('List settings')!.click();
      await render();
      const open = dialog('List settings')!;
      const name = open.querySelector<HTMLInputElement>('#list-name')!;
      name.value = 'Party';
      name.dispatchEvent(new Event('input'));

      open.querySelector('form[aria-label="List settings"]')!.dispatchEvent(new Event('submit'));

      const request = httpMock.expectOne('api/shopping-lists/list-1');
      expect(request.request.method).toBe('PATCH');
      expect(request.request.body).toEqual({ name: 'Party', store: 'Market', clearStore: false });
      expect(request.request.headers.get('If-Match')).toBe(`"${shopping.version}"`);
    });

    it('deletes the list only once confirmed', async () => {
      const { httpMock, render } = await openListMenu();
      const navigate = vi.spyOn(TestBed.inject(Router), 'navigate').mockResolvedValue(true);

      menuItem('Delete list')!.click();
      await render();
      httpMock.expectNone({ method: 'DELETE', url: 'api/shopping-lists/list-1' });
      const confirm = dialog(`Delete ${shopping.name}?`)!;
      button(confirm, 'Delete list')!.click();
      httpMock.expectOne({ method: 'DELETE', url: 'api/shopping-lists/list-1' }).flush(null);
      await render();

      expect(navigate).toHaveBeenCalledWith(['/lists']);
      expect(toastTitles()).toEqual([`Deleted ${shopping.name}`]);
    });

    it('shares the list in a dialog', async () => {
      const { fixture, element, httpMock } = await setup(shopping);

      button(element, 'Share')!.click();
      fixture.detectChanges();
      httpMock.expectOne('api/shopping-lists/list-1/invitations').flush([]);
      await fixture.whenStable();

      const share = dialog(`Share ${shopping.name}`);
      expect(share?.querySelector('form[aria-label="Invite"]')).not.toBeNull();
    });
  });

  describe('as a member', () => {
    const shared = {
      ...shopping,
      members: [
        { userId: 2, joinedAtUtc: '2026-11-17T12:00:00Z', user: { id: 2, name: 'Grace Hopper' } },
      ],
    };

    it('changes items and leaves, but does not manage the list', async () => {
      const { element } = await setup(shared, 2);

      expect(element.textContent).toContain('Shared by Ada Lovelace');
      expect(button(element, 'Add item')).toBeDefined();
      expect((element.querySelector('#item-apples') as HTMLInputElement).disabled).toBe(false);
      expect(button(element, 'Leave list')).toBeDefined();
      expect(button(element, 'Share')).toBeUndefined();
      expect(button(element, 'More list actions')).toBeUndefined();
    });

    it('leaves only once confirmed', async () => {
      const { element, httpMock, render } = await setup(shared, 2);
      const navigate = vi.spyOn(TestBed.inject(Router), 'navigate').mockResolvedValue(true);

      button(element, 'Leave list')!.click();
      await render();
      httpMock.expectNone('api/shopping-lists/list-1/members/me');
      button(dialog(`Leave ${shared.name}?`)!, 'Leave list')!.click();
      httpMock.expectOne('api/shopping-lists/list-1/members/me').flush(null);
      await render();

      expect(navigate).toHaveBeenCalledWith(['/lists']);
    });
  });

  it('names who checked an item on a shared list, or a former member', async () => {
    const { rows } = await setup({
      ...shopping,
      items: [
        anItem({ id: 'milk', name: 'Milk', isChecked: true, checkedBy: 2 }),
        anItem({ id: 'eggs', name: 'Eggs', isChecked: true, checkedBy: 9 }),
      ],
      members: [
        { userId: 2, joinedAtUtc: '2026-11-17T12:00:00Z', user: { id: 2, name: 'Grace Hopper' } },
      ],
    });

    const who = rows('In the cart').map((row) => row[5]);
    expect(who).toEqual(['Grace Hopper', 'a former member']);
  });
});
