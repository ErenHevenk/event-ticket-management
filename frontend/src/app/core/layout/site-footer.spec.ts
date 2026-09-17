import { describe, expect, it } from 'vitest';
import { shouldHideSiteFooter } from './site-footer';

describe('shouldHideSiteFooter', () => {
  it('shows the footer on ordinary screens', () => {
    expect(shouldHideSiteFooter('/')).toBe(false);
    expect(shouldHideSiteFooter('/events')).toBe(false);
    expect(shouldHideSiteFooter('/events?city=Istanbul')).toBe(false);
    expect(shouldHideSiteFooter('/sign-in')).toBe(false);
    expect(shouldHideSiteFooter('/tickets/mine')).toBe(false);
  });

  it('hides the footer on check-in', () => {
    expect(shouldHideSiteFooter('/check-in')).toBe(true);
  });

  it('hides the footer on the live dashboard only', () => {
    expect(shouldHideSiteFooter('/events/0199a1b2-c3d4-7e5f-8a9b-000000000001/dashboard')).toBe(
      true,
    );
    expect(shouldHideSiteFooter('/events/0199a1b2-c3d4-7e5f-8a9b-000000000001')).toBe(false);
    expect(shouldHideSiteFooter('/organizer/reports')).toBe(false);
  });
});
