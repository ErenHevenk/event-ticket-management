import { UserRole } from '../auth/user-role';

/** One place a signed-in user can go, and who is allowed there. */
export interface Destination {
  /** The route, exactly as `app.routes.ts` spells it. */
  readonly path: string;

  /** What the header calls it. Short - it sits in a row with three others. */
  readonly label: string;

  /** What the home page says about it, in a sentence a person would say. */
  readonly description: string;

  /** Empty means everybody who is signed in. */
  readonly roles: readonly UserRole[];
}

/**
 * The destinations worth putting in front of somebody, in the order they are offered.
 *
 * This exists because every screen in the application was reachable only by typing its URL:
 * the routes were all there, the guards were all correct, and a participant still had no way
 * to find their own tickets. The header and the home page both read this list, so a screen is
 * offered in both places or in neither, and adding one is a line here rather than an edit in
 * two templates that drift.
 *
 * The roles here decide what is *shown*. What is *allowed* is decided by the route guards and
 * then again by the API; this list agreeing with them is a convenience, not a boundary.
 */
export const DESTINATIONS: readonly Destination[] = [
  {
    path: '/events',
    label: 'Events',
    description: 'Browse what is on, search by title and filter by category.',
    roles: [],
  },
  {
    path: '/tickets/mine',
    label: 'My tickets',
    description: 'The tickets you hold, with the QR code for each one.',
    roles: ['Participant'],
  },
  {
    path: '/organizer/events',
    label: 'My events',
    description: 'The events you run: drafts, published, and everything in between.',
    roles: ['Organizer', 'Admin'],
  },
  {
    path: '/organizer/events/new',
    label: 'New event',
    description: 'Start a new event as a draft. Nobody sees it until you publish it.',
    roles: ['Organizer', 'Admin'],
  },
  {
    path: '/organizer/reports',
    label: 'Reports',
    description:
      'Your events side by side: how full each one got, who turned up, and how it scored.',
    roles: ['Organizer', 'Admin'],
  },
  {
    path: '/check-in',
    label: 'Check in',
    description: 'Scan a QR code, or type a ticket number, and admit the holder.',
    roles: ['Staff', 'Admin'],
  },
  {
    path: '/profile',
    label: 'Profile',
    description: 'Your name and email address.',
    roles: [],
  },
];

/** The destinations this role may see. A destination with no roles is for everybody. */
export function destinationsFor(role: UserRole | null): readonly Destination[] {
  if (role === null) {
    return [];
  }

  return DESTINATIONS.filter(
    (destination) => destination.roles.length === 0 || destination.roles.includes(role),
  );
}
