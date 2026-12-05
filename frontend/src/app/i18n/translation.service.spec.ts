import { TranslationService } from './translation.service';

describe('TranslationService', () => {
  const translation = new TranslationService();

  it('returns the English text for a key', () => {
    expect(translation.t('nav.findHelp')).toBe('Find Help');
  });

  it('fills in {words} in braces', () => {
    expect(translation.t('home.welcome', { name: 'Asha' })).toBe('Welcome, Asha');
  });

  it('shows the key itself when a text is missing, so it is easy to spot', () => {
    expect(translation.t('no.such.key')).toBe('no.such.key');
  });
});
