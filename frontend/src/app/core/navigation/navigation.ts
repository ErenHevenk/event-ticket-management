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
/**
 * `label` and `description` are translation keys, not text - both callers render them
 * through `TranslationService.t()` rather than interpolating them directly. Keeping the key
 * here rather than the resolved string is what lets one list serve two screens in five
 * languages instead of four.
 */
export const DESTINATIONS: readonly Destination[] = [
  {
    path: '/events',
    label: 'nav.events.label',
    description: 'nav.events.description',
    roles: [],
  },
  {
    path: '/tickets/mine',
    label: 'nav.myTickets.label',
    description: 'nav.myTickets.description',
    roles: ['Participant'],
  },
  {
    path: '/cart',
    label: 'nav.cart.label',
    description: 'nav.cart.description',
    roles: ['Participant'],
  },
  {
    path: '/organizer/events',
    label: 'nav.myEvents.label',
    description: 'nav.myEvents.description',
    roles: ['Organizer', 'Admin'],
  },
  {
    path: '/organizer/events/new',
    label: 'nav.newEvent.label',
    description: 'nav.newEvent.description',
    roles: ['Organizer', 'Admin'],
  },
  {
    path: '/organizer/reports',
    label: 'nav.reports.label',
    description: 'nav.reports.description',
    roles: ['Organizer', 'Admin'],
  },
  {
    path: '/admin/approvals',
    label: 'nav.approvals.label',
    description: 'nav.approvals.description',
    roles: ['Admin'],
  },
  {
    path: '/check-in',
    label: 'nav.checkIn.label',
    description: 'nav.checkIn.description',
    roles: ['Staff', 'Admin'],
  },
  {
    path: '/admin/venues',
    label: 'nav.venues.label',
    description: 'nav.venues.description',
    roles: ['Admin'],
  },
  {
    path: '/admin/categories',
    label: 'nav.categories.label',
    description: 'nav.categories.description',
    roles: ['Admin'],
  },
  {
    path: '/profile',
    label: 'nav.profile.label',
    description: 'nav.profile.description',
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
