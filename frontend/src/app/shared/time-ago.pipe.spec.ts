import { TestBed } from '@angular/core/testing';
import { TimeAgoPipe } from './time-ago.pipe';

describe('TimeAgoPipe', () => {
  const now = new Date(2026, 11, 5, 18, 0);
  let pipe: TimeAgoPipe;

  beforeEach(() => {
    pipe = TestBed.runInInjectionContext(() => new TimeAgoPipe());
  });

  it('says today, yesterday or days ago', () => {
    expect(pipe.transform(new Date(2026, 11, 5, 9, 0).toISOString(), now)).toBe('today');
    expect(pipe.transform(new Date(2026, 11, 4, 23, 0).toISOString(), now)).toBe('yesterday');
    expect(pipe.transform(new Date(2026, 11, 1, 12, 0).toISOString(), now)).toBe('4 days ago');
  });

  it('shows the date for older items', () => {
    expect(pipe.transform(new Date(2026, 8, 1, 12, 0).toISOString(), now)).toContain('2026');
  });
});
