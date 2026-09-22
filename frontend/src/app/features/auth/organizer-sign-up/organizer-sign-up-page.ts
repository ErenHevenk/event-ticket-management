import { HttpErrorResponse } from '@angular/common/http';
import { Component, inject, signal } from '@angular/core';
import { AbstractControl, FormBuilder, ReactiveFormsModule, ValidationErrors, Validators } from '@angular/forms';
import { Router, RouterLink } from '@angular/router';
import { AuthService } from '../../../core/auth/auth.service';
import { TranslationService } from '../../../core/i18n/translation.service';

// Mirrors RegisterOrganizerCommandValidator on the backend.
const PASSWORD_STRENGTH_PATTERN = /^(?=.*[a-z])(?=.*[A-Z])(?=.*\d).+$/;
const PHONE_PATTERN = /^[0-9+()\-\s]{7,30}$/;

function passwordsMatch(group: AbstractControl): ValidationErrors | null {
  const password = group.get('password')?.value;
  const confirmPassword = group.get('confirmPassword')?.value;
  return password && confirmPassword && password !== confirmPassword ? { passwordsMismatch: true } : null;
}

/**
 * The organizer counterpart to SignUpPage: same form mechanics, a different field set
 * (organization name, phone) and a different destination on success - the account is created
 * unapproved, so it lands on the dashboard that explains that rather than on /profile.
 */
@Component({
  selector: 'app-organizer-sign-up-page',
  imports: [ReactiveFormsModule, RouterLink],
  templateUrl: './organizer-sign-up-page.html',
  styleUrl: './organizer-sign-up-page.scss',
})
export class OrganizerSignUpPage {
  private readonly fb = inject(FormBuilder);
  private readonly auth = inject(AuthService);
  private readonly router = inject(Router);
  protected readonly i18n = inject(TranslationService);

  protected readonly form = this.fb.nonNullable.group(
    {
      name: ['', [Validators.required, Validators.maxLength(150)]],
      organizationName: ['', [Validators.required, Validators.maxLength(200)]],
      email: ['', [Validators.required, Validators.email, Validators.maxLength(256)]],
      phone: ['', [Validators.required, Validators.pattern(PHONE_PATTERN)]],
      password: ['', [Validators.required, Validators.minLength(8), Validators.pattern(PASSWORD_STRENGTH_PATTERN)]],
      confirmPassword: ['', [Validators.required]],
    },
    { validators: passwordsMatch },
  );

  protected readonly submitting = signal(false);
  protected readonly errorMessage = signal<string | null>(null);
  protected readonly passwordVisible = signal(false);
  protected readonly confirmPasswordVisible = signal(false);

  protected togglePasswordVisibility(): void {
    this.passwordVisible.update((visible) => !visible);
  }

  protected toggleConfirmPasswordVisibility(): void {
    this.confirmPasswordVisible.update((visible) => !visible);
  }

  protected submit(): void {
    if (this.form.invalid) {
      this.form.markAllAsTouched();
      return;
    }

    this.submitting.set(true);
    this.errorMessage.set(null);

    const { name, organizationName, email, phone, password } = this.form.getRawValue();

    this.auth.registerOrganizer({ name, organizationName, email, phone, password }).subscribe({
      next: () => this.router.navigateByUrl('/organizer/dashboard'),
      error: (error: unknown) => {
        this.submitting.set(false);

        if (error instanceof HttpErrorResponse && error.status === 409) {
          this.errorMessage.set('organizerSignUp.errorDuplicate');
          return;
        }

        if (error instanceof HttpErrorResponse && error.status === 429) {
          this.errorMessage.set('organizerSignUp.errorRateLimited');
          return;
        }

        this.errorMessage.set('organizerSignUp.errorGeneric');
      },
    });
  }
}
