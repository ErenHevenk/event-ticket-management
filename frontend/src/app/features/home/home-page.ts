import { ChangeDetectionStrategy, Component, computed, inject, viewChild } from '@angular/core';
import { RouterLink } from '@angular/router';
import { AuthService } from '../../core/auth/auth.service';
import { TranslationService } from '../../core/i18n/translation.service';
import { Destination, destinationsFor } from '../../core/navigation/navigation';
import { UserRole } from '../../core/auth/user-role';
import { EventList } from '../events/event-list/event-list';
import { CoverShowcase } from './cover-showcase/cover-showcase';

/**
 * The three roles the shortcut strip is for (#196). Not Participant, and not signed out: a
 * Participant's own destinations - tickets, favourites, cart - are one tap from the header
 * already and the showcase/list below is the whole point of landing here; a door role's are
 * not, which is the actual reason this item exists rather than being folded into the header.
 */
const SHORTCUT_ROLES: ReadonlySet<UserRole> = new Set(['Staff', 'Organizer', 'Admin']);

/**
 * `/`, rebuilt around the event photographs (#196, part of #194).
 *
 * Top to bottom: the rotating showcase (#197, `app-cover-showcase` - it loads its own list,
 * nothing here feeds it one), a compact shortcut strip for the three roles that land at a
 * door rather than a screen, then the catalogue itself - Intern 2's own `app-event-list`,
 * composed rather than rebuilt, so a filter typed here is the same filter typed at `/events`.
 *
 * <b>No guard, still (#160).</b> The showcase and the list both work with no account, so a
 * signed-out visitor gets the same page as everyone else, not a stripped-down one - there is
 * nothing left here that needed signing in to make sense of.
 *
 * <b>`/` vs `/events`:</b> `/` is the shop window - showcase, the strip where it applies, then
 * the catalogue; `/events` is the catalogue alone, for a link that should not carry the
 * showcase with it (the header's own "Events" destination, a shared search result, a bookmark
 * of a filtered view). They read the same list through the same component; neither is a
 * shadow of the other, so both stay.
 */
@Component({
  selector: 'app-home-page',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [RouterLink, CoverShowcase, EventList],
  templateUrl: './home-page.html',
  styleUrl: './home-page.scss',
})
export class HomePage {
  private readonly auth = inject(AuthService);
  private readonly showcase = viewChild(CoverShowcase);
  protected readonly i18n = inject(TranslationService);

  /** Wait for the cover request so the grid does not paint first and read like `/events`. */
  protected readonly catalogueReady = computed(() => {
    const showcase = this.showcase();
    return showcase !== undefined && !showcase.loading();
  });

  /**
   * The same destinations `destinationsFor` already computes for the header nav - not a
   * curated subset - just gated to the three roles the strip is for and rendered as a strip
   * rather than the header's own row. The overlap with the header is deliberate, not missed:
   * the header is a bar that is easy to not notice on first landing, and the acceptance test
   * this item exists for - staff signs in, lands here, reaches the scanner in one tap - reads
   * from the page body, not the chrome around it.
   */
  protected readonly shortcuts = computed<readonly Destination[]>(() => {
    const role = this.auth.role();
    return role !== null && SHORTCUT_ROLES.has(role) ? destinationsFor(role) : [];
  });
}
