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

export type ShoppingListPerson = ApiSchema<'ShoppingListPersonRecord'>;
export type Invitation = ApiSchema<'InvitationRecord'>;
export type CreateInvitationRequest = Omit<ApiSchema<'CreateInvitationRequest'>, 'id'>;
export type CreatedInvitation = ApiSchema<'CreatedInvitationResponse'>;
export type InvitationPreview = ApiSchema<'InvitationPreviewResponse'>;
export type AcceptedInvitation = ApiSchema<'AddMemberResponse'>;

/** The page that opens an invitation; the token goes in the link's fragment, never to a server. */
export function invitationLink(token: string, origin: string = window.location.origin): string {
  return `${origin}/invite#t=${encodeURIComponent(token)}`;
}

/** Someone's name on a list, or "a former member" when they're no longer on it. */
export function personName(
  list: { people: readonly ShoppingListPerson[] },
  userId: number | null | undefined,
): string {
  return list.people.find((person) => person.userId === userId)?.name ?? 'a former member';
}

export const UNITS = [
  { name: 'Piece', label: 'pc' },
  { name: 'Pack', label: 'pack' },
  { name: 'Kilogram', label: 'kg' },
  { name: 'Gram', label: 'g' },
  { name: 'Liter', label: 'l' },
  { name: 'Milliliter', label: 'ml' },
] as const;

export const PRICE_BASES = [
  { name: 'PerUnit', label: 'per unit' },
  { name: 'LineTotal', label: 'for the line' },
] as const;

export function unitLabel(name: string | null | undefined): string {
  return UNITS.find((unit) => unit.name === name)?.label ?? '';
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
