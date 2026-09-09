import { ChangeDetectionStrategy, Component, computed, inject, input } from '@angular/core';
import { TranslationService } from '../../../core/i18n/translation.service';
import { FavouritesStore } from '../favourites-store.service';

/**
 * The heart. Toggles one event in the caller's favourites (#106).
 *
 * Favouriting is not registering: it claims no seat and refuses nothing about the event's own
 * status, capacity or window (`AddFavouriteCommandHandler` checks none of those) - anywhere a
 * participant can see an event at all, this button works on it, which is why it takes only an
 * id and asks nothing about the event otherwise.
 *
 * State comes from `FavouritesStore` rather than a request of this component's own: several of
 * these can be on screen at once (a whole page of cards), and one shared list is what keeps
 * them agreeing with each other and with the favourites screen.
 */
@Component({
  selector: 'app-favourite-button',
  changeDetection: ChangeDetectionStrategy.OnPush,
  templateUrl: './favourite-button.html',
  styleUrl: './favourite-button.scss',
})
export class FavouriteButton {
  private readonly store = inject(FavouritesStore);
  protected readonly i18n = inject(TranslationService);

  readonly eventId = input.required<string>();

  protected readonly favourited = computed(() => this.store.isFavourited(this.eventId()));
  protected readonly busy = computed(() => this.store.isPending(this.eventId()));

  protected readonly label = computed(() =>
    this.i18n.t(this.favourited() ? 'favourites.remove' : 'favourites.add'),
  );

  protected toggle(): void {
    this.store.toggle(this.eventId());
  }
}
