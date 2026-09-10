import { ChangeDetectionStrategy, Component, computed, inject } from '@angular/core';
import { RouterLink } from '@angular/router';
import { AuthService } from '../../core/auth/auth.service';
import { destinationsFor } from '../../core/navigation/navigation';
import { TranslationService } from '../../core/i18n/translation.service';
import { CoverShowcase } from './cover-showcase/cover-showcase';

/**
 * Where a visitor lands, and what they can do from here.
 *
 * The rotating cover showcase (#197) sits at the top. Emir's front-door rebuild (#196) will
 * reshape the rest of this page; the selector `app-cover-showcase` is the join.
 *
 * The root used to redirect straight to the event list. That is the right screen for a
 * participant browsing, and the wrong one for staff at a door - they arrived at a list of
 * events with no way to reach the scanner except by knowing the URL. This offers each role
 * what that role actually does, from the same list the header reads.
 *
 * <b>Signed out is a first-class case (#160), not an empty version of the signed-in one.</b>
 * The greeting has no name to use and "signed in as" is not true, so that header is replaced
 * rather than left to render with blanks in it - and the page says what signing in would add,
 * since the one destination on offer is deliberately not the whole application.
 */
@Component({
  selector: 'app-home-page',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [RouterLink, CoverShowcase],
  templateUrl: './home-page.html',
  styleUrl: './home-page.scss',
})
export class HomePage {
  private readonly auth = inject(AuthService);
  protected readonly i18n = inject(TranslationService);

  protected readonly signedIn = computed(() => this.auth.isSignedIn());

  protected readonly name = computed(() => this.auth.currentUser()?.name ?? '');

  protected readonly roleLabel = computed(() => {
    const role = this.auth.role();
    return role ? this.i18n.t(`role.${role}`) : '';
  });

  protected readonly destinations = computed(() => destinationsFor(this.auth.role()));
}
