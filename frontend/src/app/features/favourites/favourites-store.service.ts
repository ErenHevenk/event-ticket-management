import { Injectable, computed, effect, inject, signal } from '@angular/core';
import { AuthService } from '../../core/auth/auth.service';
import { isOnTheBoard } from '../events/events.models';
import { FavouritesApiService } from './favourites-api.service';
import { Favourite } from './favourites.models';

/**
 * The signed-in participant's own favourites, held once and shared by every screen that needs
 * to know whether a given event is one of them - a card in the list, the detail page, the
 * favourites screen itself. Loading it per-component would mean a card and the detail page
 * could disagree about the same event for as long as their two requests raced.
 *
 * Loads on sign-in the same way `App`'s own categories/cities effect does, and clears on
 * sign-out rather than going stale under the next visitor's session.
 */
@Injectable({ providedIn: 'root' })
export class FavouritesStore {
  private readonly api = inject(FavouritesApiService);
  private readonly auth = inject(AuthService);

  private readonly favourites = signal<Favourite[]>([]);
  private readonly pendingEventIds = signal<ReadonlySet<string>>(new Set());
  private readonly loadingSignal = signal(false);
  private readonly loadFailedSignal = signal(false);

  readonly items = this.favourites.asReadonly();
  readonly loading = this.loadingSignal.asReadonly();

  /** Whether the initial load failed. An empty `items()` on its own cannot say that. */
  readonly loadFailed = this.loadFailedSignal.asReadonly();

  private readonly favouritedIds = computed(
    () => new Set(this.favourites().map((favourite) => favourite.eventId)),
  );

  constructor() {
    let loadedForUserId: string | null = null;

    effect(() => {
      const role = this.auth.role();
      const userId = this.auth.currentUser()?.id ?? null;

      // Favouriting is Participant-only (see FavouritesController); nothing here is worth
      // fetching for anybody else, including a signed-out visitor.
      if (role !== 'Participant') {
        loadedForUserId = null;
        this.favourites.set([]);
        this.loadFailedSignal.set(false);
        return;
      }

      if (userId === loadedForUserId) {
        return;
      }

      loadedForUserId = userId;
      this.loadingSignal.set(true);
      this.loadFailedSignal.set(false);

      this.api.mine().subscribe({
        next: (favourites) => {
          this.favourites.set(this.visibleFavourites(favourites));
          this.loadingSignal.set(false);
        },
        error: () => {
          this.loadFailedSignal.set(true);
          this.loadingSignal.set(false);
        },
      });
    });
  }

  isFavourited(eventId: string): boolean {
    return this.favouritedIds().has(eventId);
  }

  isPending(eventId: string): boolean {
    return this.pendingEventIds().has(eventId);
  }

  /**
   * Adds or removes, whichever the current state calls for. A second click while the first is
   * still in flight is a no-op rather than a queued second request - `isPending` is what the
   * button reads to disable itself, so this is the belt to that braces.
   */
  toggle(eventId: string): void {
    if (this.isPending(eventId)) {
      return;
    }

    this.setPending(eventId, true);

    const request = this.isFavourited(eventId)
      ? this.api.remove(eventId)
      : this.api.add(eventId);

    request.subscribe({
      next: (favourites) => {
        this.favourites.set(this.visibleFavourites(favourites));
        this.setPending(eventId, false);
      },
      // The list is left exactly as it was: `isFavourited` reads it fresh, so the heart
      // reverts to whatever it truthfully still is without a separate rollback step.
      error: () => this.setPending(eventId, false),
    });
  }

  private visibleFavourites(favourites: Favourite[]): Favourite[] {
    return favourites.filter((favourite) => isOnTheBoard(favourite.status));
  }

  private setPending(eventId: string, isPending: boolean): void {
    this.pendingEventIds.update((current) => {
      const next = new Set(current);
      if (isPending) {
        next.add(eventId);
      } else {
        next.delete(eventId);
      }
      return next;
    });
  }
}
