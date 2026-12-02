import { MeasurementUnit, isMeasurementUnit } from '../enums/measurement-unit';

/** How a unit is shown. */
export interface MeasurementUnitText {
  /** Its readable name, for pickers: "Kilogram". */
  readonly label: string;
  /** Its abbreviation, as a receipt prints it: "2.083 kg", "R$ 5.99/kg". */
  readonly symbol: string;
  /** What one of it is called after "Price per": "kg", "piece", "liter". */
  readonly per: string;
}

/** Every unit's text; a unit added to MeasurementUnit without one doesn't compile. */
export const MEASUREMENT_UNIT_TEXT = {
  Piece: { label: 'Piece', symbol: 'pc', per: 'piece' },
  Pack: { label: 'Pack', symbol: 'pack', per: 'pack' },
  Kilogram: { label: 'Kilogram', symbol: 'kg', per: 'kg' },
  Gram: { label: 'Gram', symbol: 'g', per: 'g' },
  Liter: { label: 'Liter', symbol: 'l', per: 'liter' },
  Milliliter: { label: 'Milliliter', symbol: 'ml', per: 'ml' },
} as const satisfies Record<MeasurementUnit, MeasurementUnitText>;

/** The units in the order pickers list them. */
export const MEASUREMENT_UNITS: readonly MeasurementUnit[] = Object.values(MeasurementUnit);

function textOf(unit: string | null | undefined): MeasurementUnitText | undefined {
  return isMeasurementUnit(unit) ? MEASUREMENT_UNIT_TEXT[unit] : undefined;
}

/** A unit's readable name ("Kilogram"); empty when it's missing or unknown. */
export function unitLabel(unit: string | null | undefined): string {
  return textOf(unit)?.label ?? '';
}

/** A unit's abbreviation ("kg"); empty when it's missing or unknown. */
export function unitSymbol(unit: string | null | undefined): string {
  return textOf(unit)?.symbol ?? '';
}

/** What one unit is called, for "Price per kg"; a missing unit is a piece. */
export function unitPer(unit: string | null | undefined): string {
  return textOf(unit)?.per ?? MEASUREMENT_UNIT_TEXT.Piece.per;
}
