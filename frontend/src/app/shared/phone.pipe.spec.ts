import { PhonePipe } from './phone.pipe';

describe('PhonePipe', () => {
  it('groups an Indian number for reading', () => {
    expect(new PhonePipe().transform('+919876543210')).toBe('+91 98765 43210');
  });

  it('leaves anything else unchanged', () => {
    expect(new PhonePipe().transform('12345')).toBe('12345');
    expect(new PhonePipe().transform(null)).toBe('');
  });
});
