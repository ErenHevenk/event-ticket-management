import { HttpErrorResponse } from '@angular/common/http';
import { Component, inject, signal } from '@angular/core';
import { FormBuilder, ReactiveFormsModule, Validators } from '@angular/forms';
import { ActivatedRoute, Router, RouterLink } from '@angular/router';
import { AuthService } from '../../../core/auth/auth.service';
import { TranslationService } from '../../../core/i18n/translation.service';

@Component({
  selector: 'app-sign-in-page',
  imports: [ReactiveFormsModule, RouterLink],
  templateUrl: './sign-in-page.html',
  styleUrl: './sign-in-page.scss',
})
export class SignInPage {
  private readonly fb = inject(FormBuilder);
  private readonly auth = inject(AuthService);
  private readonly router = inject(Router);
  private readonly route = inject(ActivatedRoute);
  protected readonly i18n = inject(TranslationService);

  protected readonly form = this.fb.nonNullable.group({
    email: ['', [Validators.required, Validators.email]],
    password: ['', [Validators.required]],
  });

  protected readonly submitting = signal(false);
  protected readonly errorMessage = signal<string | null>(null);
  protected readonly passwordVisible = signal(false);

  /**
   * Set when the app sent the visitor here rather than the visitor arriving on their own -
   * today only a password change, which revokes every session the account has including the
   * one that asked for it (#59). Read once from the snapshot: nothing navigates between two
   * reasons without remounting this page.
   */
  protected readonly signedOutReason = signal(this.route.snapshot.queryParamMap.get('signedOut'));

  protected togglePasswordVisibility(): void {
    this.passwordVisible.update((visible) => !visible);
  }

  protected submit(): void {
    if (this.form.invalid) {
      this.form.markAllAsTouched();
      return;
    }

    this.submitting.set(true);
    this.errorMessage.set(null);

    this.auth.signIn(this.form.getRawValue()).subscribe({
      next: () => {
        const returnUrl = this.route.snapshot.queryParamMap.get('returnUrl');
        if (returnUrl) {
          this.router.navigateByUrl(returnUrl);
          return;
        }

        // No particular page sent the visitor here, so pick the one that fits their role -
        // an Organizer's front door is the dashboard, everybody else's is the home page.
        this.router.navigateByUrl(this.auth.role() === 'Organizer' ? '/organizer/dashboard' : '/');
      },
      error: (error: unknown) => {
        this.submitting.set(false);

        if (error instanceof HttpErrorResponse && error.status === 401) {
          this.errorMessage.set('signIn.errorInvalidCredentials');
          // Wrong credentials means the password specifically was wrong at least as often
          // as the email was, so retyping it rather than staring at the rejected one is the
          // more useful default - the field is still focusable if that guess is wrong.
          this.form.controls.password.reset('');
          return;
        }

        if (error instanceof HttpErrorResponse && error.status === 429) {
          this.errorMessage.set('signIn.errorRateLimited');
          return;
        }

        this.errorMessage.set('signIn.errorGeneric');
      },
    });
  }
}
