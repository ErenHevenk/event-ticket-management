import { Component, computed, inject } from '@angular/core';
import { Router, RouterLink, RouterLinkActive, RouterOutlet } from '@angular/router';
import { AuthService } from './core/auth/auth.service';
import { destinationsFor } from './core/navigation/navigation';
import { ThemeService } from './core/theme/theme.service';

@Component({
  imports: [RouterOutlet, RouterLink, RouterLinkActive],
  selector: 'app-root',
  styleUrl: './app.scss',
  templateUrl: './app.html',
})
export class App {
  protected readonly auth = inject(AuthService);
  protected readonly theme = inject(ThemeService);
  private readonly router = inject(Router);

  /**
   * The screens this role can reach, from the same list the home page reads. Every route
   * existed before this and none of them were linked from anywhere, so the only way to a
   * participant's own tickets was to know the URL.
   */
  protected readonly destinations = computed(() => destinationsFor(this.auth.role()));

  protected signOut(): void {
    this.auth.signOut();
    this.router.navigateByUrl('/');
  }
}
