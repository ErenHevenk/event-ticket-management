import { Routes } from '@angular/router';
import { requireRole } from './core/auth/role.guard';

/**
 * The route table is shared. Each feature owner adds their own entry here and keeps the
 * screen itself inside their own folder under features/, which keeps merge conflicts to a
 * single line rather than a whole file.
 */
export const routes: Routes = [
  // Authentication (Intern 1): sign-in, sign-up, profile.
  // Events, venues, categories (Intern 2).
  // Tickets and QR (Intern 3).
  // --- Check-in and the live dashboard (Intern 4) ------------------------------------
  {
    path: 'check-in',
    canActivate: [requireRole('Staff', 'Admin')],
    loadComponent: () =>
      import('./features/check-in/staff-check-in').then((m) => m.StaffCheckIn),
  },
  {
    path: 'events/:eventId/dashboard',
    canActivate: [requireRole('Organizer', 'Admin')],
    loadComponent: () =>
      import('./features/dashboard/live-dashboard').then((m) => m.LiveDashboard),
  },
  // Feedback and the assists (Intern 5).
];
