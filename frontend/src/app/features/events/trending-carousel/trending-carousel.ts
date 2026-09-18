import { ChangeDetectionStrategy, Component, ElementRef, afterRenderEffect, computed, inject, input, signal, viewChild } from '@angular/core';
import { RouterLink } from '@angular/router';
import { AuthService } from '../../../core/auth/auth.service';
import { TranslationService } from '../../../core/i18n/translation.service';
import { FavouriteButton } from '../../favourites/favourite-button/favourite-button';
import { EventsApiService } from '../events-api.service';
import { TrendingEvent, eventPriceLabel } from '../events.models';

/**
 * "Other people's favourites" - a horizontally scrolling row of the most-favourited published
 * events, dropped onto My favourites and the cart as social proof and a cross-sell nudge.
 * Reused rather than built twice: the two screens differ only in what heading they give it.
 *
 * Sliding is native scroll (`overflow-x: auto` + `scroll-snap`), not a hand-rolled window over
 * the array the way the front-door showcase steps through one full-bleed slide at a time
 * (`CoverShowcase`) - that component exposes exactly one `current()` item and has no notion of
 * "how many fit", which is the opposite of what a 3-at-a-time row of cards needs. Letting the
 * browser own the scroll position means touch swipe, a trackpad, and the two arrow buttons all
 * move the same thing, and "how many cards fit" is answered once, in CSS, rather than tracked
 * here and kept in sync with a breakpoint.
 *
 * Hidden entirely when there is nothing to show (no favourites in the system yet, or the
 * caller has already favourited everything anyone else has) - an empty "what others like" row
 * reads as broken, not as an honest zero.
 */
@Component({
  selector: 'app-trending-carousel',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [RouterLink, FavouriteButton],
  templateUrl: './trending-carousel.html',
  styleUrl: './trending-carousel.scss',
})
export class TrendingCarousel {
  private readonly api = inject(EventsApiService);
  private readonly auth = inject(AuthService);
  protected readonly i18n = inject(TranslationService);

  /** What this instance of the row is called - "Other people's favourites" on one screen, "Most liked events" on another. */
  readonly heading = input.required<string>();

  protected readonly items = signal<TrendingEvent[]>([]);
  protected readonly loading = signal(true);

  /**
   * A failed load is not shown as an error - this row is a nudge, not something the caller
   * came here for, so it simply does not appear rather than adding a note nobody asked to
   * read (the same reasoning the categories/cities dropdowns already use elsewhere).
   */
  protected readonly visible = computed(() => !this.loading() && this.items().length > 0);

  /** Favouriting is Participant-only (FavouritesController); the heart only appears where it would work. */
  protected readonly canFavourite = computed(() => this.auth.role() === 'Participant');

  private readonly track = viewChild<ElementRef<HTMLUListElement>>('track');

  /** Dead URLs this row has already seen, so a re-render does not paint them again. */
  private readonly failedCoverUrls = signal<ReadonlySet<string>>(new Set());

  protected readonly coverFailed = (item: TrendingEvent) => this.failedCoverUrls().has(item.coverImageUrl);

  protected onCoverError(item: TrendingEvent): void {
    this.failedCoverUrls.update((failed) => new Set([...failed, item.coverImageUrl]));
  }

  /**
   * Whether the track actually has anything to scroll to - false for two cards on a wide
   * viewport, true for the same two cards at phone width. The arrows stay in the DOM either
   * way (removing them would jump the heading over) but are disabled rather than clickable
   * and inert when there is nowhere to go.
   */
  protected readonly canScroll = signal(false);

  constructor() {
    this.api.trending().subscribe({
      next: (items) => {
        this.items.set(items);
        this.loading.set(false);
      },
      error: () => this.loading.set(false),
    });

    afterRenderEffect((onCleanup) => {
      const element = this.track()?.nativeElement;
      this.items();
      if (!element) {
        this.canScroll.set(false);
        return;
      }

      const measure = () => this.canScroll.set(element.scrollWidth > element.clientWidth);
      measure();

      const observer = new ResizeObserver(measure);
      observer.observe(element);
      onCleanup(() => observer.disconnect());
    });
  }

  protected isFree = (item: TrendingEvent) => item.price === 0;

  protected priceLabel = (item: TrendingEvent) => eventPriceLabel(this.i18n, item.price);

  /** Singular and plural as two keys, the same reason every other count in this app is. */
  protected favouritedByLabel(item: TrendingEvent): string {
    return item.favouriteCount === 1
      ? this.i18n.t('trendingCarousel.favouritedByOne')
      : this.i18n.t('trendingCarousel.favouritedBy', { count: item.favouriteCount });
  }

  /**
   * Scrolls by nine tenths of the visible width - "one screenful", roughly the three cards
   * CSS shows on a wide viewport - rather than a fixed pixel amount that would mean something
   * different on a phone than on a desktop. The browser's own smooth-scroll and scroll-snap
   * settle it on a card boundary either way.
   */
  protected scrollBy(direction: 1 | -1): void {
    const element = this.track()?.nativeElement;
    if (!element) {
      return;
    }

    element.scrollBy({ left: direction * element.clientWidth * 0.9, behavior: 'smooth' });
  }
}
