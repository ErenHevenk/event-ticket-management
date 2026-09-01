import { Routes } from '@angular/router';
import { requireRole } from './core/auth/role.guard';

/**
 * The route table is shared. Each feature owner adds their own entry here and keeps the
 * screen itself inside their own folder under features/, which keeps merge conflicts to a
 * single line rather than a whole file.
 */
export const routes: Routes = [
  // Authentication (Intern 1): sign-in, sign-up, profile.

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
    loadComponent: () => import('./features/events/event-form/event-form').then((m) => m.EventForm),
  },
  {
    path: 'organizer/events/:id/edit',
    title: 'Edit event',
    canActivate: [requireRole('Organizer', 'Admin')],
    loadComponent: () => import('./features/events/event-form/event-form').then((m) => m.EventForm),
  },

  // Tickets and QR (Intern 3).
  // Check-in and the live dashboard (Intern 4).
  // Feedback and the assists (Intern 5).
];
