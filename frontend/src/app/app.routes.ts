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
  // Check-in and the live dashboard (Intern 4).

  // --- Feedback and the assists (Intern 5) -------------------------------------------
  {
    path: 'events/:eventId/feedback',
    title: 'Leave feedback',
    canActivate: [requireRole('Participant')],
    loadComponent: () =>
      import('./features/feedback/participant-feedback-form/participant-feedback-form').then(
        (m) => m.ParticipantFeedbackForm,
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
  {
    path: 'organizer/description-assistant',
    title: 'Description assistant',
    canActivate: [requireRole('Organizer', 'Admin')],
    loadComponent: () =>
      import('./features/ai/event-description-draft-page').then(
        (m) => m.EventDescriptionDraftPage,
      ),
  },

  // --- Temporary, goes away with ADR-0014 --------------------------------------------
  {
    path: 'sign-in',
    title: 'Sign in',
    loadComponent: () => import('./features/dev/dev-sign-in/dev-sign-in').then((m) => m.DevSignIn),
  },

  { path: '', pathMatch: 'full', redirectTo: 'sign-in' },
];
