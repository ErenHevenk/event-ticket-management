import { Routes } from '@angular/router';
import { authGuard } from './core/auth/auth.guard';
import { requireRole } from './core/auth/role.guard';

/**
 * The route table is shared. Each feature owner adds their own entry here and keeps the
 * screen itself inside their own folder under features/, which keeps merge conflicts to a
 * single line rather than a whole file.
 */
export const routes: Routes = [
  // --- Authentication (Intern 1): sign-in, sign-up, profile. --------------------------
  {
    path: 'sign-in',
    title: 'Sign in',
    loadComponent: () => import('./features/auth/sign-in/sign-in-page').then((m) => m.SignInPage),
  },
  {
    path: 'sign-up',
    title: 'Sign up',
    loadComponent: () => import('./features/auth/sign-up/sign-up-page').then((m) => m.SignUpPage),
  },
  {
    // Public, unlike every other /organizer/* route below - this is where an account that
    // does not exist yet comes from.
    path: 'organizer/sign-up',
    title: 'Organizer sign up',
    loadComponent: () =>
      import('./features/auth/organizer-sign-up/organizer-sign-up-page').then(
        (m) => m.OrganizerSignUpPage,
      ),
  },
  {
    path: 'forgot-password',
    title: 'Forgot password',
    loadComponent: () =>
      import('./features/auth/forgot-password/forgot-password-page').then(
        (m) => m.ForgotPasswordPage,
      ),
  },
  {
    path: 'reset-password',
    title: 'Reset password',
    loadComponent: () =>
      import('./features/auth/reset-password/reset-password-page').then((m) => m.ResetPasswordPage),
  },
  {
    path: 'access-denied',
    title: 'Access denied',
    loadComponent: () =>
      import('./features/auth/access-denied/access-denied-page').then((m) => m.AccessDeniedPage),
  },
  {
    path: 'profile',
    title: 'My profile',
    canActivate: [authGuard],
    loadComponent: () => import('./features/profile/profile-page').then((m) => m.ProfilePage),
  },

  // --- Events, venues, categories (Intern 2) ------------------------------------------
  {
    path: 'admin/venues',
    title: 'Venues',
    canActivate: [requireRole('Admin')],
    loadComponent: () =>
      import('./features/venues/venue-management/venue-management').then((m) => m.VenueManagement),
  },
  {
    path: 'admin/categories',
    title: 'Categories',
    canActivate: [requireRole('Admin')],
    loadComponent: () =>
      import('./features/categories/category-management/category-management').then(
        (m) => m.CategoryManagement,
      ),
  },
  {
    path: 'events',
    title: 'Events',
    loadComponent: () => import('./features/events/event-list/event-list').then((m) => m.EventList),
  },
  {
    path: 'events/:id',
    title: 'Event',
    loadComponent: () =>
      import('./features/events/event-detail/event-detail').then((m) => m.EventDetail),
  },
  {
    path: 'organizer/events',
    title: 'My events',
    canActivate: [requireRole('Organizer', 'Admin')],
    loadComponent: () =>
      import('./features/events/organizer-events/organizer-events').then((m) => m.OrganizerEvents),
  },
  {
    path: 'organizer/events/new',
    title: 'New event',
    canActivate: [requireRole('Organizer', 'Admin')],
    loadComponent: () =>
      import('./features/events/event-form/new-event-page').then((m) => m.NewEventPage),
  },
  {
    path: 'organizer/events/:id/edit',
    title: 'Edit event',
    canActivate: [requireRole('Organizer', 'Admin')],
    loadComponent: () =>
      import('./features/events/event-form/edit-event-page').then((m) => m.EditEventPage),
  },
  {
    path: 'organizer/reports',
    title: 'Reports',
    canActivate: [requireRole('Organizer', 'Admin')],
    loadComponent: () =>
      import('./features/reports/organizer-reports/organizer-reports').then(
        (m) => m.OrganizerReports,
      ),
  },
  {
    path: 'organizer/dashboard',
    title: 'Dashboard',
    canActivate: [requireRole('Organizer', 'Admin')],
    loadComponent: () =>
      import('./features/organizer-dashboard/organizer-dashboard').then(
        (m) => m.OrganizerDashboard,
      ),
  },

  // --- Approval queue (Intern 4) -----------------------------------------------------
  {
    path: 'admin/approvals',
    title: 'Approvals',
    canActivate: [requireRole('Admin')],
    loadComponent: () =>
      import('./features/approvals/admin-approvals').then((m) => m.AdminApprovals),
  },
  {
    // A separate account-level queue from the event queue above - see OrganizersController.
    path: 'admin/organizers',
    title: 'Organizers',
    canActivate: [requireRole('Admin')],
    loadComponent: () =>
      import('./features/organizers/admin-organizers/admin-organizers').then(
        (m) => m.AdminOrganizers,
      ),
  },

  // --- Tickets and QR (Intern 3) ------------------------------------------------------
  {
    path: 'tickets/mine',
    title: 'My tickets',
    canActivate: [requireRole('Participant')],
    loadComponent: () =>
      import('./features/tickets/my-tickets-page/my-tickets-page').then((m) => m.MyTicketsPage),
  },
  {
    path: 'favourites/mine',
    title: 'My favourites',
    canActivate: [requireRole('Participant')],
    loadComponent: () =>
      import('./features/favourites/my-favourites-page/my-favourites-page').then(
        (m) => m.MyFavouritesPage,
      ),
  },
  {
    path: 'tickets/:id',
    title: 'Ticket',
    canActivate: [requireRole('Participant')],
    loadComponent: () =>
      import('./features/tickets/ticket-detail-page/ticket-detail-page').then(
        (m) => m.TicketDetailPage,
      ),
  },

  // --- Check-in and the live dashboard (Intern 4) ------------------------------------
  {
    path: 'check-in',
    title: 'Check in',
    canActivate: [requireRole('Staff', 'Admin')],
    loadComponent: () =>
      import('./features/check-in/staff-check-in').then((m) => m.StaffCheckIn),
  },
  {
    path: 'events/:eventId/dashboard',
    title: 'Live dashboard',
    canActivate: [requireRole('Organizer', 'Admin')],
    loadComponent: () =>
      import('./features/dashboard/live-dashboard').then((m) => m.LiveDashboard),
  },

  // --- Cart, feedback and the assists (Intern 5) -------------------------------------
  {
    path: 'cart',
    title: 'Cart',
    canActivate: [requireRole('Participant')],
    loadComponent: () => import('./features/cart/cart-page/cart-page').then((m) => m.CartPage),
  },
  {
    // One route for all three steps. The card step and the receipt are the result of what the
    // step before them did, so a URL that promised either could be typed into an empty
    // browser and would have nothing to show (ADR-0508).
    path: 'checkout',
    title: 'Checkout',
    canActivate: [requireRole('Participant')],
    loadComponent: () =>
      import('./features/checkout/checkout-page/checkout-page').then((m) => m.CheckoutPage),
  },
  {
    path: 'events/:eventId/feedback',
    title: 'Leave feedback',
    canActivate: [requireRole('Participant')],
    loadComponent: () =>
      import('./features/feedback/participant-feedback-page').then(
        (m) => m.ParticipantFeedbackPage,
      ),
  },
  {
    path: 'organizer/events/:eventId/feedback',
    title: 'Event feedback',
    canActivate: [requireRole('Organizer', 'Admin')],
    loadComponent: () =>
      import('./features/feedback/organizer-feedback-panel/organizer-feedback-panel').then(
        (m) => m.OrganizerFeedbackPanel,
      ),
  },

  // --- Shared ------------------------------------------------------------------------
  {
    path: '',
    pathMatch: 'full',
    title: 'Home',
    // The root used to redirect a signed-in visitor to the event list. That is the right
    // screen for a participant browsing and the wrong one for staff at a door, who arrived
    // at a list of events with no way to reach the scanner but to know its URL. It is a
    // home page now, offering each role what that role actually does.
    //
    // **No guard (#160).** It carried authGuard until the front door was allowed to be public,
    // for a reason that was good at the time: destinationsFor(null) returned nothing, so a
    // signed-out visitor would have landed on a page offering them nothing at all. It now
    // offers the event list - the thing somebody does before deciding to have an account.
    // Sign-in still navigates here on success and still finds the signed-in version.
    loadComponent: () => import('./features/home/home-page').then((m) => m.HomePage),
  },
  {
    // Without this a mistyped URL, a stale link, or a route somebody has not built yet
    // matches nothing at all and the outlet renders blank, with nothing on screen or in the
    // console to say why.
    path: '**',
    title: 'Page not found',
    loadComponent: () => import('./not-found-page').then((m) => m.NotFoundPage),
  },
];
