
import { HttpErrorResponse } from '@angular/common/http';
import { Component, OnInit, inject, signal } from '@angular/core';
import { Router } from '@angular/router';
import { AbstractControl, FormBuilder, ReactiveFormsModule, ValidationErrors, Validators } from '@angular/forms';
import { AuthService } from '../../core/auth/auth.service';
import { CurrentUserProfile, Gender, Nationality } from '../../core/auth/auth.models';
import { TranslationService } from '../../core/i18n/translation.service';
import { LocalisedDatePipe } from '../../core/i18n/localised-date.pipe';

/** In the order offered - see ADR-0104 for why the vocabulary itself is fixed here. */
export const GENDERS: readonly Gender[] = ['Female', 'Male', 'PreferNotToSay'];
export const NATIONALITIES: readonly Nationality[] =
  ['UnitedKingdom', 'Turkiye', 'Deutschland', 'Russia', 'Italia', 'France', 'Other'];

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
  imports: [ReactiveFormsModule, LocalisedDatePipe],
  templateUrl: './profile-page.html',
  styleUrl: './profile-page.scss',
})
export class ProfilePage implements OnInit {
  private readonly fb = inject(FormBuilder);
  private readonly auth = inject(AuthService);
  private readonly router = inject(Router);
  protected readonly i18n = inject(TranslationService);

  protected readonly profile = signal<CurrentUserProfile | null>(null);
  protected readonly loading = signal(true);
  protected readonly editing = signal(false);
  protected readonly saving = signal(false);
  protected readonly successMessage = signal<string | null>(null);
  protected readonly errorMessage = signal<string | null>(null);

  protected readonly genders = GENDERS;
  protected readonly nationalities = NATIONALITIES;

  protected readonly form = this.fb.nonNullable.group({
    name: ['', [Validators.required, Validators.maxLength(150)]],
    email: ['', [Validators.required, Validators.email, Validators.maxLength(256)]],
    dateOfBirth: [''],
    gender: [''],
    nationality: [''],
    // Always starts blank, regardless of whether one is already on file - see
    // UpdateProfileRequest's own doc comment for why blank means "leave it as it is" here
    // and nowhere else on this form.
    nationalIdNumber: [''],
  });

  protected readonly changingPassword = signal(false);
  protected readonly changingPasswordSaving = signal(false);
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

    this.form.setValue({
      name: profile.name,
      email: profile.email,
      dateOfBirth: profile.dateOfBirth ?? '',
      gender: profile.gender ?? '',
      nationality: profile.nationality ?? '',
      // Never prefilled from the masked value - there is nothing genuine in it to edit.
      nationalIdNumber: '',
    });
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

    const raw = this.form.getRawValue();

    this.auth
      .updateProfile({
        name: raw.name,
        email: raw.email,
        dateOfBirth: raw.dateOfBirth || null,
        gender: (raw.gender || null) as Gender | null,
        nationality: (raw.nationality || null) as Nationality | null,
        nationalIdNumber: raw.nationalIdNumber || null,
      })
      .subscribe({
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

        // The server has just ended every session this account has, this one included (#59).
        // So there is nothing left on this screen that still works, and the honest thing is to
        // leave now and say why - rather than let the page keep rendering until the access
        // token expires and the app bounces to sign-in with no explanation.
        this.auth.signOut();
        this.router.navigate(['/sign-in'], { queryParams: { signedOut: 'password' } });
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
