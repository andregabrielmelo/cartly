import { MeasurementUnit } from '../enums/measurement-unit';
import {
  MEASUREMENT_UNITS,
  MEASUREMENT_UNIT_TEXT,
  unitLabel,
  unitPer,
  unitSymbol,
} from './measurement-units';

describe('measurement units', () => {
  it('lists every unit, in the order pickers show them', () => {
    expect(MEASUREMENT_UNITS).toEqual(['Piece', 'Pack', 'Kilogram', 'Gram', 'Liter', 'Milliliter']);
  });

  it('has a name, a symbol and a "per" text for every unit', () => {
    for (const unit of Object.values(MeasurementUnit)) {
      const text = MEASUREMENT_UNIT_TEXT[unit];
      expect(text.label).not.toBe('');
      expect(text.symbol).not.toBe('');
      expect(text.per).not.toBe('');
    }
  });

  it('names a unit in full for pickers, and by symbol for receipts', () => {
    expect(unitLabel('Kilogram')).toBe('Kilogram');
    expect(unitSymbol('Kilogram')).toBe('kg');
    expect(unitPer('Kilogram')).toBe('kg');
    expect(unitLabel('Liter')).toBe('Liter');
    expect(unitSymbol('Liter')).toBe('l');
    expect(unitPer('Liter')).toBe('liter');
  });

  it('shows nothing for a missing or unknown unit, and prices it per piece', () => {
    for (const unit of [null, undefined, '', 'Bushel']) {
      expect(unitLabel(unit)).toBe('');
      expect(unitSymbol(unit)).toBe('');
      expect(unitPer(unit)).toBe('piece');
    }
  });
});
