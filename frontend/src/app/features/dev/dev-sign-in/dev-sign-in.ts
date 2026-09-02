import { ChangeDetectionStrategy, Component, inject, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { Router } from '@angular/router';
import { AuthService } from '../../../core/auth/auth.service';

/**
 * TEMPORARY. Accepts a token minted by tools/dev-token.ps1 so the screens can be used
 * before the authentication feature exists.
 *
 * It is the browser half of ADR-0014, and it is scaffolding for exactly the same reason:
 * it checks no password and it must never grow one. Intern 1 replaces this route with the
 * real sign-in screen, and this folder is deleted in the same pull request.
 */
@Component({
  selector: 'app-dev-sign-in',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [FormsModule],
  template: `
    <section class="card">
      <h2 class="card__title">Developer sign-in</h2>

      <p class="note">
        Temporary. Paste a token from <code>tools/dev-token.ps1</code>. This screen is
        replaced by the real sign-in once the authentication feature lands.
      </p>

      @if (currentUser(); as user) {
        <p class="note note--success">
          Signed in as <strong>{{ user.name }}</strong> ({{ user.role }}).
        </p>
        <button type="button" class="button" (click)="signOut()">Sign out</button>
      } @else {
        <div class="field">
          <label class="field__label" for="dev-token">Access token</label>
          <textarea
            id="dev-token"
            class="field__control"
            rows="4"
            [ngModel]="token()"
            (ngModelChange)="token.set($event)"
            placeholder="eyJhbGciOiJIUzI1NiIsInR5cCI6IkpXVCJ9..."
          ></textarea>
        </div>

        @if (error()) {
          <p class="note note--error" role="alert">{{ error() }}</p>
        }

        <button type="button" class="button button--primary" (click)="signIn()">Sign in</button>
      }
    </section>
  `,
})
export class DevSignIn {
  private readonly auth = inject(AuthService);
  private readonly router = inject(Router);

  protected readonly token = signal('');
  protected readonly error = signal<string | null>(null);
  protected readonly currentUser = this.auth.currentUser;

  protected signIn(): void {
    const value = this.token().trim();

    if (value.split('.').length !== 3) {
      this.error.set('That does not look like a JWT. Copy the whole last line of the script output.');
      return;
    }

    this.auth.setAccessToken(value);

    if (!this.auth.isSignedIn()) {
      // The write above is how the token gets decoded at all, so a token that turns out to be
      // unreadable or expired has already reached localStorage by the time we know. Take it
      // back out: the interceptor attaches whatever token is stored without asking whether it
      // is usable, so leaving it there means every later request carries a dead one while the
      // screen says signing in failed.
      this.auth.signOut();
      this.error.set('The token could not be read, or it has already expired.');
      return;
    }

    this.error.set(null);
    void this.router.navigate(['/']);
  }

  protected signOut(): void {
    this.auth.signOut();
    this.token.set('');
  }
}
