import {
  isOwner,
  personName,
  withKnownUsers,
  currencyDigits,
  formatUpdated,
  lineTotalFor,
  newItemId,
  splitByChecked,
  unitPriceFor,
} from './shopping-lists-model';
import { aList, anItem } from './testing';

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

  describe('the people on a list', () => {
    const grace = { id: 2, name: 'Grace Hopper' };
    const shared = aList({
      members: [{ userId: 2, joinedAtUtc: '2026-11-17T12:00:00Z', user: grace }],
    });

    it("tells the owner from the members by the list's ownerId", () => {
      expect(isOwner(shared, 1)).toBe(true);
      expect(isOwner(shared, 2)).toBe(false);
      expect(isOwner(shared, undefined)).toBe(false);
    });

    it('names the owner, a member, and someone no longer on the list', () => {
      expect(personName(shared, 1)).toBe('Ada Lovelace');
      expect(personName(shared, 2)).toBe('Grace Hopper');
      expect(personName(shared, 9)).toBe('a former member');
      expect(personName({ ...shared, owner: null, members: [] }, 1)).toBe('the owner');
    });

    it('keeps the names it knows when a write answers without them', () => {
      const answer = aList({
        owner: null,
        members: [
          { userId: 2, joinedAtUtc: '2026-11-17T12:00:00Z', user: null },
          { userId: 3, joinedAtUtc: '2026-11-18T12:00:00Z', user: null },
        ],
      });

      const shown = withKnownUsers(answer, shared);

      expect(shown.owner).toEqual({ id: 1, name: 'Ada Lovelace' });
      expect(shown.members.map((member) => member.user)).toEqual([grace, null]);
      expect(personName(shown, 3)).toBe('a member');
    });
  });

  describe('formatUpdated', () => {
    const now = Date.parse('2026-11-17T12:00:00Z');
    const relative = new Intl.RelativeTimeFormat(undefined, { numeric: 'auto' });

    it('says now for under a minute ago', () => {
      expect(formatUpdated('2026-11-17T11:59:30Z', now)).toBe(relative.format(0, 'second'));
    });

    it('counts minutes, hours and days', () => {
      expect(formatUpdated('2026-11-17T11:55:00Z', now)).toBe(relative.format(-5, 'minute'));
      expect(formatUpdated('2026-11-17T09:00:00Z', now)).toBe(relative.format(-3, 'hour'));
      expect(formatUpdated('2026-11-16T12:00:00Z', now)).toBe(relative.format(-1, 'day'));
    });

    it('gives the date from a week ago on', () => {
      expect(formatUpdated('2026-11-01T12:00:00Z', now)).toBe(
        new Date('2026-11-01T12:00:00Z').toLocaleDateString(),
      );
    });
  });
});
