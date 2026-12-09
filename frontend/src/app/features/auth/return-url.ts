/**
 * The page to go back to after login or registration, e.g. /find/12 (from ?returnUrl= in the address).
 * Only addresses inside this app are allowed ("/..."), never another website ("//evil.com" or "https://...").
 */
export function safeReturnUrl(url: string | undefined): string {
  return url && url.startsWith('/') && !url.startsWith('//') ? url : '/';
}
