import {
  ChangeDetectionStrategy,
  Component,
  DestroyRef,
  computed,
  inject,
  input,
  signal,
} from '@angular/core';
import {
  AbstractControl,
  FormBuilder,
  ReactiveFormsModule,
  ValidationErrors,
  Validators,
} from '@angular/forms';
import { KeyValuePipe } from '@angular/common';
import { Router, RouterLink } from '@angular/router';
import { takeUntilDestroyed, toObservable } from '@angular/core/rxjs-interop';
import { debounceTime, distinctUntilChanged, filter } from 'rxjs';
import { AiDescriptionAssistant } from '../../ai/ai-description-assistant/ai-description-assistant';
import { TranslationService } from '../../../core/i18n/translation.service';
import { CategoriesApiService } from '../../categories/categories-api.service';
import { Category } from '../../categories/categories.models';
import { VenuesApiService } from '../../venues/venues-api.service';
import { Venue } from '../../venues/venues.models';
import { EventsApiService } from '../events-api.service';
import {
  EventDetail,
  EventWriteRequest,
  MAX_DESCRIPTION_LENGTH,
  MAX_TITLE_LENGTH,
  holdsTheVenue,
  isEditable,
  overlaps,
} from '../events.models';

/**
 * Mirrors `EventRules.HasCoherentSchedule`, which the API enforces in
 * `CreateEventCommandValidator` and `UpdateEventCommandValidator`.
 *
 * These three were the only rules on this form that were not mirrored, so they were the only
 * ones a save had to reach the server to discover - and the server answers in English on
 * purpose, since ADR-0012 pins it to the invariant culture so an identical request cannot
 * answer differently depending on who started the API. That is right for the API and wrong
 * for the person reading it, which is what checking here fixes: the message never has to
 * come back from a layer that is deliberately not translated.
 *
 * A group validator rather than three computed signals, so `form.invalid` is genuinely true.
 * The submit guard and the incomplete-form summary then need no special case for these.
 */
function coherentSchedule(group: AbstractControl): ValidationErrors | null {
  const { startDate, endDate, registrationStartDate, registrationEndDate } = group.value as
    Record<string, string>;

  const at = (value: string): number | null => {
    const time = new Date(value).getTime();
    return value && !Number.isNaN(time) ? time : null;
  };

  const start = at(startDate);
  const end = at(endDate);
  const opens = at(registrationStartDate);
  const closes = at(registrationEndDate);

  const errors: ValidationErrors = {};

  // Each is checked only once both of its dates are there. A half-filled form is incomplete,
  // not incoherent, and the required-field errors already say so.
  if (start !== null && end !== null && end <= start) {
    errors['endsBeforeStart'] = true;
  }

  if (opens !== null && closes !== null && closes <= opens) {
    errors['registrationClosesBeforeItOpens'] = true;
  }

  if (start !== null && closes !== null && closes > start) {
    errors['registrationClosesAfterStart'] = true;
  }

  return Object.keys(errors).length > 0 ? errors : null;
}

/**
 * Create and edit, in one screen, because the two differ only in whether an id was supplied.
 *
 * Every check here is a mirror of one the API makes, and the API is the one that decides.
 * The point of mirroring them is that an organizer finds out while they are typing rather
 * than after pressing save, not that the browser is trusted with the rule.
 */
@Component({
  selector: 'app-event-form',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [AiDescriptionAssistant, KeyValuePipe, ReactiveFormsModule, RouterLink],
  templateUrl: './event-form.html',
  styleUrl: './event-form.scss',
})
export class EventForm {
  private readonly api = inject(EventsApiService);
  private readonly venuesApi = inject(VenuesApiService);
  private readonly categoriesApi = inject(CategoriesApiService);
  private readonly router = inject(Router);
  private readonly destroyRef = inject(DestroyRef);
  private readonly builder = inject(FormBuilder);
  protected readonly i18n = inject(TranslationService);

  /**
   * Passed by the page component that hosts this form; null means "creating".
   *
   * The router never sets this. A route pointing straight at this component would assign
   * `undefined` to every input it has no parameter for, wiping the default - see ADR-0500.
   */
  readonly eventId = input<string | null>(null);

  protected readonly maxTitleLength = MAX_TITLE_LENGTH;
  protected readonly maxDescriptionLength = MAX_DESCRIPTION_LENGTH;

  protected readonly venues = signal<Venue[]>([]);
  protected readonly categories = signal<Category[]>([]);

  protected readonly loading = signal(false);
  protected readonly saving = signal(false);
  protected readonly loadFailed = signal(false);
  protected readonly errorDetail = signal<string | null>(null);
  protected readonly fieldErrors = signal<Record<string, string[]>>({});

  /**
   * Whether Save has been pressed at least once.
   *
   * The summary under the buttons hangs off this rather than off `form.touched`, which goes
   * true the moment somebody tabs out of the title - so a form nobody has tried to save yet
   * would sit there telling them it is incomplete before they had a chance.
   */
  protected readonly attemptedSave = signal(false);

  /**
   * What the summary line asks about: pressed Save, and it went nowhere.
   *
   * `form.invalid` is a plain property rather than a signal, so reading `formValue()` first
   * is what makes this recompute as the organizer fixes things - the same way `exceedsVenue`
   * below depends on it. Without that the message would appear once and never clear.
   */
  protected readonly blockedByOwnFields = computed(() => {
    this.formValue();
    return this.attemptedSave() && this.form.invalid;
  });

  /** The event being edited, or null while creating. */
  protected readonly existing = signal<EventDetail | null>(null);

  protected readonly clash = signal<string | null>(null);

  protected readonly form = this.builder.nonNullable.group({
    title: ['', [Validators.required, Validators.maxLength(MAX_TITLE_LENGTH)]],
    description: ['', [Validators.maxLength(MAX_DESCRIPTION_LENGTH)]],
    imageUrl: [''],
    categoryId: ['', [Validators.required]],
    venueId: ['', [Validators.required]],
    startDate: ['', [Validators.required]],
    endDate: ['', [Validators.required]],
    registrationStartDate: ['', [Validators.required]],
    registrationEndDate: ['', [Validators.required]],
    capacity: [50, [Validators.required, Validators.min(1)]],

    // The last two are not event fields and are never sent to the API. The brief asks the
    // organizer for a target audience and a few notes when generating a description, so they
    // live on the form as inputs to that and nowhere else.
    targetAudience: [''],
    notes: [''],
  }, { validators: coherentSchedule });

  /**
   * The schedule validator's findings, re-read whenever the form changes.
   *
   * `form.errors` is a plain property, so reading `formValue()` first is what makes these
   * appear and clear as dates are typed - the same dependency `exceedsVenue` relies on.
   */
  private readonly scheduleErrors = computed<ValidationErrors>(() => {
    this.formValue();
    return this.form.errors ?? {};
  });

  protected readonly endsBeforeStart = computed(
    () => this.scheduleErrors()['endsBeforeStart'] === true,
  );

  protected readonly registrationClosesBeforeItOpens = computed(
    () => this.scheduleErrors()['registrationClosesBeforeItOpens'] === true,
  );

  protected readonly registrationClosesAfterStart = computed(
    () => this.scheduleErrors()['registrationClosesAfterStart'] === true,
  );

  protected readonly isEditing = computed(() => this.eventId() !== null);

  protected readonly selectedVenue = computed(() => {
    const id = this.formValue().venueId;
    return this.venues().find((venue) => venue.id === id) ?? null;
  });

  /** Mirrors EventRules.FitsInVenue. */
  protected readonly exceedsVenue = computed(() => {
    const venue = this.selectedVenue();
    const capacity = Number(this.formValue().capacity) || 0;

    return venue !== null && capacity > venue.capacity;
  });

  // --- what the description assistant is given ----------------------------------------
  //
  // It takes named fields and builds no prompt of its own; the backend decides what is
  // actually asked (ADR-0009). Category goes as the name rather than the id, because the id
  // means nothing to a language model.

  protected readonly assistCategory = computed(() => {
    const id = this.formValue().categoryId;
    return this.categories().find((category) => category.id === id)?.name ?? '';
  });

  /** Whole hours between start and end, or null while either is missing or unparseable. */
  protected readonly assistDuration = computed(() => {
    const { startDate, endDate } = this.formValue();
    const start = new Date(startDate).getTime();
    const end = new Date(endDate).getTime();

    if (!startDate || !endDate || Number.isNaN(start) || Number.isNaN(end) || end <= start) {
      return null;
    }

    return Math.round((end - start) / 3_600_000);
  });

  protected readonly canSubmit = computed(
    () => !this.saving() && !this.exceedsVenue(),
  );

  /** Only a draft can be sent for approval, so on anything else the button goes away. */
  protected readonly canSubmitForApproval = computed(() => {
    const current = this.existing();
    return current === null || current.status === 'Draft';
  });

  /**
   * The form's value, mirrored into a signal so the venue hint, the capacity warning and the
   * assistant's inputs are all computed from one place rather than recalculated by hand.
   */
  private readonly formValue = signal(this.form.getRawValue());

  constructor() {
    this.venuesApi
      .list()
      .pipe(takeUntilDestroyed())
      .subscribe({
        next: (page) => this.venues.set(page.items),
        error: () => this.venues.set([]),
      });

    this.categoriesApi
      .list()
      .pipe(takeUntilDestroyed())
      .subscribe({
        next: (categories) => this.categories.set(categories),
        error: () => this.categories.set([]),
      });

    this.form.valueChanges
      .pipe(takeUntilDestroyed())
      .subscribe(() => this.formValue.set(this.form.getRawValue()));

    // The clash lookup is debounced: it fires while dates are being typed.
    this.form.valueChanges
      .pipe(debounceTime(400), takeUntilDestroyed())
      .subscribe(() => this.checkForClash());

    // Reacting to the input rather than reading it here. An input arrives after the
    // constructor has run, so reading it at this point would always see the default and the
    // edit screen would silently open empty - which is exactly what the route spec caught.
    toObservable(this.eventId)
      .pipe(
        filter((id): id is string => id !== null),
        distinctUntilChanged(),
        takeUntilDestroyed(),
      )
      .subscribe((id) => this.load(id));
  }

  /**
   * A draft the organizer accepted from the assistant. It lands in the description control
   * like anything they typed, and saving stays a separate, deliberate action - nothing
   * generated is published on its own.
   */
  protected acceptDescription(text: string): void {
    this.form.controls.description.setValue(text);
    this.form.controls.description.markAsDirty();
  }

  protected saveDraft(): void {
    this.submit(false);
  }

  protected saveAndSubmitForApproval(): void {
    this.submit(true);
  }

  private submit(forApproval: boolean): void {
    this.form.markAllAsTouched();
    this.attemptedSave.set(true);
    this.errorDetail.set(null);
    this.fieldErrors.set({});

    if (this.form.invalid || this.exceedsVenue()) {
      // Nothing is sent, and until this was reported twice nothing was said either: the
      // button stays enabled, so pressing it looked exactly like a broken button. The
      // per-field errors and the summary under the buttons are what answer "why".
      return;
    }

    this.saving.set(true);

    const body = this.toRequest();
    const id = this.eventId();
    const save = id ? this.api.update(id, body) : this.api.create(body);

    save.pipe(takeUntilDestroyed(this.destroyRef)).subscribe({
      next: (saved) => {
        if (forApproval) {
          this.submitThen(saved);
          return;
        }

        this.saving.set(false);
        void this.router.navigate(['/events', saved.id]);
      },
      error: (error) => this.showError(error),
    });
  }

  /**
   * Saving and submitting are two calls, and the save has already succeeded by the time the
   * submission is refused. The organizer is told exactly that, and kept on the form, rather
   * than being left to guess whether their edit survived.
   *
   * Submitting is also where the venue is claimed now (ADR-0206), so the refusal this
   * reports is most often a room somebody else took first.
   */
  private submitThen(saved: EventDetail): void {
    this.api
      .submitForApproval(saved.id)
      .pipe(takeUntilDestroyed(this.destroyRef))
      .subscribe({
        next: () => {
          this.saving.set(false);

          // Back to the list rather than to the event's own page. A submission is the point
          // where the organizer stops being able to do anything with it - it is waiting on
          // an Admin, it is invisible to participants (rule 1), and its detail page offers
          // no move they are allowed to make. The list at least shows it sitting in the
          // queue among the rest of their work, which is the question they now have.
          //
          // Saving a draft still goes to the detail page, and deliberately: a draft is
          // something they are still working on, and that page is where Edit is.
          void this.router.navigate(['/organizer/events']);
        },
        error: (error: { error?: { detail?: string } }) => {
          this.saving.set(false);
          this.existing.set(saved);
          this.errorDetail.set(
            this.i18n.t('eventForm.submitFailed', {
              detail: error?.error?.detail ?? this.i18n.t('eventForm.submitFailedFallback'),
            }),
          );
        },
      });
  }

  private showError(error: {
    status?: number;
    error?: { detail?: string; errors?: Record<string, string[]> };
  }): void {
    this.saving.set(false);

    if (error?.status === 400 && error.error?.errors) {
      this.fieldErrors.set(error.error.errors);
      return;
    }

    this.errorDetail.set(error?.error?.detail ?? this.i18n.t('eventForm.genericSaveError'));
  }

  private load(id: string): void {
    this.loading.set(true);

    this.api
      .byId(id)
      .pipe(takeUntilDestroyed(this.destroyRef))
      .subscribe({
        next: (event) => {
          this.existing.set(event);
          this.loading.set(false);

          this.form.patchValue({
            title: event.title,
            description: event.description ?? '',
            imageUrl: event.imageUrl ?? '',
            categoryId: event.categoryId,
            venueId: event.venueId,
            startDate: toInputValue(event.startDate),
            endDate: toInputValue(event.endDate),
            registrationStartDate: toInputValue(event.registrationStartDate),
            registrationEndDate: toInputValue(event.registrationEndDate),
            capacity: event.capacity,
          });

          if (!isEditable(event.status)) {
            this.form.disable();
            this.errorDetail.set(this.i18n.t('eventForm.readOnly', { status: event.status }));
          }
        },
        error: () => {
          this.loading.set(false);
          this.loadFailed.set(true);
        },
      });
  }

  /**
   * The warning shown while the form is being filled in. It asks the API for the venue's
   * own schedule over the window and compares the ranges the same way the server does -
   * half-open, so back-to-back bookings are not reported as a clash.
   */
  private checkForClash(): void {
    const { venueId, startDate, endDate } = this.form.getRawValue();

    if (!venueId || !startDate || !endDate) {
      this.clash.set(null);
      return;
    }

    const start = toIso(startDate);
    const end = toIso(endDate);

    if (!start || !end) {
      this.clash.set(null);
      return;
    }

    // A window either side of the event is enough: anything that could overlap it starts
    // before it ends, and nothing that starts a day later can.
    this.api
      .venueSchedule(venueId, shiftDays(start, -1), shiftDays(end, 1))
      .pipe(takeUntilDestroyed(this.destroyRef))
      .subscribe({
        next: (page) => {
          const editingId = this.eventId();

          const conflict = page.items.find(
            (item) =>
              item.id !== editingId &&
              holdsTheVenue(item.status) &&
              overlaps(start, end, item.startDate, item.endDate),
          );

          this.clash.set(
            conflict
              ? this.i18n.t('eventForm.clash', { venue: conflict.venueName, title: conflict.title })
              : null,
          );
        },
        // A failed warning is not worth an error message; the save still refuses properly.
        error: () => this.clash.set(null),
      });
  }

  private toRequest(): EventWriteRequest {
    const value = this.form.getRawValue();

    return {
      venueId: value.venueId,
      categoryId: value.categoryId,
      title: value.title.trim(),
      description: value.description.trim() || null,
      imageUrl: value.imageUrl.trim() || null,
      startDate: toIso(value.startDate)!,
      endDate: toIso(value.endDate)!,
      registrationStartDate: toIso(value.registrationStartDate)!,
      registrationEndDate: toIso(value.registrationEndDate)!,
      capacity: Number(value.capacity),
    };
  }
}

/** `datetime-local` gives local wall-clock text; the API wants an instant. */
function toIso(value: string): string | null {
  if (!value) {
    return null;
  }

  const parsed = new Date(value);
  return Number.isNaN(parsed.getTime()) ? null : parsed.toISOString();
}

/** And back again, in the viewer's own zone, which is what the input expects. */
function toInputValue(iso: string): string {
  const date = new Date(iso);
  const pad = (n: number) => String(n).padStart(2, '0');

  return (
    `${date.getFullYear()}-${pad(date.getMonth() + 1)}-${pad(date.getDate())}` +
    `T${pad(date.getHours())}:${pad(date.getMinutes())}`
  );
}

function shiftDays(iso: string, days: number): string {
  const date = new Date(iso);
  date.setDate(date.getDate() + days);
  return date.toISOString();
}
