import {
  ChangeDetectionStrategy,
  Component,
  DestroyRef,
  ElementRef,
  Injectable,
  computed,
  inject,
  signal,
} from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { RouterLink } from '@angular/router';
import { map, Observable, shareReplay, tap } from 'rxjs';
import { TranslationService } from '../../../core/i18n/translation.service';
import { EventsApiService } from '../../events/events-api.service';
import { EventListItem, isInPublicCatalogue } from '../../events/events.models';

/** Lead's number (#197): one cover, then the next. */
export const SHOWCASE_INTERVAL_MS = 5000;

/** Eight upcoming published events. Soonest first, because that is already how the list is ordered. */
export const SHOWCASE_CAP = 8;

/**
 * The photograph the front-door showcase actually paints: the event's **cover**, the wide
 * banner - never the portrait poster (ADR-0212, #195).
 *
 * This used to fall back to `imageUrl` for as long as the cover was not on the wire. It has
 * been since #202, `imageUrl` is gone from the API and from `EventListItem` (#203), and both
 * photographs are required, so there is nothing to fall back to. Null is kept for a blank
 * value, so a row that somehow has none is skipped rather than painted as an empty slide.
 */
export function coverUrlFor(event: EventListItem): string | null {
  return event.coverImageUrl?.trim() || null;
}

/**
 * Last covers shown on `/`. Home remounts the showcase on every visit; without this the
 * list refetches from empty and the front door flashes the catalogue for a frame.
 * `load()` is kicked from App so the list is often already here before the visitor
 * taps the brand.
 */
@Injectable({ providedIn: 'root' })
export class CoverShowcaseCache {
  private readonly api = inject(EventsApiService);
  readonly slides = signal<EventListItem[] | null>(null);
  private request$: Observable<EventListItem[]> | null = null;

  load(): Observable<EventListItem[]> {
    this.request$ ??= this.createRequest();
    return this.request$;
  }

  /** Drops the replay so a test does not inherit the previous fixture's covers. */
  clear(): void {
    this.slides.set(null);
    this.request$ = null;
  }

  private createRequest() {
    return this.api
      .list({
        timeframe: 'Upcoming',
        status: 'Published',
        pageSize: SHOWCASE_CAP,
      })
      .pipe(
        map((page) =>
          page.items.filter((item) => isInPublicCatalogue(item.status) && coverUrlFor(item) !== null),
        ),
        tap((slides) => this.slides.set(slides)),
        shareReplay(1),
      );
  }
}

/**
 * The rotating cover at the top of `/` (#197). Emir's front-door page (#196) drops this in;
 * the selector and the fact that it loads its own list are the contract, so neither of us
 * waits on the other's markup.
 *
 * Which events, and in what order, is ADR-0402: published, still upcoming, cap eight,
 * soonest start first. `GET /api/events` already answers that (`status`, `timeframe`,
 * `pageSize`, ordered by `StartDate`), so the browser does not filter a hundred rows.
 */
@Component({
  selector: 'app-cover-showcase',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [RouterLink],
  templateUrl: './cover-showcase.html',
  styleUrl: './cover-showcase.scss',
})
export class CoverShowcase {
  private readonly cache = inject(CoverShowcaseCache);
  private readonly host = inject(ElementRef<HTMLElement>);
  private readonly destroyRef = inject(DestroyRef);
  protected readonly i18n = inject(TranslationService);

  protected readonly slides = signal<EventListItem[]>([]);
  readonly loading = signal(true);
  protected readonly index = signal(0);
  protected readonly paused = signal(false);
  protected readonly reducedMotion = signal(false);

  protected readonly current = computed(() => this.slides()[this.index()] ?? null);

  protected readonly coverUrlFor = coverUrlFor;

  private timer: ReturnType<typeof setInterval> | null = null;
  private media: MediaQueryList | null = null;
  private readonly onMedia = (event: MediaQueryListEvent) => {
    this.reducedMotion.set(event.matches);
    this.syncTimer();
  };

  constructor() {
    this.destroyRef.onDestroy(() => {
      this.stopTimer();
      this.media?.removeEventListener('change', this.onMedia);
    });

    this.reducedMotion.set(this.readReducedMotion());
    this.watchReducedMotion();

    const cached = this.cache.slides();
    if (cached !== null) {
      this.loading.set(false);
      this.slides.set(cached);
      this.syncTimer();
    }

    this.cache
      .load()
      .pipe(takeUntilDestroyed(this.destroyRef))
      .subscribe({
        next: (slides) => {
          this.loading.set(false);
          this.slides.set(slides);
          this.index.set(0);
          this.syncTimer();
        },
        error: () => {
          if (this.cache.slides() === null) {
            this.loading.set(false);
            this.slides.set([]);
          }
          this.stopTimer();
        },
      });
  }

  protected pause(): void {
    this.paused.set(true);
    this.stopTimer();
  }

  protected resume(event?: FocusEvent | MouseEvent): void {
    const next = event && 'relatedTarget' in event ? (event.relatedTarget as Node | null) : null;
    if (next && this.host.nativeElement.contains(next)) {
      return;
    }

    this.paused.set(false);
    this.syncTimer();
  }

  protected previous(): void {
    const count = this.slides().length;
    if (count < 2) {
      return;
    }

    this.index.set((this.index() - 1 + count) % count);
    this.syncTimer();
  }

  protected next(): void {
    const count = this.slides().length;
    if (count < 2) {
      return;
    }

    this.index.set((this.index() + 1) % count);
    this.syncTimer();
  }

  protected goTo(index: number): void {
    this.index.set(index);
    this.syncTimer();
  }

  protected onImageError(event: Event): void {
    const image = event.target as HTMLImageElement;
    image.style.visibility = 'hidden';
  }

  private canAutoAdvance(): boolean {
    return this.slides().length > 1 && !this.paused() && !this.reducedMotion();
  }

  private syncTimer(): void {
    this.stopTimer();
    if (!this.canAutoAdvance()) {
      return;
    }

    this.timer = setInterval(() => this.next(), SHOWCASE_INTERVAL_MS);
  }

  private stopTimer(): void {
    if (this.timer !== null) {
      clearInterval(this.timer);
      this.timer = null;
    }
  }

  private readReducedMotion(): boolean {
    return typeof matchMedia === 'function' && matchMedia('(prefers-reduced-motion: reduce)').matches;
  }

  private watchReducedMotion(): void {
    if (typeof matchMedia !== 'function') {
      return;
    }

    this.media = matchMedia('(prefers-reduced-motion: reduce)');
    this.media.addEventListener('change', this.onMedia);
  }
}
