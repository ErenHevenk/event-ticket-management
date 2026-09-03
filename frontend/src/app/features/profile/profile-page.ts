import { DatePipe } from '@angular/common';
import { HttpErrorResponse } from '@angular/common/http';
import { Component, OnInit, inject, signal } from '@angular/core';
import { AbstractControl, FormBuilder, ReactiveFormsModule, ValidationErrors, Validators } from '@angular/forms';
import { AuthService } from '../../core/auth/auth.service';
import { CurrentUserProfile } from '../../core/auth/auth.models';
import { TranslationService } from '../../core/i18n/translation.service';

// Mirrors ChangePasswordCommandValidator on the backend - see sign-up-page.ts, which mirrors
// the same rule for RegisterCommandValidator.
const PASSWORD_STRENGTH_PATTERN = /^(?=.*[a-z])(?=.*[A-Z])(?=.*\d).+$/;

function passwordsMatch(group: AbstractControl): ValidationErrors | null {
  const password = group.get('newPassword')?.value;
  const confirmPassword = group.get('confirmNewPassword')?.value;
  return password && confirmPassword && password !== confirmPassword ? { passwordsMismatch: true } : null;
}

@Component({
  selector: 'app-profile-page',
  imports: [ReactiveFormsModule, DatePipe],
  templateUrl: './profile-page.html',
  styleUrl: './profile-page.scss',
})
export class ProfilePage implements OnInit {
  private readonly fb = inject(FormBuilder);
  private readonly auth = inject(AuthService);
  protected readonly i18n = inject(TranslationService);

  protected readonly profile = signal<CurrentUserProfile | null>(null);
  protected readonly loading = signal(true);
  protected readonly editing = signal(false);
  protected readonly saving = signal(false);
  protected readonly successMessage = signal<string | null>(null);
  protected readonly errorMessage = signal<string | null>(null);

  protected readonly form = this.fb.nonNullable.group({
    name: ['', [Validators.required, Validators.maxLength(150)]],
    email: ['', [Validators.required, Validators.email, Validators.maxLength(256)]],
  });

  protected readonly changingPassword = signal(false);
  protected readonly changingPasswordSaving = signal(false);
  protected readonly passwordSuccessMessage = signal<string | null>(null);
  protected readonly passwordErrorMessage = signal<string | null>(null);

  protected readonly passwordForm = this.fb.nonNullable.group(
    {
      currentPassword: ['', [Validators.required]],
      newPassword: [
        '',
        [Validators.required, Validators.minLength(8), Validators.pattern(PASSWORD_STRENGTH_PATTERN)],
      ],
      confirmNewPassword: ['', [Validators.required]],
    },
    { validators: passwordsMatch },
  );

  ngOnInit(): void {
    this.auth.getCurrentUser().subscribe({
      next: (profile) => {
        this.profile.set(profile);
        this.loading.set(false);
      },
      error: () => {
        this.errorMessage.set('profile.loadError');
        this.loading.set(false);
      },
    });
  }

  protected startEditing(): void {
    const profile = this.profile();
    if (!profile) {
      return;
    }

    this.form.setValue({ name: profile.name, email: profile.email });
    this.successMessage.set(null);
    this.errorMessage.set(null);
    this.editing.set(true);
  }

  protected cancelEditing(): void {
    this.editing.set(false);
  }

  protected submit(): void {
    if (this.form.invalid) {
      this.form.markAllAsTouched();
      return;
    }

    this.saving.set(true);
    this.errorMessage.set(null);

    this.auth.updateProfile(this.form.getRawValue()).subscribe({
      next: (profile) => {
        this.profile.set(profile);
        this.saving.set(false);
        this.editing.set(false);
        this.successMessage.set('profile.saveSuccess');
      },
      error: (error: unknown) => {
        this.saving.set(false);
        this.errorMessage.set(
          error instanceof HttpErrorResponse && error.status === 409
            ? 'profile.saveErrorDuplicate'
            : 'profile.saveErrorGeneric',
        );
      },
    });
  }

  protected startChangingPassword(): void {
    this.passwordForm.reset();
    this.passwordSuccessMessage.set(null);
    this.passwordErrorMessage.set(null);
    this.changingPassword.set(true);
  }

  protected cancelChangingPassword(): void {
    this.changingPassword.set(false);
  }

  protected submitPasswordChange(): void {
    if (this.passwordForm.invalid) {
      this.passwordForm.markAllAsTouched();
      return;
    }

    this.changingPasswordSaving.set(true);
    this.passwordErrorMessage.set(null);

    const { currentPassword, newPassword } = this.passwordForm.getRawValue();

    this.auth.changePassword({ currentPassword, newPassword }).subscribe({
      next: () => {
        this.changingPasswordSaving.set(false);
        this.changingPassword.set(false);
        this.passwordSuccessMessage.set('password.success');
      },
      error: (error: unknown) => {
        this.changingPasswordSaving.set(false);

        if (error instanceof HttpErrorResponse && error.status === 401) {
          this.passwordErrorMessage.set('password.errorWrongCurrent');
          this.passwordForm.controls.currentPassword.reset('');
          return;
        }

        this.passwordErrorMessage.set('password.errorGeneric');
      },
    });
  }
}
