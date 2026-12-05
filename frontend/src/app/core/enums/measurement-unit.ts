/**
 * The units a quantity is measured in; a unit price is the price of one of them. Mirrors the
 * backend's Cartly.Core.Enumerations.MeasurementUnit, which the API sends by name. How each is
 * shown is in core/constants/measurement-units.ts.
 */
export const MeasurementUnit = {
  Piece: 'Piece',
  Pack: 'Pack',
  Kilogram: 'Kilogram',
  Gram: 'Gram',
  Liter: 'Liter',
  Milliliter: 'Milliliter',
} as const;

export type MeasurementUnit = (typeof MeasurementUnit)[keyof typeof MeasurementUnit];

const names: readonly unknown[] = Object.values(MeasurementUnit);

/** Whether a value from the API (a plain string there) is a known unit. */
export function isMeasurementUnit(value: unknown): value is MeasurementUnit {
  return names.includes(value);
}
