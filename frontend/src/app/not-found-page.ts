import { ChangeDetectionStrategy, Component, inject } from '@angular/core';
import { RouterLink } from '@angular/router';
import { AuthService } from './core/auth/auth.service';

/**
 * What a URL that matches nothing renders.
 *
 * The route table is shared and grows a feature at a time, so a link written against a screen
 * somebody has not built yet is normal rather than exceptional. Without a catch-all those URLs
 * draw an empty outlet: no message, no console error, nothing to distinguish it from a screen
 * that failed to load.
 */
@Component({
  selector: 'app-not-found-page',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [RouterLink],
  template: `
    <section class="card">
      <h2 class="card__title">Page not found</h2>

      <p class="note">
        There is nothing at this address. It may have moved, or it may be a screen that is not
        built yet.
      </p>

      <a class="button" [routerLink]="home()">{{ homeLabel() }}</a>
    </section>
  `,
  styles: `
    :host {
      display: block;
      max-width: 40rem;
      margin: 0 auto;
    }
  `,
})
export class NotFoundPage {
  private readonly auth = inject(AuthService);

  protected home(): string {
    return this.auth.isSignedIn() ? '/events' : '/sign-in';
  }

  protected homeLabel(): string {
    return this.auth.isSignedIn() ? 'Back to events' : 'Go to sign-in';
  }
}
