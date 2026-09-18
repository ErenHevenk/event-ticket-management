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

          <div class="app-footer__column app-footer__column--contact">
            <h2 class="app-footer__column-title">{{ i18n.t('footer.contact') }}</h2>
            <ul class="app-footer__contact-list">
              <li>
                <a class="app-footer__contact-card" href="mailto:admin@eventticket.local">
                  <span class="app-footer__contact-icon" aria-hidden="true">
                    <svg viewBox="0 0 24 24" fill="none">
                      <path
                        d="M4 7.2 12 12.8 20 7.2"
                        stroke="currentColor"
                        stroke-width="1.6"
                        stroke-linecap="round"
                        stroke-linejoin="round" />
                      <rect
                        x="4"
                        y="6"
                        width="16"
                        height="12"
                        rx="2"
                        stroke="currentColor"
                        stroke-width="1.6" />
                    </svg>
                  </span>
                  <span class="app-footer__contact-body">
                    <span class="app-footer__contact-label">{{ i18n.t('footer.contactEmailLabel') }}</span>
                    <span class="app-footer__contact-value">{{ i18n.t('footer.contactEmail') }}</span>
                  </span>
                </a>
              </li>
              <li>
                <a class="app-footer__contact-card" href="tel:+905111111111">
                  <span class="app-footer__contact-icon" aria-hidden="true">
                    <svg viewBox="0 0 24 24" fill="none">
                      <path
                        d="M8.2 5.5c.5 1.1 1.1 2.1 1.9 3 .8.9 1.7 1.6 2.8 2.1l1.6-1.6c.3-.3.8-.4 1.2-.2 1.3.5 2.5 1.2 3.6 2.3 1 1 1.8 2.2 2.3 3.5.2.4.1.9-.2 1.2l-1.6 1.6c.2 1.8-.3 3.7-1.4 5.3-1 1.5-2.4 2.8-4 3.7-1.8 1-3.8 1.4-5.8 1.1a17.8 17.8 0 0 1-6.5-2.6A17.8 17.8 0 0 1 3.1 14.3c-.3-2 .1-4 1.1-5.8 1-1.7 2.2-3.1 3.8-4.1 1.6-1 3.4-1.5 5.2-1.3l1.6 1.6c.3.3.4.8.2 1.2-.5 1.1-1.2 2.1-2.1 2.9-.8.8-1.8 1.4-2.9 1.9z"
                        stroke="currentColor"
                        stroke-width="1.5"
                        stroke-linecap="round"
                        stroke-linejoin="round" />
                    </svg>
                  </span>
                  <span class="app-footer__contact-body">
                    <span class="app-footer__contact-label">{{ i18n.t('footer.contactPhoneLabel') }}</span>
                    <span class="app-footer__contact-value">{{ i18n.t('footer.contactPhone') }}</span>
                  </span>
                </a>
              </li>
            </ul>
          </div>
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
