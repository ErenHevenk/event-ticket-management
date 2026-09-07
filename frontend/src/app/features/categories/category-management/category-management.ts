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
import { CategoriesApiService } from '../categories-api.service';
import { Category } from '../categories.models';

/**
 * Creating and renaming categories.
 *
 * Same gap as the venue screen: the API has had create and rename since the first week with
 * no way to reach either except Swagger, so the four seeded categories were the whole
 * vocabulary an organizer could choose from.
 *
 * A category cannot be deleted, and that is the API's decision rather than an omission here -
 * events reference it, and renaming is what you actually want when a category is wrong.
 */
@Component({
  selector: 'app-category-management',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [ReactiveFormsModule],
  templateUrl: './category-management.html',
  styleUrl: './category-management.scss',
})
export class CategoryManagement {
  private readonly api = inject(CategoriesApiService);
  private readonly destroyRef = inject(DestroyRef);
  private readonly builder = inject(FormBuilder);
  protected readonly i18n = inject(TranslationService);

  protected readonly categories = signal<Category[]>([]);
  protected readonly loading = signal(false);
  protected readonly loadFailed = signal(false);
  protected readonly saving = signal(false);
  protected readonly errorDetail = signal<string | null>(null);

  /** The category being renamed, or null while creating a new one. */
  protected readonly editing = signal<Category | null>(null);

  protected readonly form = this.builder.nonNullable.group({
    name: ['', [Validators.required, Validators.maxLength(100)]],
  });

  protected readonly isEditing = computed(() => this.editing() !== null);

  constructor() {
    this.load();
  }

  protected startEditing(category: Category): void {
    this.editing.set(category);
    this.errorDetail.set(null);
    this.form.setValue({ name: category.name });
  }

  protected startNew(): void {
    this.editing.set(null);
    this.errorDetail.set(null);
    this.form.reset({ name: '' });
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
        // A duplicate name is the common refusal and the API names it, so its wording is
        // shown rather than replaced with something vaguer.
        this.errorDetail.set(error?.error?.detail ?? this.i18n.t('categories.saveFailed'));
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
        next: (categories) => {
          this.categories.set(categories);
          this.loading.set(false);
        },
        error: () => {
          this.loadFailed.set(true);
          this.loading.set(false);
        },
      });
  }
}
