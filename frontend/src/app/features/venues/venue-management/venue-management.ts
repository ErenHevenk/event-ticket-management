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
import { CitiesApiService } from '../../cities/cities-api.service';
import { City, matchCity, searchCities } from '../../cities/cities.models';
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
  private readonly citiesApi = inject(CitiesApiService);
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
   * The 81 provinces, from the API. There is no copy of the list on this side (ADR-0210).
   *
   * A failure here leaves the array empty, and the field says so rather than the form locking:
   * an Admin who cannot load the list still needs to see why the box will not accept anything.
   */
  protected readonly cities = signal<City[]>([]);
  protected readonly citiesFailed = signal(false);

  /** What has been typed into the city box, which is not the same as what has been chosen. */
  protected readonly cityQuery = signal('');
  protected readonly cityListOpen = signal(false);

  protected readonly cityMatches = computed(() => searchCities(this.cities(), this.cityQuery()));

  /**
   * Typed something that names no province.
   *
   * Distinguished from "empty" on purpose: the two are different mistakes and get different
   * messages. It stays quiet while the box is empty, so an untouched form is not scolded.
   */
  protected readonly cityUnknown = computed(
    () => this.cityQuery().trim().length > 0 && this.form.controls.city.value === '',
  );

  protected onCityInput(typed: string): void {
    this.cityQuery.set(typed);
    this.cityListOpen.set(true);

    // The control holds the canonical name or nothing. Resolving as they type means "istanbul"
    // is already a valid form before they pick anything from the list - and anything that
    // resolves to no province leaves the control empty, so `required` makes the form invalid
    // without a second rule saying the same thing.
    const match = matchCity(this.cities(), typed);

    this.form.controls.city.setValue(match?.name ?? '');
    this.form.controls.city.markAsTouched();
  }

  protected chooseCity(city: City): void {
    this.cityQuery.set(city.name);
    this.form.controls.city.setValue(city.name);
    this.form.controls.city.markAsTouched();
    this.cityListOpen.set(false);
  }

  protected closeCityList(): void {
    this.cityListOpen.set(false);
  }

  /** Enter picks the only remaining match, which is what typing a whole name should do. */
  protected onCityEnter(event: Event): void {
    const matches = this.cityMatches();

    if (this.cityListOpen() && matches.length > 0) {
      event.preventDefault();
      this.chooseCity(matches[0]);
    }
  }

  private loadCities(): void {
    this.citiesApi
      .list()
      .pipe(takeUntilDestroyed(this.destroyRef))
      .subscribe({
        next: (cities) => {
          this.cities.set(cities);
          this.citiesFailed.set(false);
        },
        error: () => {
          this.cities.set([]);
          this.citiesFailed.set(true);
        },
      });
  }

  constructor() {
    this.load();
    this.loadCities();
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

    // The box shows what is stored, which is already the canonical spelling.
    this.cityQuery.set(venue.city);
    this.cityListOpen.set(false);
  }

  protected startNew(): void {
    this.editing.set(null);
    this.errorDetail.set(null);
    this.form.reset({ name: '', address: '', city: '', capacity: 100 });
    this.cityQuery.set('');
    this.cityListOpen.set(false);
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
