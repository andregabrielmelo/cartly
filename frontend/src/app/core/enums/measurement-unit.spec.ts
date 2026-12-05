import { MeasurementUnit, isMeasurementUnit } from './measurement-unit';

describe('isMeasurementUnit', () => {
  it('accepts every unit the API sends, by name', () => {
    for (const unit of Object.values(MeasurementUnit)) {
      expect(isMeasurementUnit(unit)).toBe(true);
    }
  });

  it('rejects anything else', () => {
    expect(isMeasurementUnit('kg')).toBe(false);
    expect(isMeasurementUnit('kilogram')).toBe(false);
    expect(isMeasurementUnit('')).toBe(false);
    expect(isMeasurementUnit(null)).toBe(false);
    expect(isMeasurementUnit(undefined)).toBe(false);
  });
});
