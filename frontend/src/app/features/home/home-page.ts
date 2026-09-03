import { ChangeDetectionStrategy, Component, computed, inject } from '@angular/core';
import { RouterLink } from '@angular/router';
import { AuthService } from '../../core/auth/auth.service';
import { destinationsFor } from '../../core/navigation/navigation';
import { TranslationService } from '../../core/i18n/translation.service';

/**
 * Where a signed-in person lands, and what they can do from here.
 *
 * The root used to redirect straight to the event list. That is the right screen for a
 * participant browsing, and the wrong one for staff at a door - they arrived at a list of
 * events with no way to reach the scanner except by knowing the URL. This offers each role
 * what that role actually does, from the same list the header reads.
 */
@Component({
  selector: 'app-home-page',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [RouterLink],
  templateUrl: './home-page.html',
  styleUrl: './home-page.scss',
})
export class HomePage {
  private readonly auth = inject(AuthService);
  protected readonly i18n = inject(TranslationService);

  protected readonly name = computed(() => this.auth.currentUser()?.name ?? '');

  protected readonly roleLabel = computed(() => {
    const role = this.auth.role();
    return role ? this.i18n.t(`role.${role}`) : '';
  });

  protected readonly destinations = computed(() => destinationsFor(this.auth.role()));
}
