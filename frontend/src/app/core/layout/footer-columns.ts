import { Destination, destinationsFor } from '../navigation/navigation';
import { UserRole } from '../auth/user-role';

export interface FooterLink {
  readonly path: string;
  readonly labelKey: string;
}

export interface FooterColumn {
  readonly titleKey: string;
  readonly links: readonly FooterLink[];
}

const ORGANIZER_PATHS = new Set([
  '/organizer/events',
  '/organizer/events/new',
  '/organizer/reports',
]);
const ADMIN_PATHS = new Set(['/admin/approvals', '/admin/venues', '/admin/categories']);
const STAFF_PATHS = new Set(['/check-in']);
const PARTICIPANT_PATHS = new Set(['/tickets/mine', '/favourites/mine', '/cart']);

function toLink(destination: Destination): FooterLink {
  return { path: destination.path, labelKey: destination.label };
}

function exploreColumn(): FooterColumn {
  return {
    titleKey: 'footer.explore',
    links: [
      { path: '/', labelKey: 'footer.home' },
      { path: '/events', labelKey: 'nav.events.label' },
    ],
  };
}

function columnFromDestinations(titleKey: string, destinations: readonly Destination[]): FooterColumn | null {
  if (destinations.length === 0) {
    return null;
  }

  return {
    titleKey,
    links: destinations.map(toLink),
  };
}

/** Groups the same destinations the header reads into footer columns. */
export function footerColumnsFor(role: UserRole | null): readonly FooterColumn[] {
  if (role === null) {
    return [
      exploreColumn(),
      {
        titleKey: 'footer.account',
        links: [
          { path: '/sign-in', labelKey: 'header.signIn' },
          { path: '/sign-up', labelKey: 'header.signUp' },
          { path: '/forgot-password', labelKey: 'forgotPassword.title' },
        ],
      },
    ];
  }

  const destinations = destinationsFor(role).filter((destination) => destination.path !== '/events');
  const columns: FooterColumn[] = [exploreColumn()];

  const participant = destinations.filter((destination) => PARTICIPANT_PATHS.has(destination.path));
  const profile = destinations.filter((destination) => destination.path === '/profile');
  const organizer = destinations.filter((destination) => ORGANIZER_PATHS.has(destination.path));
  const admin = destinations.filter((destination) => ADMIN_PATHS.has(destination.path));
  const staff = destinations.filter((destination) => STAFF_PATHS.has(destination.path));

  const account = columnFromDestinations('footer.myAccount', [...participant, ...profile]);
  if (account) {
    columns.push(account);
  }

  const organize = columnFromDestinations('footer.organize', organizer);
  if (organize) {
    columns.push(organize);
  }

  const administer = columnFromDestinations('footer.administer', admin);
  if (administer) {
    columns.push(administer);
  }

  const atTheDoor = columnFromDestinations('footer.atTheDoor', staff);
  if (atTheDoor) {
    columns.push(atTheDoor);
  }

  return columns;
}
