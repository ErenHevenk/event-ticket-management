
import { HttpErrorResponse } from '@angular/common/http';
import { Component, OnInit, inject, signal } from '@angular/core';
import { Router } from '@angular/router';
import { AbstractControl, FormBuilder, ReactiveFormsModule, ValidationErrors, Validators } from '@angular/forms';
import { AuthService } from '../../core/auth/auth.service';
import { CurrentUserProfile, Gender, Nationality } from '../../core/auth/auth.models';
import { FieldSelect, FieldSelectOption } from '../../core/forms/field-select/field-select';
import { TranslationService } from '../../core/i18n/translation.service';
import { LocalisedDatePipe } from '../../core/i18n/localised-date.pipe';

/** In the order offered - see ADR-0104 for why the vocabulary itself is fixed here. */
export const GENDERS: readonly Gender[] = ['Female', 'Male', 'PreferNotToSay'];
export const NATIONALITIES: readonly Nationality[] =
  ['UnitedKingdom', 'Turkiye', 'Deutschland', 'Russia', 'Italia', 'France', 'Other'];

// Mirrors ChangePasswordCommandValidator on the backend - see sign-up-page.ts, which mirrors
// the same rule for RegisterCommandValidator.
const PASSWORD_STRENGTH_PATTERN = /^(?=.*[a-z])(?=.*[A-Z])(?=.*\d).+$/;

// --- a refused save, turned into something this screen can say (#158) ---------------------
//
// The server already explains itself: a 400 carries FluentValidation's per-field failures. What
// it cannot do is say it in the reader's language - FluentValidation is pinned to the invariant
// culture (ADR-0012), deliberately, so every message in that response is English. Rendering one
// would ship English onto a screen translated into six languages, which is the gap #83 was filed
// for. So the message strings are never read: the field name says *where*, the error code says
// *why*, and both are looked up below.

/**
 * Server property name to the form control it belongs to. Written out rather than lower-casing
 * the first letter, because this project runs on tr-TR machines where case conversion is a trap
 * worth not introducing for the sake of six entries.
 */
const FIELD_BY_SERVER_NAME: Readonly<Record<string, string>> = {
  Name: 'name',
  Email: 'email',
  DateOfBirth: 'dateOfBirth',
  Gender: 'gender',
  Nationality: 'nationality',
  NationalIdNumber: 'nationalIdNumber',
};

/** What to render for one field: a translation key, and whatever fills its `{placeholders}`. */
export interface FieldError {
  readonly key: string;
  readonly params?: Record<string, string | number>;
}

/**
 * The numbers the messages quote. `ProfileRules` on the backend is the authority - these are
 * here so the six translations say `{minimumAge}` rather than each baking in a `13` that would
 * quietly go stale in five languages the day the rule moves.
 */
const PROFILE_LIMITS = {
  minimumAge: 13,
  earliestYear: 1900,
  turkishIdentityNumberLength: 11,
  passportMinimumLength: 6,
  passportMaximumLength: 20,
} as const;

/** ProfileErrorCodes on the backend. A code with no entry here falls back per field. */
const ERROR_BY_CODE: Readonly<Record<string, FieldError>> = {
  PROFILE_DATE_OF_BIRTH_IMPLAUSIBLE: {
    key: 'profile.error.dateOfBirthImplausible',
    params: { earliestYear: PROFILE_LIMITS.earliestYear, minimumAge: PROFILE_LIMITS.minimumAge },
  },
  PROFILE_NATIONALITY_REQUIRED_FOR_ID_NUMBER: {
    key: 'profile.error.nationalityRequiredForIdNumber',
  },
  PROFILE_TURKISH_IDENTITY_NUMBER_FORMAT: {
    key: 'profile.error.turkishIdentityNumberFormat',
    params: { length: PROFILE_LIMITS.turkishIdentityNumberLength },
  },
  PROFILE_PASSPORT_NUMBER_FORMAT: {
    key: 'profile.error.passportNumberFormat',
    params: {
      minimum: PROFILE_LIMITS.passportMinimumLength,
      maximum: PROFILE_LIMITS.passportMaximumLength,
    },
  },
};

/**
 * Where a rule carries no code of its own - FluentValidation's built-in `NotEmptyValidator` and
 * friends - the field alone still beats a generic banner: "this box is the problem" is true and
 * useful even when the precise reason is not translated yet.
 */
const FALLBACK_ERROR_BY_FIELD: Readonly<Record<string, FieldError>> = {
  name: { key: 'profile.nameRequired' },
  email: { key: 'profile.emailInvalid' },
};

const GENERIC_FIELD_ERROR: FieldError = { key: 'profile.error.field' };

/**
 * A ValidationProblemDetails body to `{ formControlName: translationKey }`. Returns nothing at
 * all when the body is not one, or names only fields this form does not show - the caller falls
 * back to the banner rather than refusing silently, which is what an unrecognised 400 used to do
 * to every refusal.
 */
function mapValidationErrors(body: unknown): Record<string, FieldError> {
  if (typeof body !== 'object' || body === null) {
    return {};
  }

  const errors = (body as { errors?: Record<string, readonly string[]> }).errors;
  const codes = (body as { errorCodes?: Record<string, readonly string[]> }).errorCodes ?? {};

  if (typeof errors !== 'object' || errors === null) {
    return {};
  }

  const mapped: Record<string, FieldError> = {};

  for (const serverName of Object.keys(errors)) {
    const field = FIELD_BY_SERVER_NAME[serverName];

    if (!field) {
      continue;
    }

    // First code only: the validator's When clauses make the rules on a field mutually
    // exclusive, and two messages stacked under one box would contradict each other anyway.
    const code = codes[serverName]?.[0];

    mapped[field] =
      (code ? ERROR_BY_CODE[code] : undefined) ?? FALLBACK_ERROR_BY_FIELD[field] ?? GENERIC_FIELD_ERROR;
  }

  return mapped;
}

function passwordsMatch(group: AbstractControl): ValidationErrors | null {
  const password = group.get('newPassword')?.value;
  const confirmPassword = group.get('confirmNewPassword')?.value;
  return password && confirmPassword && password !== confirmPassword ? { passwordsMismatch: true } : null;
}

@Component({
  selector: 'app-profile-page',
  imports: [FieldSelect, ReactiveFormsModule, LocalisedDatePipe],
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

  /** Form control name to what the last refused save objected to, if anything. */
  protected readonly serverFieldErrors = signal<Readonly<Record<string, FieldError>>>({});

  protected readonly genders = GENDERS;
  protected readonly nationalities = NATIONALITIES;

  protected genderOptions(): readonly FieldSelectOption[] {
    return [
      { value: '', label: this.i18n.t('profile.choose') },
      ...this.genders.map((option) => ({
        value: option,
        label: this.i18n.t('profile.gender.' + option),
      })),
    ];
  }

  protected nationalityOptions(): readonly FieldSelectOption[] {
    return [
      { value: '', label: this.i18n.t('profile.choose') },
      ...this.nationalities.map((option) => ({
        value: option,
        label: this.i18n.t('profile.nationality.' + option),
      })),
    ];
  }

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
    this.serverFieldErrors.set({});
    this.editing.set(true);
  }

  /** What the server said about this field, if it said anything. */
  protected serverFieldError(field: string): FieldError | null {
    return this.serverFieldErrors()[field] ?? null;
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
    this.serverFieldErrors.set({});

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
          this.showSaveFailure(error);
        },
      });
  }

  private showSaveFailure(error: unknown): void {
    if (!(error instanceof HttpErrorResponse)) {
      this.errorMessage.set('profile.saveErrorGeneric');
      return;
    }

    // The only conflict this endpoint raises is an email another account already holds. It
    // arrives as a plain ProblemDetails rather than a validation failure, so there is no field
    // name in the response to read - it is named here instead, because the participant still
    // has to know which of the six boxes to change.
    if (error.status === 409) {
      this.serverFieldErrors.set({ email: { key: 'profile.saveErrorDuplicate' } });
      this.errorMessage.set('profile.saveErrorFields');
      return;
    }

    if (error.status === 400) {
      const fieldErrors = mapValidationErrors(error.error);

      if (Object.keys(fieldErrors).length > 0) {
        this.serverFieldErrors.set(fieldErrors);
        this.errorMessage.set('profile.saveErrorFields');
        return;
      }
    }

    this.errorMessage.set('profile.saveErrorGeneric');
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
