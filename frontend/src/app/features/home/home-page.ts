import { ChangeDetectionStrategy, Component, computed, viewChild } from '@angular/core';
import { EventList } from '../events/event-list/event-list';
import { CoverShowcase } from './cover-showcase/cover-showcase';

/**
 * `/`, rebuilt around the event photographs (#196, part of #194).
 *
 * Top to bottom: the rotating showcase (#197, `app-cover-showcase` - it loads its own list,
 * nothing here feeds it one), then the catalogue itself - Intern 2's own `app-event-list`,
 * composed rather than rebuilt, so a filter typed here is the same filter typed at `/events`.
 *
 * <b>No guard, still (#160).</b> The showcase and the list both work with no account, so a
 * signed-out visitor gets the same page as everyone else, not a stripped-down one - there is
 * nothing left here that needed signing in to make sense of.
 *
 * <b>`/` vs `/events`:</b> `/` is the shop window - showcase, then the catalogue; `/events` is
 * the catalogue alone, for a link that should not carry the showcase with it (the header's own
 * "Events" destination, a shared search result, a bookmark of a filtered view). They read the
 * same list through the same component; neither is a shadow of the other, so both stay.
 */
@Component({
  selector: 'app-home-page',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [CoverShowcase, EventList],
  templateUrl: './home-page.html',
  styleUrl: './home-page.scss',
})
export class HomePage {
  private readonly showcase = viewChild(CoverShowcase);

  /** Wait for the cover request so the grid does not paint first and read like `/events`. */
  protected readonly catalogueReady = computed(() => {
    const showcase = this.showcase();
    return showcase !== undefined && !showcase.loading();
  });
}
