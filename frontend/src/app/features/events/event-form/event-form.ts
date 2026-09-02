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
  FormBuilder,
  ReactiveFormsModule,
  Validators,
} from '@angular/forms';
import { KeyValuePipe } from '@angular/common';
import { Router, RouterLink } from '@angular/router';
import { takeUntilDestroyed, toObservable } from '@angular/core/rxjs-interop';
import { debounceTime, distinctUntilChanged, filter } from 'rxjs';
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
 * Create and edit, in one screen, because the two differ only in whether an id was supplied.
 *
 * Every check here is a mirror of one the API makes, and the API is the one that decides.
 * The point of mirroring them is that an organizer finds out while they are typing rather
 * than after pressing save, not that the browser is trusted with the rule.
 */
@Component({
  selector: 'app-event-form',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [KeyValuePipe, ReactiveFormsModule, RouterLink],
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
  });

  protected readonly isEditing = computed(() => this.eventId() !== null);

  protected readonly selectedVenue = computed(() => {
    const id = this.venueIdValue();
    return this.venues().find((venue) => venue.id === id) ?? null;
  });

  /** Mirrors EventRules.FitsInVenue. */
  protected readonly exceedsVenue = computed(() => {
    const venue = this.selectedVenue();
    const capacity = this.capacityValue();

    return venue !== null && capacity > venue.capacity;
  });

  protected readonly canSubmit = computed(
    () => !this.saving() && !this.exceedsVenue(),
  );

  /** Publishing an already-published event would be a 409, so the button goes away. */
  protected readonly canPublish = computed(() => {
    const current = this.existing();
    return current === null || current.status === 'Draft';
  });

  private readonly venueIdValue = signal('');
  private readonly capacityValue = signal(50);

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

    // Two values are mirrored into signals so the venue hint and the capacity warning are
    // computed rather than recalculated by hand in three places.
    this.form.controls.venueId.valueChanges
      .pipe(takeUntilDestroyed())
      .subscribe((value) => this.venueIdValue.set(value));

    this.form.controls.capacity.valueChanges
      .pipe(takeUntilDestroyed())
      .subscribe((value) => this.capacityValue.set(Number(value) || 0));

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

  protected saveDraft(): void {
    this.submit(false);
  }

  protected saveAndPublish(): void {
    this.submit(true);
  }

  private submit(publish: boolean): void {
    this.form.markAllAsTouched();
    this.errorDetail.set(null);
    this.fieldErrors.set({});

    if (this.form.invalid || this.exceedsVenue()) {
      return;
    }

    this.saving.set(true);

    const body = this.toRequest();
    const id = this.eventId();
    const save = id ? this.api.update(id, body) : this.api.create(body);

    save.pipe(takeUntilDestroyed(this.destroyRef)).subscribe({
      next: (saved) => {
        if (publish) {
          this.publishThen(saved);
          return;
        }

        this.saving.set(false);
        void this.router.navigate(['/events', saved.id]);
      },
      error: (error) => this.showError(error),
    });
  }

  /**
   * Saving and publishing are two calls, and the save has already succeeded by the time the
   * publish is refused. The organizer is told exactly that, and kept on the form, rather
   * than being left to guess whether their edit survived.
   */
  private publishThen(saved: EventDetail): void {
    this.api
      .publish(saved.id)
      .pipe(takeUntilDestroyed(this.destroyRef))
      .subscribe({
        next: () => {
          this.saving.set(false);
          void this.router.navigate(['/events', saved.id]);
        },
        error: (error: { error?: { detail?: string } }) => {
          this.saving.set(false);
          this.existing.set(saved);
          this.errorDetail.set(
            `Your changes were saved as a draft, but it could not be published: ` +
              `${error?.error?.detail ?? 'the venue or the capacity was refused.'}`,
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

    this.errorDetail.set(error?.error?.detail ?? 'The event could not be saved.');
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
            this.errorDetail.set(
              `A ${event.status} event cannot be edited. It is shown here read-only.`,
            );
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
              ? `${conflict.venueName} is already taken by "${conflict.title}" at those hours.`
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
