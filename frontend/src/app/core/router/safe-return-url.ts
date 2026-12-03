/** Where to go once signed in: `returnUrl` if it's a path inside the app, never another site. */
export function safeReturnUrl(returnUrl: string | undefined): string {
  return returnUrl?.startsWith('/') && !returnUrl.startsWith('//') ? returnUrl : '/home';
}
