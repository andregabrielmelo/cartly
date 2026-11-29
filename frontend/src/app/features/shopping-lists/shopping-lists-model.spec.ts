import {
  currencyDigits,
  lineTotalFor,
  newItemId,
  splitByChecked,
  unitPriceFor,
} from './shopping-lists-model';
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

  it('multiplies a unit price by the quantity, rounded to the currency, as a receipt does', () => {
    expect(lineTotalFor(5, 3, 'BRL')).toBe(15);
    expect(lineTotalFor(5.99, 2.083, 'BRL')).toBe(12.48);
    expect(lineTotalFor(0.25, 0.5, 'BRL')).toBe(0.13);
    expect(lineTotalFor(3.5, null, 'BRL')).toBe(3.5);
  });

  it('divides a total by the quantity for the unit price, rounded to the currency', () => {
    expect(unitPriceFor(15, 3, 'BRL')).toBe(5);
    expect(unitPriceFor(10, 3, 'BRL')).toBe(3.33);
    expect(unitPriceFor(10, null, 'BRL')).toBe(10);
  });

  it('takes the rounding digits from the currency, not a fixed 2', () => {
    expect(currencyDigits('BRL')).toBe(2);
    expect(currencyDigits('JPY')).toBe(0);
    expect(unitPriceFor(1000, 3, 'JPY')).toBe(333);
  });
});
