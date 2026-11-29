import { newItemId, splitByChecked } from './shopping-lists-model';
import { anItem } from './testing';

describe('shopping lists model', () => {
  it('puts the items still to buy first and the ones in the cart after, keeping their order', () => {
    const { toBuy, inCart } = splitByChecked([
      anItem({ id: 'a', name: 'Soap' }),
      anItem({ id: 'b', name: 'Milk', isChecked: true }),
      anItem({ id: 'c', name: 'Apples' }),
    ]);

    expect(toBuy.map((item) => item.name)).toEqual(['Soap', 'Apples']);
    expect(inCart.map((item) => item.name)).toEqual(['Milk']);
  });

  it('makes version 7 UUIDs that start with the time', () => {
    const id = newItemId(Date.UTC(2026, 10, 17));

    expect(id).toMatch(/^[0-9a-f]{8}-[0-9a-f]{4}-7[0-9a-f]{3}-[89ab][0-9a-f]{3}-[0-9a-f]{12}$/);
    expect(id.startsWith(Date.UTC(2026, 10, 17).toString(16).padStart(12, '0').slice(0, 8))).toBe(
      true,
    );
  });
});
