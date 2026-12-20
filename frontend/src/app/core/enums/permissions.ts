/**
 * API permissions, granted by the user's role. Mirrors the backend's
 * Cartly.UseCases.Authorization.Permission. The UI uses these only to show or hide
 * actions; the API enforces every one of them itself.
 */
export const Permission = {
  UsersRead: 'users:read',
  UsersWrite: 'users:write',
  UsersDelete: 'users:delete',
  /** Inviting someone to a list by email. Registered accounts have it; guests don't. */
  InvitationsEmail: 'invitations:email',
} as const;

export type Permission = (typeof Permission)[keyof typeof Permission];
