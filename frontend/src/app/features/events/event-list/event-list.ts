import {
  ChangeDetectionStrategy,
  Component,
  DestroyRef,
  computed,
  inject,
  signal,
} from '@angular/core';
import { DatePipe } from '@angular/common';
import { ReactiveFormsModule, FormControl } from '@angular/forms';
import { RouterLink } from '@angular/router';
import { debounceTime, distinctUntilChanged } from 'rxjs';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { PagedResult } from '../../../core/api/paged-result';
import { CategoriesApiService } from '../../categories/categories-api.service';
import { Category } from '../../categories/categories.models';
import { EventsApiService } from '../events-api.service';
import { EventListItem } from '../events.models';
import { EventStatusBadge } from '../event-status-badge/event-status-badge';

/**
 * The public event list: search, category filter, paging.
 *
 * It never filters drafts itself. The API excludes them in the query, which is what makes
 * rule 1 a guarantee rather than something a screen could forget.
 */
@Component({
  selector: 'app-event-list',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [DatePipe, ReactiveFormsModule, RouterLink, EventStatusBadge],
  templateUrl: './event-list.html',
  styleUrl: './event-list.scss',
})
export class EventList {
  private readonly api = inject(EventsApiService);
  private readonly categoriesApi = inject(CategoriesApiService);

  // load() is also called from a click handler, which is not an injection context, so the
  // teardown reference has to be held rather than resolved on the spot.
  private readonly destroyRef = inject(DestroyRef);

  protected readonly search = new FormControl('', { nonNullable: true });

  protected readonly categories = signal<Category[]>([]);
  protected readonly categoryId = signal('');
  protected readonly page = signal(1);

  protected readonly result = signal<PagedResult<EventListItem> | null>(null);
  protected readonly loading = signal(false);
  protected readonly failed = signal(false);

  protected readonly items = computed(() => this.result()?.items ?? []);
  protected readonly totalCount = computed(() => this.result()?.totalCount ?? 0);
  protected readonly hasPrevious = computed(() => this.result()?.hasPrevious ?? false);
  protected readonly hasNext = computed(() => this.result()?.hasNext ?? false);

  protected readonly isEmpty = computed(
    () => !this.loading() && !this.failed() && this.items().length === 0,
  );

  constructor() {
    this.categoriesApi
      .list()
      .pipe(takeUntilDestroyed())
      .subscribe({
        next: (categories) => this.categories.set(categories),
        // A dropdown that failed to load is not a reason to hide the list.
        error: () => this.categories.set([]),
      });

    this.search.valueChanges
      .pipe(debounceTime(300), distinctUntilChanged(), takeUntilDestroyed())
      .subscribe(() => {
        this.page.set(1);
        this.load();
      });

    this.load();
  }

  protected onCategoryChange(value: string): void {
    this.categoryId.set(value);
    this.page.set(1);
    this.load();
  }

  protected goTo(page: number): void {
    this.page.set(page);
    this.load();
  }

  private load(): void {
    this.loading.set(true);
    this.failed.set(false);

    this.api
      .list({
        search: this.search.value.trim() || null,
        categoryId: this.categoryId() || null,
        page: this.page(),
      })
      .pipe(takeUntilDestroyed(this.destroyRef))
      .subscribe({
        next: (result) => {
          this.result.set(result);
          this.loading.set(false);
        },
        error: () => {
          this.failed.set(true);
          this.loading.set(false);
        },
      });
  }
}
