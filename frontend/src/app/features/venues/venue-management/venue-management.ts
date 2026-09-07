import {
  ChangeDetectionStrategy,
  Component,
  DestroyRef,
  computed,
  inject,
  signal,
} from '@angular/core';
import { FormBuilder, ReactiveFormsModule, Validators } from '@angular/forms';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { TranslationService } from '../../../core/i18n/translation.service';
import { VenuesApiService } from '../venues-api.service';
import { Venue } from '../venues.models';

/**
 * Creating and editing venues.
 *
 * The API has had full CRUD since the first week and there was no way to reach it except
 * Swagger, which is why every venue in the database was in one city: nobody could add a room
 * anywhere else without a bearer token and a REST client.
 *
 * Writes are Admin-only and the API is what enforces that. The route guard keeps other roles
 * off the screen so they are not offered a form that would only ever answer 403.
 */
@Component({
  selector: 'app-venue-management',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [ReactiveFormsModule],
  templateUrl: './venue-management.html',
  styleUrl: './venue-management.scss',
})
export class VenueManagement {
  private readonly api = inject(VenuesApiService);
  private readonly destroyRef = inject(DestroyRef);
  private readonly builder = inject(FormBuilder);
  protected readonly i18n = inject(TranslationService);

  protected readonly venues = signal<Venue[]>([]);
  protected readonly loading = signal(false);
  protected readonly loadFailed = signal(false);
  protected readonly saving = signal(false);
  protected readonly errorDetail = signal<string | null>(null);

  /** The venue being edited, or null while creating a new one. */
  protected readonly editing = signal<Venue | null>(null);

  protected readonly form = this.builder.nonNullable.group({
    name: ['', [Validators.required, Validators.maxLength(200)]],
    address: ['', [Validators.required, Validators.maxLength(500)]],
    city: ['', [Validators.required, Validators.maxLength(100)]],
    capacity: [100, [Validators.required, Validators.min(1)]],
  });

  protected readonly isEditing = computed(() => this.editing() !== null);

  /**
   * The cities that already have a room, so somebody adding the second venue in a city types
   * it the same way as the first. Free text with no lookup table behind it drifts into
   * "Istanbul", "istanbul" and "İstanbul" otherwise.
   */
  protected readonly knownCities = computed(() =>
    [...new Set(this.venues().map((venue) => venue.city))].sort((a, b) => a.localeCompare(b)),
  );

  constructor() {
    this.load();
  }

  protected startEditing(venue: Venue): void {
    this.editing.set(venue);
    this.errorDetail.set(null);
    this.form.setValue({
      name: venue.name,
      address: venue.address,
      city: venue.city,
      capacity: venue.capacity,
    });
  }

  protected startNew(): void {
    this.editing.set(null);
    this.errorDetail.set(null);
    this.form.reset({ name: '', address: '', city: '', capacity: 100 });
  }

  protected save(): void {
    this.form.markAllAsTouched();
    this.errorDetail.set(null);

    if (this.form.invalid) {
      return;
    }

    this.saving.set(true);

    const body = this.form.getRawValue();
    const current = this.editing();
    const request = current ? this.api.update(current.id, body) : this.api.create(body);

    request.pipe(takeUntilDestroyed(this.destroyRef)).subscribe({
      next: () => {
        this.saving.set(false);
        this.startNew();
        this.load();
      },
      error: (error: { error?: { detail?: string } }) => {
        this.saving.set(false);
        // The API's detail is written for a person - "Capacity cannot be set below the 40
        // seats an event already holds" - so it is shown rather than replaced.
        this.errorDetail.set(error?.error?.detail ?? this.i18n.t('venues.saveFailed'));
      },
    });
  }

  private load(): void {
    this.loading.set(true);
    this.loadFailed.set(false);

    this.api
      .list()
      .pipe(takeUntilDestroyed(this.destroyRef))
      .subscribe({
        next: (page) => {
          this.venues.set(page.items);
          this.loading.set(false);
        },
        error: () => {
          this.loadFailed.set(true);
          this.loading.set(false);
        },
      });
  }
}
