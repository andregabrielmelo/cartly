import { ApiSchema } from '../../core/api/api-schema';

// Shapes returned by the Web API's /shopping-lists endpoints, generated from its OpenAPI document.
export type ShoppingList = ApiSchema<'ShoppingListRecord'>;
export type ShoppingListItem = ApiSchema<'ShoppingListItemRecord'>;
export type ShoppingListSummary = ApiSchema<'ShoppingListSummaryRecord'>;
export type ShoppingListPage = ApiSchema<'PagedResultOfShoppingListSummaryRecord'>;
export type CreateShoppingListRequest = ApiSchema<'CreateShoppingListRequest'>;
// PATCHes: only the fields that change are sent; the server defaults the Clear flags to false.
// The version goes in the If-Match header, not the body.
export type UpdateShoppingListRequest = Partial<
  Omit<ApiSchema<'UpdateShoppingListRequest'>, 'ifMatch'>
>;
export type AddItemRequest = ApiSchema<'AddShoppingListItemRequest'>;
export type UpdateItemRequest = Partial<ApiSchema<'UpdateShoppingListItemRequest'>>;

export type ShoppingListMember = ApiSchema<'ShoppingListMemberRecord'>;
export type ShoppingListUser = ApiSchema<'UserRecord'>;
export type Invitation = ApiSchema<'InvitationRecord'>;
export type CreateInvitationRequest = Omit<ApiSchema<'CreateInvitationRequest'>, 'id'>;
export type CreatedInvitation = ApiSchema<'CreatedInvitationResponse'>;
export type InvitationPreview = ApiSchema<'InvitationPreviewResponse'>;
export type AcceptedInvitation = ApiSchema<'AddMemberResponse'>;

/** The page that opens an invitation; the token goes in the link's fragment, never to a server. */
export function invitationLink(token: string, origin: string = window.location.origin): string {
  return `${origin}/invite#t=${encodeURIComponent(token)}`;
}

/** Whether `userId` (the signed-in user's) owns the list; everyone else on it is a member. */
export function isOwner(list: Pick<ShoppingList, 'ownerId'>, userId: number | undefined): boolean {
  return userId !== undefined && list.ownerId === userId;
}

/**
 * Someone's name on a list: the owner's or a member's, "a former member" when they're no longer
 * on it, and a plain description while their name hasn't been loaded.
 */
export function personName(
  list: Pick<ShoppingList, 'ownerId' | 'owner' | 'members'>,
  userId: number | null | undefined,
): string {
  if (userId === list.ownerId) {
    return list.owner?.name ?? 'the owner';
  }
  const member = list.members.find((candidate) => candidate.userId === userId);
  if (member) {
    return member.user?.name ?? 'a member';
  }
  return 'a former member';
}

/**
 * A write's answer has the list's members but not their names (only reading the list loads
 * them), so the names already shown are kept for the people still on it.
 */
export function withKnownUsers(
  next: ShoppingList,
  previous: ShoppingList | undefined,
): ShoppingList {
  const known = new Map<number, ShoppingListUser>();
  if (previous?.owner) {
    known.set(previous.owner.id, previous.owner);
  }
  for (const member of previous?.members ?? []) {
    if (member.user) {
      known.set(member.userId, member.user);
    }
  }
  return {
    ...next,
    owner: next.owner ?? known.get(next.ownerId) ?? null,
    members: next.members.map((member) => ({
      ...member,
      user: member.user ?? known.get(member.userId) ?? null,
    })),
  };
}

/** The units a quantity is measured in; a unit price is the price of one of them. */
export const UNITS = [
  { name: 'Piece', label: 'pc', one: 'piece' },
  { name: 'Pack', label: 'pack', one: 'pack' },
  { name: 'Kilogram', label: 'kg', one: 'kg' },
  { name: 'Gram', label: 'g', one: 'g' },
  { name: 'Liter', label: 'l', one: 'liter' },
  { name: 'Milliliter', label: 'ml', one: 'ml' },
] as const;

export function unitLabel(name: string | null | undefined): string {
  return UNITS.find((unit) => unit.name === name)?.label ?? '';
}

/** What one unit is called, for "Price per kg"; a missing unit is a piece. */
export function oneUnitLabel(name: string | null | undefined): string {
  return UNITS.find((unit) => unit.name === name)?.one ?? 'piece';
}

/** The currency's minor units (ISO 4217): 2 for BRL, 0 for JPY. Never assumed to be 2. */
export function currencyDigits(currency: string): number {
  return (
    new Intl.NumberFormat(undefined, { style: 'currency', currency }).resolvedOptions()
      .maximumFractionDigits ?? 2
  );
}

/** Rounds as receipts and the API do: to the currency's minor units, halves away from zero. */
function roundToCurrency(amount: number, currency: string): number {
  const factor = 10 ** currencyDigits(currency);
  // toPrecision trims binary noise first, so 1.005 × 100 rounds up as 100.5 should.
  const scaled = Number((Math.abs(amount) * factor).toPrecision(15));
  return (Math.sign(amount) * Math.round(scaled)) / factor;
}

/** A missing or non-positive quantity counts as one, as the API counts it. */
function units(quantity: number | null | undefined): number {
  return quantity !== null && quantity !== undefined && quantity > 0 ? quantity : 1;
}

/** A line's total: the unit price times the quantity (2.083 kg at 5.99 is 12.48). */
export function lineTotalFor(
  unitPrice: number,
  quantity: number | null | undefined,
  currency: string,
): number {
  return roundToCurrency(unitPrice * units(quantity), currency);
}

/**
 * The unit price for a typed total: the total over the quantity (15 for 3 is 5). It's rounded to
 * the currency, so the line total recomputed from it can differ by a minor unit (10 for 3 is 3.33,
 * and 9.99 for the line).
 */
export function unitPriceFor(
  total: number,
  quantity: number | null | undefined,
  currency: string,
): number {
  return roundToCurrency(total / units(quantity), currency);
}

/** The items still to buy, then the ones in the cart; each in the order they were added. */
export function splitByChecked(items: readonly ShoppingListItem[]): {
  toBuy: ShoppingListItem[];
  inCart: ShoppingListItem[];
} {
  return {
    toBuy: items.filter((item) => !item.isChecked),
    inCart: items.filter((item) => item.isChecked),
  };
}

/**
 * The currencies a new list can be in (the API's `Currency`, ISO 4217 codes). A list's currency
 * is fixed once it's created.
 */
export const SUPPORTED_CURRENCIES = ['BRL', 'USD', 'EUR'] as const;

/** The currency a new list starts with in the form. */
export const DEFAULT_CURRENCY: (typeof SUPPORTED_CURRENCIES)[number] = 'BRL';

/** Formats an amount in a list's currency, in the reader's locale. */
export function formatMoney(amount: number | null | undefined, currency: string): string {
  if (amount === null || amount === undefined) {
    return '';
  }
  return new Intl.NumberFormat(undefined, { style: 'currency', currency }).format(amount);
}

/**
 * A UUIDv7 for a new item: 48 bits of milliseconds then random bits. Made here so an add can be
 * shown before the server answers, and retried without adding the item twice.
 */
export function newItemId(now: number = Date.now()): string {
  const bytes = new Uint8Array(16);
  crypto.getRandomValues(bytes);
  let time = now;
  for (let i = 5; i >= 0; i--) {
    bytes[i] = time % 256;
    time = Math.floor(time / 256);
  }
  bytes[6] = (bytes[6] & 0x0f) | 0x70; // version 7
  bytes[8] = (bytes[8] & 0x3f) | 0x80; // RFC 4122 variant
  const hex = Array.from(bytes, (byte) => byte.toString(16).padStart(2, '0')).join('');
  return `${hex.slice(0, 8)}-${hex.slice(8, 12)}-${hex.slice(12, 16)}-${hex.slice(16, 20)}-${hex.slice(20)}`;
}

/** When a list last changed, relative to now in the reader's locale ("5 minutes ago", "yesterday"). */
export function formatUpdated(isoDate: string, now: number = Date.now()): string {
  const seconds = Math.round((new Date(isoDate).getTime() - now) / 1000);
  const format = new Intl.RelativeTimeFormat(undefined, { numeric: 'auto' });
  const steps: [Intl.RelativeTimeFormatUnit, number][] = [
    ['second', 60],
    ['minute', 60],
    ['hour', 24],
    ['day', 7],
  ];
  let value = seconds;
  for (const [unit, size] of steps) {
    if (Math.abs(value) < size) {
      return unit === 'second' ? format.format(0, 'second') : format.format(value, unit);
    }
    value = Math.round(value / size);
  }
  return new Date(isoDate).toLocaleDateString();
}
