import { ChangeDetectionStrategy, Component, computed, inject } from '@angular/core';
import { RouterLink } from '@angular/router';
import { AuthService } from '../auth/auth.service';
import { UserRole } from '../auth/user-role';
import { TranslationService } from '../i18n/translation.service';
import { BrandLogo } from './brand-logo';
import { footerColumnsFor } from './footer-columns';

interface FooterCta {
  readonly path: string;
  readonly labelKey: string;
}

function footerCtaFor(role: UserRole | null): FooterCta {
  if (role === null) {
    return { path: '/sign-up', labelKey: 'footer.ctaGuest' };
  }

  if (role === 'Organizer' || role === 'Admin') {
    return { path: '/organizer/events/new', labelKey: 'footer.ctaOrganizer' };
  }

  if (role === 'Staff') {
    return { path: '/check-in', labelKey: 'footer.ctaStaff' };
  }

  return { path: '/events', labelKey: 'footer.ctaParticipant' };
}

@Component({
  selector: 'app-footer',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [RouterLink, BrandLogo],
  template: `
    <footer class="app-footer">
      <div class="app-footer__separator" role="separator" aria-hidden="true"></div>

      <div class="app-footer__panel">
        <div class="app-footer__hero">
          <div class="app-footer__top">
            <div class="app-footer__masthead">
              <a class="app-footer__brand" routerLink="/">
                <app-brand-logo class="app-footer__logo" />
                <span class="app-footer__brand-name">Event &amp; Ticket Management</span>
              </a>
              <p class="app-footer__tagline">{{ i18n.t('footer.tagline') }}</p>
            </div>

            <a class="app-footer__cta" [routerLink]="cta().path">
              <span>{{ i18n.t(cta().labelKey) }}</span>
              <span class="app-footer__cta-arrow" aria-hidden="true">→</span>
            </a>
          </div>
        </div>

        <div class="app-footer__grid">
          @for (column of columns(); track column.titleKey) {
            <div class="app-footer__column">
              <h2 class="app-footer__column-title">{{ i18n.t(column.titleKey) }}</h2>
              <ul class="app-footer__links">
                @for (link of column.links; track link.path) {
                  <li>
                    <a [routerLink]="link.path">{{ i18n.t(link.labelKey) }}</a>
                  </li>
                }
              </ul>
            </div>
          }
        </div>

        <div class="app-footer__bottom">
          <p class="app-footer__copyright">
            {{ i18n.t('footer.copyright', { year }) }}
          </p>

          <nav class="app-footer__bottom-links" [attr.aria-label]="i18n.t('footer.bottomNavLabel')">
            <a routerLink="/events">{{ i18n.t('nav.events.label') }}</a>
            @if (!auth.isSignedIn()) {
              <a routerLink="/sign-in">{{ i18n.t('header.signIn') }}</a>
            } @else {
              <a routerLink="/profile">{{ i18n.t('nav.profile.label') }}</a>
            }
          </nav>
        </div>
      </div>
    </footer>
  `,
})
export class AppFooter {
  protected readonly auth = inject(AuthService);
  protected readonly i18n = inject(TranslationService);
  protected readonly year = new Date().getFullYear();

  protected readonly columns = computed(() => footerColumnsFor(this.auth.role()));
  protected readonly cta = computed(() => footerCtaFor(this.auth.role()));
}
