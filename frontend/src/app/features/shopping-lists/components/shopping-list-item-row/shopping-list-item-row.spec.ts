import { TestBed } from '@angular/core/testing';
import { ShoppingListItemRow } from './shopping-list-item-row';
import type { ShoppingList, ShoppingListItem } from '../../types/shopping-lists-model';
import { aList, anItem } from '../../testing/shopping-lists-testing';
import { button, menuItem } from '../../../../shared/testing/overlay';

describe('ShoppingListItemRow', () => {
  async function render(item: ShoppingListItem, list: ShoppingList = aList({ items: [item] })) {
    const fixture = TestBed.createComponent(ShoppingListItemRow);
    fixture.componentRef.setInput('item', item);
    fixture.componentRef.setInput('list', list);
    await fixture.whenStable();
    const element = fixture.nativeElement as HTMLElement;
    const text = () => element.textContent.replace(/\s+/g, ' ').trim();
    return { fixture, element, text, row: fixture.componentInstance };
  }

  const potatoes = anItem({
    id: 'potatoes',
    name: 'Potatoes',
    note: 'Washed',
    quantity: 2.083,
    unit: 'Kilogram',
    unitPrice: 5.99,
    lineTotal: 12.48,
  });

  it('shows the item as a receipt line, with its total', async () => {
    const { text } = await render(potatoes);

    expect(text()).toContain('Potatoes');
    expect(text()).toContain('Washed');
    expect(text()).toMatch(/2\.083 kg × R\$\s?5[.,]99\/kg/);
    expect(text()).toMatch(/R\$\s?12[.,]48/);
  });

  it('labels its checkbox with the item, and says when it was toggled', async () => {
    const { element, row } = await render(potatoes);
    const toggled: string[] = [];
    row.toggled.subscribe((item) => toggled.push(item.id));

    expect(element.querySelector('label[for="item-potatoes"]')?.textContent.trim()).toBe(
      'Potatoes in the cart',
    );
    element.querySelector<HTMLInputElement>('#item-potatoes')!.click();

    expect(toggled).toEqual(['potatoes']);
  });

  it('asks to edit from its name, and to edit or remove from its menu', async () => {
    const { fixture, element, row } = await render(potatoes);
    const asked: string[] = [];
    row.edit.subscribe(() => asked.push('edit'));
    row.remove.subscribe(() => asked.push('remove'));

    button(element, 'Edit Potatoes')!.click();
    button(element, 'Actions for Potatoes')!.click();
    await fixture.whenStable();
    menuItem('Remove')!.click();

    expect(asked).toEqual(['edit', 'remove']);
  });

  it('says who put it in the cart only on a shared list', async () => {
    const checked = anItem({ id: 'milk', name: 'Milk', isChecked: true, checkedBy: 2 });
    const shared = aList({
      items: [checked],
      members: [
        { userId: 2, joinedAtUtc: '2026-11-17T12:00:00Z', user: { id: 2, name: 'Grace Hopper' } },
      ],
    });

    expect((await render(checked, shared)).text()).toContain('by Grace Hopper');
    TestBed.resetTestingModule();
    expect((await render(checked)).text()).not.toContain('by ');
  });
});
