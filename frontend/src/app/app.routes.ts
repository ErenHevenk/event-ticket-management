import { Routes } from '@angular/router';
import { authGuard } from './core/auth/auth.guard';

/**
 * The route table is shared. Each feature owner adds their own entry here and keeps the
 * screen itself inside their own folder under features/, which keeps merge conflicts to a
 * single line rather than a whole file.
 */
export const routes: Routes = [
  // Authentication (Intern 1): sign-in, sign-up, profile.
  {
    path: 'sign-in',
    loadComponent: () => import('./features/auth/sign-in/sign-in-page').then((m) => m.SignInPage),
  },
  {
    path: 'sign-up',
    loadComponent: () => import('./features/auth/sign-up/sign-up-page').then((m) => m.SignUpPage),
  },
  {
    path: 'access-denied',
    loadComponent: () =>
      import('./features/auth/access-denied/access-denied-page').then((m) => m.AccessDeniedPage),
  },
  {
    path: 'profile',
    canActivate: [authGuard],
    loadComponent: () => import('./features/profile/profile-page').then((m) => m.ProfilePage),
  },
  // Events, venues, categories (Intern 2).
  // Tickets and QR (Intern 3).
  // Check-in and the live dashboard (Intern 4).
  // Feedback and the assists (Intern 5).
];
