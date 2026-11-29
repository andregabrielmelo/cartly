import { groupUnchecked, localToday, newItemId } from './shopping-lists-model';
import { anItem } from './testing';

describe('shopping lists model', () => {
  it('groups the items to buy by category in store order, leaving checked ones out', () => {
    const groups = groupUnchecked([
      anItem({ id: 'a', name: 'Soap', category: 'Household', position: 1 }),
      anItem({ id: 'b', name: 'Apples', category: 'Produce', position: 3 }),
      anItem({ id: 'c', name: 'Pears', category: 'Produce', position: 2 }),
      anItem({ id: 'd', name: 'Milk', category: 'Dairy', state: 'InCart' }),
    ]);

    expect(groups.map((group) => group.category)).toEqual(['Produce', 'Household']);
    expect(groups[0].items.map((item) => item.name)).toEqual(['Pears', 'Apples']);
  });

  it('makes version 7 UUIDs that start with the time', () => {
    const id = newItemId(Date.UTC(2026, 10, 17));

    expect(id).toMatch(/^[0-9a-f]{8}-[0-9a-f]{4}-7[0-9a-f]{3}-[89ab][0-9a-f]{3}-[0-9a-f]{12}$/);
    expect(id.startsWith(Date.UTC(2026, 10, 17).toString(16).padStart(12, '0').slice(0, 8))).toBe(
      true,
    );
  });

  it('formats the local date as the API expects', () => {
    expect(localToday(new Date(2026, 0, 5, 23, 30))).toBe('2026-01-05');
  });
});
