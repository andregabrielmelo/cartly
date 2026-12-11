/**
 * The error codes the API sends in a 400's `codes` map (ADR 009), which a form ties to its
 * fields. A mirror of the backend's `MoneyErrors`, `QuantityErrors` and `AccountErrors`; the
 * values never change.
 */
export const ErrorCode = {
  MoneyNegative: 'Money.Negative',
  MoneyTooManyDecimals: 'Money.TooManyDecimals',
  QuantityNotPositive: 'Quantity.NotPositive',
  QuantityTooManyDecimals: 'Quantity.TooManyDecimals',
  QuantityNotWhole: 'Quantity.NotWhole',
  QuantityUnitNeedsValue: 'Quantity.UnitNeedsValue',
  AccountInvalidCode: 'Account.InvalidCode',
  AccountCurrentPasswordIncorrect: 'Account.CurrentPasswordIncorrect',
  AccountPasswordRejected: 'Account.PasswordRejected',
} as const;

export type ErrorCode = (typeof ErrorCode)[keyof typeof ErrorCode];
