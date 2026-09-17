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
import { EventFeedbackSection } from '../../feedback/event-feedback-section/event-feedback-section';
import { LocalisedDatePipe } from '../../../core/i18n/localised-date.pipe';

/**
 * One event in full.
 *
 * A draft answers 404 to anybody but its organizer and an admin, so "not found" here covers
 * both an unknown id and a draft the viewer is not entitled to see. A cancelled event answers
 * 404 to everybody, including its organizer. The screen says the same thing in either case.
 */
@Component({
  selector: 'app-event-detail',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [
    LocalisedDatePipe,
    RouterLink,
    EventStatusBadge,
    AddToCartButton,
    FavouriteButton,
    EventFeedbackSection,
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
   * A photograph whose address does not resolve. Both are required, so neither is ever
   * missing - but a URL that was right when it was typed can stop answering, and an img whose
   * source fails leaves the browser's broken-picture glyph in a slot sized for a banner.
   * Hidden rather than replaced: on the page itself there is nothing useful to say to a
   * participant about somebody else's dead link, and the event reads perfectly well without
   * it. The organizer is told, on the form, where they can do something about it.
   */
  protected readonly coverFailed = signal(false);
  protected readonly posterFailed = signal(false);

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
   * Whether this screen offers a way to buy the event at all. The buttons themselves refuse
   * cleanly - a closed window, a full event, an existing ticket - so this only needs to keep
   * them off a screen where they could never make sense: signed in as the wrong role, or not
   * Published.
   *
   * A signed-out visitor passes this (#160): `AddToCartButton` renders a "sign in to buy" link
   * in that case rather than its usual controls, which is what gives a signed-out visitor
   * something to press at all. A signed-in Organizer, Admin or Staff member is still excluded,
   * because `CartController` is `[Authorize(Roles = Roles.Participant)]` - offering the button
   * to a role the endpoint refuses would be offering a guaranteed 403, not a way to buy.
   */
  protected readonly canTakePart = computed(() => {
    const current = this.event();
    const role = this.auth.role();
    return current !== null && (role === null || role === 'Participant') && current.status === 'Published';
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
          this.event.set(null);
          this.loading.set(true);
          this.notFound.set(false);
          this.failed.set(false);

          // The component outlives the event: the router reuses it across /events/:id, which
          // is what the stream below is shaped for. A photograph that failed on the last one
          // says nothing about this one, and remembering it would hide a perfectly good
          // banner behind the class the stylesheet keys on - indistinguishable, to the
          // reader, from an event that has no picture at all.
          this.coverFailed.set(false);
          this.posterFailed.set(false);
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
