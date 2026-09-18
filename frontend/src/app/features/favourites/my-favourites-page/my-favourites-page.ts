import { ChangeDetectionStrategy, Component, inject, signal } from '@angular/core';
import { RouterLink } from '@angular/router';
import { LocalisedDatePipe } from '../../../core/i18n/localised-date.pipe';
import { TranslationService } from '../../../core/i18n/translation.service';
import { eventPriceLabel } from '../../events/events.models';
import { TrendingCarousel } from '../../events/trending-carousel/trending-carousel';
import { FavouriteButton } from '../favourite-button/favourite-button';
import { FavouritesStore } from '../favourites-store.service';
import { Favourite } from '../favourites.models';

/**
 * Every event the participant has favourited (#106), newest favourited first - the order
 * `FavouritesReader` already answers in, so this sorts nothing of its own.
 *
 * Reads `FavouritesStore` rather than fetching on its own: the same list already backs every
 * heart on the event list and the event detail page, so this screen is simply that list shown
 * in full, and un-favouriting from here is the same `app-favourite-button` those use too.
 */
@Component({
  selector: 'app-my-favourites-page',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [LocalisedDatePipe, RouterLink, FavouriteButton, TrendingCarousel],
  templateUrl: './my-favourites-page.html',
  styleUrl: './my-favourites-page.scss',
})
export class MyFavouritesPage {
  private readonly store = inject(FavouritesStore);
  protected readonly i18n = inject(TranslationService);

  protected readonly items = this.store.items;
  protected readonly loading = this.store.loading;
  protected readonly loadFailed = this.store.loadFailed;

  /** Free events wear the badge on the photograph; paid ones carry the figure in the body. */
  protected readonly isFree = (item: Favourite) => item.price === 0;

  /** Free rather than a formatted zero, and the same answer every other screen gives. */
  protected readonly priceLabel = (item: Favourite) => eventPriceLabel(this.i18n, item.price);

  /** Dead URLs this screen has already seen, so a reload does not paint them again. */
  private readonly failedCoverUrls = signal<ReadonlySet<string>>(new Set());

  protected readonly coverFailed = (item: Favourite) => {
    const url = item.imageUrl;
    return url !== null && this.failedCoverUrls().has(url);
  };

  /** A dead URL after creation is still possible; drop the photograph area entirely. */
  protected onCoverError(item: Favourite): void {
    const url = item.imageUrl;
    if (url === null) {
      return;
    }

    this.failedCoverUrls.update((failed) => new Set([...failed, url]));
  }
}
