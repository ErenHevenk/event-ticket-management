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

  // --- Tickets and QR (Intern 3) ------------------------------------------------------
  {
    path: 'tickets/mine',
    title: 'My tickets',
    canActivate: [requireRole('Participant')],
    loadComponent: () =>
      import('./features/tickets/my-tickets-page/my-tickets-page').then((m) => m.MyTicketsPage),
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

  // Check-in and the live dashboard (Intern 4).
  // Feedback and the assists (Intern 5).

  // --- Catch-all: keep this entry last, every other route wins over it. ----------------
  {
    path: '**',
    title: 'Page not found',
    loadComponent: () => import('./shared/not-found/not-found-page').then((m) => m.NotFoundPage),
  },
];
