import { ChangeDetectionStrategy, Component, computed, inject, input, signal } from '@angular/core';

import { RouterLink } from '@angular/router';
import { takeUntilDestroyed, toObservable } from '@angular/core/rxjs-interop';
import { catchError, map, of, switchMap, tap } from 'rxjs';
import { AuthService } from '../../../core/auth/auth.service';
import { TranslationService } from '../../../core/i18n/translation.service';
import { eventCategoryLabel } from '../../categories/categories.models';
import { EventsApiService } from '../events-api.service';
import { EventDetail as EventDetailModel, eventPriceLabel, isEditable } from '../events.models';
import { EventStatusBadge } from '../event-status-badge/event-status-badge';
import { AddToCartButton } from '../../cart/add-to-cart-button/add-to-cart-button';
import { FavouriteButton } from '../../favourites/favourite-button/favourite-button';
import { RegisterButton } from '../../tickets/register-button/register-button';
import { LocalisedDatePipe } from '../../../core/i18n/localised-date.pipe';

/**
 * One event in full.
 *
 * A draft answers 404 to anybody but its organizer and an admin, so "not found" here covers
 * both an unknown id and a draft the viewer is not entitled to see. The screen says the same
 * thing in either case, which is the whole point of the API answering the same way.
 */
@Component({
  selector: 'app-event-detail',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [
    LocalisedDatePipe,
    RouterLink,
    EventStatusBadge,
    RegisterButton,
    AddToCartButton,
    FavouriteButton,
  ],
  templateUrl: './event-detail.html',
  styleUrl: './event-detail.scss',
})
export class EventDetail {
  private readonly api = inject(EventsApiService);
  private readonly auth = inject(AuthService);
  protected readonly i18n = inject(TranslationService);

  /** The detail reads the same label as the card that opened it (ADR-0208). */
  protected readonly categoryLabel = (event: EventDetailModel) =>
    eventCategoryLabel(this.i18n, event);

  /** Free rather than a formatted zero, and the same answer the card gives. */
  protected readonly priceLabel = (event: EventDetailModel) =>
    eventPriceLabel(this.i18n, event.price);

  /** Bound from the route: `events/:id`. */
  readonly id = input.required<string>();

  protected readonly event = signal<EventDetailModel | null>(null);
  protected readonly loading = signal(true);
  protected readonly notFound = signal(false);
  protected readonly failed = signal(false);

  /**
   * Whether to offer the edit link. The API decides for real; this only decides whether a
   * button is worth drawing, so a viewer is not sent to a screen that will refuse them.
   */
  protected readonly canManage = computed(() => {
    const current = this.event();
    if (!current) {
      return false;
    }

    const role = this.auth.role();
    const isOwner = current.organizerId === this.auth.currentUser()?.id;

    return (role === 'Admin' || isOwner) && isEditable(current.status);
  });

  /**
   * Whether this screen offers a participant anything to do with the event at all. The buttons
   * themselves refuse cleanly - a closed window, a full event, an existing ticket - so this
   * only needs to keep them off a screen where they could never make sense: not signed in as a
   * Participant, or not Published.
   */
  protected readonly canTakePart = computed(() => {
    const current = this.event();
    return current !== null && this.auth.role() === 'Participant' && current.status === 'Published';
  });

  /**
   * Registration issues the ticket on the spot, so it is offered for a **free** event only
   * (ADR-0020 section 3). A priced event is bought through the cart.
   *
   * Offering it beside the cart on a priced event was #159: the register endpoint has no price
   * check, so the participant got the paid ticket for nothing, and it went straight to My
   * tickets without ever passing a payment. The server-side half of that refusal is #125's
   * `EVENT_NOT_FREE`; this is the half that stops offering what would be refused.
   */
  protected readonly canRegister = computed(() => {
    const current = this.event();
    return this.canTakePart() && current !== null && current.price === 0;
  });

  /**
   * Favouriting is Participant-only (FavouritesController), and unlike `canTakePart` it does
   * not also require Published: favouriting refuses nothing about an event's status, capacity
   * or window (AddFavouriteCommandHandler). Kept as its own computed rather than reusing
   * `canTakePart` so this stays true even if that one's requirements ever change.
   */
  protected readonly canFavourite = computed(() => this.event() !== null && this.auth.role() === 'Participant');

  constructor() {
    toObservable(this.id)
      .pipe(
        tap(() => {
          this.loading.set(true);
          this.notFound.set(false);
          this.failed.set(false);
        }),
        // The failure is caught inside the switchMap rather than in the subscriber: an
        // error reaching the outer stream would end it, and navigating from a missing event
        // to a real one would then load nothing at all.
        switchMap((id) =>
          this.api.byId(id).pipe(
            map((event) => ({ event, status: 0 })),
            catchError((error: { status?: number }) =>
              of({ event: null, status: error?.status ?? 0 }),
            ),
          ),
        ),
        takeUntilDestroyed(),
      )
      .subscribe(({ event, status }) => {
        this.loading.set(false);

        if (event) {
          this.event.set(event);
          return;
        }

        this.event.set(null);

        if (status === 404) {
          this.notFound.set(true);
        } else {
          this.failed.set(true);
        }
      });
  }
}
