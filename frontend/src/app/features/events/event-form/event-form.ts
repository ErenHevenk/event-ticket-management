import {
  ChangeDetectionStrategy,
  Component,
  DestroyRef,
  ElementRef,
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
import { AuthService } from '../../../core/auth/auth.service';
import { FieldSelect, FieldSelectOption } from '../../../core/forms/field-select/field-select';
import { TranslationService } from '../../../core/i18n/translation.service';
import { CategoriesApiService } from '../../categories/categories-api.service';
import { Category, categoryLabel } from '../../categories/categories.models';
import { VenuesApiService } from '../../venues/venues-api.service';
import { Venue } from '../../venues/venues.models';
import { EventsApiService } from '../events-api.service';
import {
  ATTENDEE_FIELDS,
  AttendeeField,
  EventDetail,
  EventWriteRequest,
  MAX_DESCRIPTION_LENGTH,
  MAX_IMAGE_URL_LENGTH,
  MAX_TITLE_LENGTH,
  attendeeFieldsAreMutable,
  holdsTheVenue,
  isAttendeeFieldOptional,
  isEditable,
  overlaps,
} from '../events.models';

/**
 * The controls that complain when they are wrong. Spelled out rather than derived from the
 * form so that a name mistyped in the template is a build error and not a field that
 * quietly never reports anything.
 */
type ValidatedField =
  | 'title'
  | 'categoryId'
  | 'venueId'
  | 'startDate'
  | 'endDate'
  | 'registrationStartDate'
  | 'registrationEndDate'
  | 'capacity'
  | 'price'
  | 'coverImageUrl'
  | 'posterImageUrl';

/**
 * Mirrors `EventRules.HasCoherentSchedule`, which the API enforces in
 * `CreateEventCommandValidator` and `UpdateEventCommandValidator`.
 *
 * These three were the last rules on this form not checked here, so a save had to reach the
 * API to discover them - and the API answers in English **on purpose**: ADR-0012 pins
 * FluentValidation to the invariant culture so an identical request cannot answer differently
 * depending on whose machine started it. Right for the API, wrong for the person reading it.
 * An organizer with the interface in Turkish got `EndDate: An event must end after it starts.`
 * - the server's sentence with a C# property name in front of it.
 *
 * Checking here is not about distrusting the API, which still decides. It is that the message
 * no longer has to come back from a layer that is deliberately never translated.
 *
 * A group validator rather than three computed signals, because `submit` already refuses on
 * `form.invalid` - so the refusal note, the focus move and the early return all work with no
 * change to any of them.
 */
/**
 * A photograph field holds a web address, and says so in its own language.
 *
 * The obvious way to say that is `type="url"`, and it is the wrong way here. The browser
 * then has its own opinion about the value, in **its** interface language rather than the
 * one this application is set to - so an organizer reading Turkish can be told
 * "Please enter a URL." in whatever language the browser happens to be. Two messages in two
 * languages for one mistake is what #195 asks not to happen.
 *
 * Measured rather than reasoned about: with `type="url"` the field really does report
 * `validity.typeMismatch` and carry a `validationMessage` this application never wrote and
 * cannot translate. So the input is plain text with `inputmode="url"` - the phone keyboard
 * without the browser's commentary - and this says what a URL is.
 *
 * Deliberately forgiving, and deliberately stricter than the API, which asks only that the
 * field is not empty and fits in 1000 characters. Refusing here is not distrust of the API;
 * it is that a typed address that cannot be a picture costs a round trip to find out, and
 * the answer that comes back is not in the reader's language. Same reasoning as
 * `coherentSchedule` above.
 */
function webAddress(control: AbstractControl): ValidationErrors | null {
  const value = (control.value as string | null)?.trim();

  // Empty is `required`'s to complain about, not this one's. Two messages under one field
  // for one empty box is the same fault in a different costume.
  if (!value) {
    return null;
  }

  let parsed: URL;
  try {
    parsed = new URL(value);
  } catch {
    return { notAWebAddress: true };
  }

  // A picture the page can load, so http(s) only: mailto: and javascript: parse perfectly
  // well and are not photographs.
  return parsed.protocol === 'http:' || parsed.protocol === 'https:'
    ? null
    : { notAWebAddress: true };
}

function coherentSchedule(group: AbstractControl): ValidationErrors | null {
  const { startDate, endDate, registrationStartDate, registrationEndDate } =
    group.value as Record<string, string>;

  const at = (value: string): number | null => {
    const time = new Date(value).getTime();
    return value && !Number.isNaN(time) ? time : null;
  };

  const start = at(startDate);
  const end = at(endDate);
  const opens = at(registrationStartDate);
  const closes = at(registrationEndDate);

  const errors: ValidationErrors = {};

  // Each is checked only once both of its dates are there. Half a comparison is an
  // incomplete form, not an incoherent one, and `requiredError` already covers that -
  // complaining earlier would mean arguing with somebody mid-type.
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
  imports: [AiDescriptionAssistant, FieldSelect, KeyValuePipe, ReactiveFormsModule, RouterLink],
  templateUrl: './event-form.html',
  styleUrl: './event-form.scss',
})
export class EventForm {
  private readonly api = inject(EventsApiService);
  private readonly auth = inject(AuthService);
  private readonly venuesApi = inject(VenuesApiService);
  private readonly categoriesApi = inject(CategoriesApiService);
  private readonly router = inject(Router);
  private readonly destroyRef = inject(DestroyRef);
  private readonly builder = inject(FormBuilder);
  protected readonly i18n = inject(TranslationService);
  private readonly host = inject<ElementRef<HTMLElement>>(ElementRef);

  /**
   * Passed by the page component that hosts this form; null means "creating".
   *
   * The router never sets this. A route pointing straight at this component would assign
   * `undefined` to every input it has no parameter for, wiping the default - see ADR-0500.
   */
  readonly eventId = input<string | null>(null);

  protected readonly maxTitleLength = MAX_TITLE_LENGTH;
  protected readonly maxImageUrlLength = MAX_IMAGE_URL_LENGTH;
  protected readonly maxDescriptionLength = MAX_DESCRIPTION_LENGTH;

  /** ADR-0208: the shipped ten read in the chosen language, anything typed reads as typed. */
  protected readonly categoryLabel = (category: Category) => categoryLabel(this.i18n, category);

  protected readonly categoryOptions = computed((): readonly FieldSelectOption[] => [
    { value: '', label: this.i18n.t('eventForm.chooseCategory') },
    ...this.categories().map((category) => ({
      value: category.id,
      label: this.categoryLabel(category),
    })),
  ]);

  protected readonly venueOptions = computed((): readonly FieldSelectOption[] => [
    { value: '', label: this.i18n.t('eventForm.chooseVenue') },
    ...this.venues().map((venue) => ({
      value: venue.id,
      label: `${venue.name} (${venue.capacity} seats)`,
    })),
  ]);

  protected readonly attendeeFields = ATTENDEE_FIELDS;
  protected readonly isAttendeeFieldOptional = isAttendeeFieldOptional;

  /**
   * Whether the picker still accepts changes. Mirrors EventRules.RequiredFieldsAreMutable:
   * only a Draft. On anything else the API answers 409, so the controls go dead rather than
   * offering a change that cannot land - unlike the save buttons, where pressing is how the
   * organizer finds out what is missing. There is nothing to find out here: the answer is
   * "not any more", and it is written beside the group.
   *
   * Creating counts as mutable - there is no event yet, so it starts as a Draft.
   */
  protected readonly attendeeFieldsLocked = computed(() => {
    const current = this.existing();
    return current !== null && !attendeeFieldsAreMutable(current.status);
  });

  protected readonly venues = signal<Venue[]>([]);
  protected readonly categories = signal<Category[]>([]);

  protected readonly loading = signal(false);
  protected readonly saving = signal(false);
  protected readonly loadFailed = signal(false);
  protected readonly errorDetail = signal<string | null>(null);
  protected readonly fieldErrors = signal<Record<string, string[]>>({});

  /** The event being edited, or null while creating. */
  protected readonly existing = signal<EventDetail | null>(null);

  protected readonly clash = signal<string | null>(null);

  /**
   * Set when a press was refused because the form is not fit to send, and cleared by the
   * next press that gets through. Without it the refusal is invisible: the early return in
   * `submit` sends nothing, says nothing, and leaves the page exactly as it was.
   */
  protected readonly submitRefused = signal(false);

  protected readonly form = this.builder.nonNullable.group({
    title: ['', [Validators.required, Validators.maxLength(MAX_TITLE_LENGTH)]],
    description: ['', [Validators.maxLength(MAX_DESCRIPTION_LENGTH)]],
    // Both required, and separately, so the message under a field is about that field
    // (ADR-0212). maxLength mirrors EventRules.MaxImageUrlLength; the API refuses either way.
    coverImageUrl: [
      '',
      [Validators.required, Validators.maxLength(MAX_IMAGE_URL_LENGTH), webAddress],
    ],
    posterImageUrl: [
      '',
      [Validators.required, Validators.maxLength(MAX_IMAGE_URL_LENGTH), webAddress],
    ],
    categoryId: ['', [Validators.required]],
    venueId: ['', [Validators.required]],
    startDate: ['', [Validators.required]],
    endDate: ['', [Validators.required]],
    registrationStartDate: ['', [Validators.required]],
    registrationEndDate: ['', [Validators.required]],
    capacity: [50, [Validators.required, Validators.min(1)]],

    // Zero is the default and means free, which is what every event was before ADR-0020 -
    // so min(0), not min(1). Required all the same: an empty box is not a price.
    price: [0, [Validators.required, Validators.min(0)]],

    // The attendee details registration will collect. A nested group rather than a signal
    // beside the form, so one getRawValue() still produces the whole request.
    //
    // The two names are disabled rather than absent: getRawValue() reads disabled controls,
    // so they stay in the request, and a disabled checkbox is exactly what "always collected,
    // not your choice" looks like on screen.
    attendeeDetails: this.builder.nonNullable.group({
      FirstName: [{ value: true, disabled: true }],
      Surname: [{ value: true, disabled: true }],
      DateOfBirth: [false],
      Gender: [false],
      Nationality: [false],
      IdNumber: [false],
    }),

    // The last two are not event fields and are never sent to the API. The brief asks the
    // organizer for a target audience and a few notes when generating a description, so they
    // live on the form as inputs to that and nowhere else.
    targetAudience: [''],
    notes: [''],
  }, { validators: coherentSchedule });

  /**
   * What the schedule validator found, re-read whenever the form changes.
   *
   * `form.errors` is a plain property rather than a signal, so reading `formValue()` first is
   * what makes these appear and clear as the dates are corrected - the same dependency
   * `exceedsVenue` relies on.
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

  /** Whether registration closes at a time the schedule cannot accept, for either reason. */
  protected readonly registrationClosesBadly = computed(
    () => this.registrationClosesBeforeItOpens() || this.registrationClosesAfterStart(),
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

  /**
   * Whether the buttons are live. Only a save in flight puts them out.
   *
   * They deliberately do not go dead on an invalid form. Nothing is marked until something
   * is touched, so a disabled button on a fresh form is a dead end - eleven fields and no
   * sign of which one is wanted. Pressing is how the organizer asks what is missing, and
   * `submit` answers: it marks every control, shows the message under each bad one, and
   * puts the cursor in the first. The capacity check moved there for the same reason.
   */
  protected readonly canSubmit = computed(() => !this.saving());

  /**
   * Only a draft can be sent for approval, so on anything else the button goes away - and so
   * does it for an Organizer whose account is still pending admin approval (see
   * SubmitForApprovalCommandHandler), so a save that would succeed is never followed by a
   * submit that is certain to 403.
   */
  protected readonly canSubmitForApproval = computed(() => {
    const current = this.existing();
    const isDraft = current === null || current.status === 'Draft';
    return isDraft && (this.auth.currentUser()?.isApproved ?? true);
  });

  /**
   * The form's value, mirrored into a signal so the venue hint, the capacity warning and the
   * assistant's inputs are all computed from one place rather than recalculated by hand.
   */
  private readonly formValue = signal(this.form.getRawValue());

  /**
   * A live preview beside each field. Two required URLs with no feedback until save is a form
   * where a typo costs a round trip - the organizer finds out from a 201 that shows the wrong
   * picture, or from the event page a day later.
   *
   * Only the trimmed, non-empty value: an empty box shows no frame rather than a broken one,
   * because "you have not filled this in yet" is the field's own error to say, not the
   * preview's.
   */
  protected readonly coverPreviewUrl = computed(() => this.previewable('coverImageUrl'));
  protected readonly posterPreviewUrl = computed(() => this.previewable('posterImageUrl'));

  /**
   * The value to preview, or null.
   *
   * Nothing is previewed for a value the shape rule has already refused. Looked at in a
   * browser, the pair said two things about one mistake: "Enter a web address that starts
   * with http://" from the validator, and "This address did not load a picture" from the
   * preview underneath it. The second is true and useless - of course it did not load, it is
   * not an address. One mistake, one message.
   */
  private previewable(control: 'coverImageUrl' | 'posterImageUrl'): string | null {
    const value = this.formValue()[control].trim();
    return value && !this.form.controls[control].hasError('notAWebAddress') ? value : null;
  }

  /**
   * The URL that failed to load, rather than a boolean. Keyed on the value itself so typing a
   * new one clears the message without anything having to remember to reset it - a plain flag
   * would stay stuck on the first typo and call every later URL broken.
   *
   * A note rather than the browser's broken-image glyph: the glyph looks like the page is
   * broken, and this is the preview saying something useful - that the address does not
   * resolve, which is worth knowing before saving it.
   */
  protected readonly coverPreviewFailedUrl = signal<string | null>(null);
  protected readonly posterPreviewFailedUrl = signal<string | null>(null);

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

  /**
   * Puts the cursor on the first field the form is unhappy about. On a form this long the
   * offending field is often below the fold, so a message at the top on its own tells the
   * organizer that something is wrong and not where.
   *
   * Capacity over the venue is checked separately because the control itself is valid -
   * 500 is a fine number, it is the room that is too small - so it never carries ng-invalid.
   */
  private focusFirstProblem(): void {
    const element = this.host.nativeElement;

    // A control that is wrong on its own terms first, then the rules no single control
    // carries. Capacity against the room was the first of those; the three schedule rules
    // are the same shape, since each compares two dates and so lives on the group - which
    // means none of their controls is ever `ng-invalid` for the selector above to find.
    const selectors = [
      '.field__control.ng-invalid',
      this.exceedsVenue() ? '#capacity' : null,
      this.endsBeforeStart() ? '#endDate' : null,
      this.registrationClosesBadly() ? '#registrationEndDate' : null,
    ];

    for (const selector of selectors) {
      const target = selector ? element.querySelector<HTMLElement>(selector) : null;

      if (target) {
        target.focus();
        return;
      }
    }
  }

  /** Whether a control should be showing its complaint: it is wrong and has been visited. */
  protected isBad(name: ValidatedField): boolean {
    const control = this.form.controls[name];
    return control.touched && control.invalid;
  }

  protected saveDraft(): void {
    this.submit(false);
  }

  protected saveAndSubmitForApproval(): void {
    this.submit(true);
  }

  private submit(forApproval: boolean): void {
    this.form.markAllAsTouched();
    this.errorDetail.set(null);
    this.fieldErrors.set({});

    if (this.form.invalid || this.exceedsVenue()) {
      this.submitRefused.set(true);
      this.focusFirstProblem();
      return;
    }

    this.submitRefused.set(false);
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
    this.loadFailed.set(false);
    this.errorDetail.set(null);
    this.fieldErrors.set({});
    this.existing.set(null);
    this.form.enable({ emitEvent: false });
    this.form.reset(undefined, { emitEvent: false });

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
            coverImageUrl: event.coverImageUrl,
            posterImageUrl: event.posterImageUrl,
            categoryId: event.categoryId,
            venueId: event.venueId,
            startDate: toInputValue(event.startDate),
            endDate: toInputValue(event.endDate),
            registrationStartDate: toInputValue(event.registrationStartDate),
            registrationEndDate: toInputValue(event.registrationEndDate),
            capacity: event.capacity,
            price: event.price,
          });

          // Ticks come from the event, not from the defaults, so an edit shows what this
          // event actually asks for. Driven off the vocabulary rather than written out field
          // by field, so adding a member later needs no change here.
          // The two names are ticked because they are always collected, not because the
          // payload said so. Reading them straight off the response would let a malformed
          // one show them unticked - a state the API will not accept and the organizer
          // cannot fix, because that checkbox is disabled.
          const collected = event.requiredAttendeeFields ?? [];

          for (const field of ATTENDEE_FIELDS) {
            this.form.controls.attendeeDetails.controls[field].setValue(
              !isAttendeeFieldOptional(field) || collected.includes(field),
            );
          }

          // Fixed once the event leaves Draft (ADR-0207). Only the optional five are
          // touched: the two names are already disabled and must stay that way.
          if (!attendeeFieldsAreMutable(event.status)) {
            for (const field of ATTENDEE_FIELDS.filter(isAttendeeFieldOptional)) {
              this.form.controls.attendeeDetails.controls[field].disable();
            }
          }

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


  /**
   * The ticked details, in vocabulary order. Reads the raw value so the two disabled
   * always-collected controls are in it - they are part of the request, not decoration.
   */
  private selectedAttendeeFields(): AttendeeField[] {
    const ticked = this.form.getRawValue().attendeeDetails;
    return ATTENDEE_FIELDS.filter((field) => ticked[field]);
  }

  private toRequest(): EventWriteRequest {
    const value = this.form.getRawValue();

    return {
      venueId: value.venueId,
      categoryId: value.categoryId,
      title: value.title.trim(),
      description: value.description.trim() || null,
      coverImageUrl: value.coverImageUrl.trim(),
      posterImageUrl: value.posterImageUrl.trim(),
      startDate: toIso(value.startDate)!,
      endDate: toIso(value.endDate)!,
      registrationStartDate: toIso(value.registrationStartDate)!,
      registrationEndDate: toIso(value.registrationEndDate)!,
      capacity: Number(value.capacity),
      price: Number(value.price),
      requiredAttendeeFields: this.selectedAttendeeFields(),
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
