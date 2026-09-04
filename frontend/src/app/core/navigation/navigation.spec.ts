import { describe, expect, it } from 'vitest';
import { UserRole } from '../auth/user-role';
import { DESTINATIONS, destinationsFor } from './navigation';

/**
 * Who is offered what.
 *
 * This list is the reason the header and the home page cannot disagree, so it is worth
 * pinning: a destination that quietly stops being offered to the role that needs it is not
 * a crash, it is a screen nobody can find - which is exactly the state this replaced.
 */
describe('destinationsFor', () => {
  function pathsFor(role: UserRole | null): string[] {
    return destinationsFor(role).map((destination) => destination.path);
  }

  it('offers nothing to somebody who is not signed in', () => {
    expect(destinationsFor(null)).toEqual([]);
  });

  it('gets a participant to their own tickets', () => {
    // The complaint that prompted all of this: the route existed, the guard was right, and
    // there was no way to reach it but to type the URL.
    expect(pathsFor('Participant')).toContain('/tickets/mine');
  });

  it('gets staff to the scanner', () => {
    expect(pathsFor('Staff')).toContain('/check-in');
  });

  it('gets an organizer to their own events and to creating one', () => {
    expect(pathsFor('Organizer')).toContain('/organizer/events');
    expect(pathsFor('Organizer')).toContain('/organizer/events/new');
  });

  it('gets an organizer to their reports', () => {
    expect(pathsFor('Organizer')).toContain('/organizer/reports');
  });

  it('gets an admin to the approval queue', () => {
    expect(pathsFor('Admin')).toContain('/admin/approvals');
  });

  it('does not offer the queue to anybody else', () => {
    expect(pathsFor('Organizer')).not.toContain('/admin/approvals');
    expect(pathsFor('Staff')).not.toContain('/admin/approvals');
    expect(pathsFor('Participant')).not.toContain('/admin/approvals');
  });

  it('offers everybody the event list and their profile', () => {
    for (const role of ['Admin', 'Organizer', 'Staff', 'Participant'] as UserRole[]) {
      expect(pathsFor(role)).toContain('/events');
      expect(pathsFor(role)).toContain('/profile');
    }
  });

  it('does not offer a role somebody else\'s screens', () => {
    expect(pathsFor('Participant')).not.toContain('/check-in');
    expect(pathsFor('Participant')).not.toContain('/organizer/events');
    expect(pathsFor('Staff')).not.toContain('/tickets/mine');
    expect(pathsFor('Organizer')).not.toContain('/check-in');
  });

  it('gives an admin everything the others have between them', () => {
    const admin = pathsFor('Admin');

    expect(admin).toContain('/organizer/events');
    expect(admin).toContain('/check-in');
  });

  it('keeps the order the list declares, so the header does not shuffle', () => {
    const declared = DESTINATIONS.filter(
      (destination) => destination.roles.length === 0 || destination.roles.includes('Admin'),
    ).map((destination) => destination.path);

    expect(pathsFor('Admin')).toEqual(declared);
  });
});
