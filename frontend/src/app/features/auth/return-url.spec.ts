import { safeReturnUrl } from './return-url';

describe('safeReturnUrl', () => {
  it('returns to a page inside the app', () => {
    expect(safeReturnUrl('/find/12')).toBe('/find/12');
    expect(safeReturnUrl('/find?x=1')).toBe('/find?x=1');
  });

  it('never sends the user to another website, and falls back to the home page', () => {
    expect(safeReturnUrl('//evil.example')).toBe('/');
    expect(safeReturnUrl('https://evil.example')).toBe('/');
    expect(safeReturnUrl('')).toBe('/');
    expect(safeReturnUrl(undefined)).toBe('/');
  });
});
