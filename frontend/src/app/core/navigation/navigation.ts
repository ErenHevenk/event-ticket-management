import { UserRole } from '../auth/user-role';

/** One place a visitor can go, and who is allowed there. */
export interface Destination {
  /** The route, exactly as `app.routes.ts` spells it. */
  readonly path: string;

  /** What the header calls it. Short - it sits in a row with three others. */
  readonly label: string;

  /** What the home page says about it, in a sentence a person would say. */
  readonly description: string;

  /** Empty means everybody who is signed in. */
  readonly roles: readonly UserRole[];

  /**
   * Whether somebody with no account at all is offered this (#160).
   *
   * `roles` cannot say it: an empty `roles` already means "any signed-in role", and giving that
   * same field a third meaning would make every existing entry ambiguous. Anonymous browsing is
   * a different question from which role, so it gets its own word.
   */
  readonly anonymous?: boolean;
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
    // The front door. Browsing what is on is what somebody does *before* deciding to have an
    // account, so this is the one destination offered without one (#160).
    anonymous: true,
  },
  {
    path: '/tickets/mine',
    label: 'nav.myTickets.label',
    description: 'nav.myTickets.description',
    roles: ['Participant'],
  },
  {
    path: '/favourites/mine',
    label: 'nav.favourites.label',
    description: 'nav.favourites.description',
    roles: ['Participant'],
  },
  {
    path: '/cart',
    label: 'nav.cart.label',
    description: 'nav.cart.description',
    roles: ['Participant'],
  },
  {
    path: '/organizer/dashboard',
    label: 'nav.organizerDashboard.label',
    description: 'nav.organizerDashboard.description',
    roles: ['Organizer', 'Admin'],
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
    path: '/admin/organizers',
    label: 'nav.organizers.label',
    description: 'nav.organizers.description',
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
  // No account: only what is genuinely reachable without one. This used to be empty, which is
  // why the root route had to be guarded - a signed-out visitor would have landed on a home
  // page offering nothing at all (#160).
  if (role === null) {
    return DESTINATIONS.filter((destination) => destination.anonymous === true);
  }

  return DESTINATIONS.filter(
    (destination) => destination.roles.length === 0 || destination.roles.includes(role),
  );
}
