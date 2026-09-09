import { ChangeDetectionStrategy, Component, inject } from '@angular/core';
import { RouterLink } from '@angular/router';
import { LocalisedDatePipe } from '../../../core/i18n/localised-date.pipe';
import { TranslationService } from '../../../core/i18n/translation.service';
import { eventCategoryLabel } from '../../categories/categories.models';
import { eventPriceLabel } from '../../events/events.models';
import { EventStatusBadge } from '../../events/event-status-badge/event-status-badge';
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
  imports: [LocalisedDatePipe, RouterLink, EventStatusBadge, FavouriteButton],
  templateUrl: './my-favourites-page.html',
  styleUrl: './my-favourites-page.scss',
})
export class MyFavouritesPage {
  private readonly store = inject(FavouritesStore);
  protected readonly i18n = inject(TranslationService);

  protected readonly items = this.store.items;
  protected readonly loading = this.store.loading;
  protected readonly loadFailed = this.store.loadFailed;

  /** The card reads the same category label the event list and detail already give it (ADR-0208). */
  protected readonly categoryLabel = (item: Favourite) => eventCategoryLabel(this.i18n, item);

  /** Free rather than a formatted zero, and the same answer every other screen gives. */
  protected readonly priceLabel = (item: Favourite) => eventPriceLabel(this.i18n, item.price);
}
