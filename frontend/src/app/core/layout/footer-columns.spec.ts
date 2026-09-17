import { describe, expect, it } from 'vitest';
import { footerColumnsFor } from './footer-columns';

describe('footerColumnsFor', () => {
  it('offers explore and sign-in paths to a guest', () => {
    const columns = footerColumnsFor(null);

    expect(columns.map((column) => column.titleKey)).toEqual(['footer.explore', 'footer.account']);
    expect(columns[0]?.links.map((link) => link.path)).toEqual(['/', '/events']);
    expect(columns[1]?.links.map((link) => link.path)).toEqual([
      '/sign-in',
      '/sign-up',
      '/forgot-password',
    ]);
  });

  it('groups a participant account column', () => {
    const columns = footerColumnsFor('Participant');
    const titles = columns.map((column) => column.titleKey);

    expect(titles).toEqual(['footer.explore', 'footer.myAccount']);
    expect(columns[1]?.links.map((link) => link.path)).toEqual([
      '/tickets/mine',
      '/favourites/mine',
      '/cart',
      '/profile',
    ]);
  });

  it('splits organizer and admin destinations for an admin', () => {
    const columns = footerColumnsFor('Admin');
    const titles = columns.map((column) => column.titleKey);

    expect(titles).toEqual([
      'footer.explore',
      'footer.myAccount',
      'footer.organize',
      'footer.administer',
      'footer.atTheDoor',
    ]);
    expect(columns[2]?.links.map((link) => link.path)).toContain('/organizer/reports');
    expect(columns[3]?.links.map((link) => link.path)).toContain('/admin/venues');
    expect(columns[4]?.links.map((link) => link.path)).toEqual(['/check-in']);
  });

  it('keeps staff check-in in its own column', () => {
    const columns = footerColumnsFor('Staff');

    expect(columns.map((column) => column.titleKey)).toEqual([
      'footer.explore',
      'footer.myAccount',
      'footer.atTheDoor',
    ]);
  });
});
