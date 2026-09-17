import { provideHttpClient } from '@angular/common/http';
import { provideHttpClientTesting } from '@angular/common/http/testing';
import { Component, provideZonelessChangeDetection } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { NavigationEnd, provideRouter, Router } from '@angular/router';
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest';
import { App } from './app';
import { headerOverHero } from './core/layout/header-over-hero';
import { siteFooterHidden } from './core/layout/site-footer';

@Component({ template: '', standalone: true })
class StubPage {}

/**
 * The shell, and the suite's floor.
 *
 * `@angular/build:unit-test` fails outright when no spec matches, so a repository with a
 * configured runner and no specs cannot have a green frontend job at all. This keeps one
 * honest assertion in place so the CI workflow stands on its own rather than waiting for
 * somebody else's branch to bring the first test with it.
 */
describe('App', () => {
  beforeEach(() => {
    // Other spec files (app.routes.spec.ts) sign in as a role by writing a token straight
    // to localStorage and never clean up after themselves. Without this, whichever test
    // happens to run after one of theirs inherits a signed-in session and this suite's
    // outcome depends on file execution order instead of on what App actually renders.
    // Node 22+ leaves `localStorage` undefined unless `--localstorage-file` is set.
    // jsdom provides one; this stub covers the isolate worker that has neither.
    if (typeof globalThis.localStorage === 'undefined' || !globalThis.localStorage) {
      const store = new Map<string, string>();
      vi.stubGlobal('localStorage', {
        get length() {
          return store.size;
        },
        clear: () => store.clear(),
        getItem: (key: string) => store.get(key) ?? null,
        key: (index: number) => [...store.keys()][index] ?? null,
        removeItem: (key: string) => {
          store.delete(key);
        },
        setItem: (key: string, value: string) => {
          store.set(key, value);
        },
      });
    } else {
      globalThis.localStorage.clear();
    }

    // App also injects ThemeService, which reads matchMedia at construction time - jsdom
    // does not implement it, so every test here needs the stub in place before createComponent.
    document.documentElement.removeAttribute('data-theme');
    vi.stubGlobal(
      'matchMedia',
      vi.fn().mockReturnValue({
        matches: false,
        media: '(prefers-color-scheme: dark)',
        addEventListener: () => {},
        removeEventListener: () => {},
      }),
    );

    TestBed.configureTestingModule({
      providers: [
        provideZonelessChangeDetection(),
        provideRouter([
          { path: '', component: StubPage },
          { path: 'events', component: StubPage },
          { path: 'sign-in', component: StubPage },
          { path: 'sign-up', component: StubPage },
          { path: 'profile', component: StubPage },
          { path: 'tickets/mine', component: StubPage },
          { path: 'favourites/mine', component: StubPage },
          { path: 'cart', component: StubPage },
          { path: 'organizer/events', component: StubPage },
          { path: 'organizer/events/new', component: StubPage },
          { path: 'organizer/reports', component: StubPage },
          { path: 'admin/approvals', component: StubPage },
          { path: 'check-in', component: StubPage },
          { path: 'events/:eventId/dashboard', component: StubPage },
          { path: 'admin/venues', component: StubPage },
          { path: 'admin/categories', component: StubPage },
        ]),
        provideHttpClient(),
        provideHttpClientTesting(),
      ],
    });
  });

  afterEach(() => {
    headerOverHero.set(false);
    siteFooterHidden.set(false);
  });

  /** AuthService reads the claims without verifying them, so an unsigned token is enough. */
  function signIn(role: string): void {
    const payload = {
      sub: '0199a1b2-c3d4-7e5f-8a9b-000000000001',
      name: 'Test User',
      email: 'test@eventticket.local',
      role,
      exp: Math.floor(Date.now() / 1000) + 3600,
    };

    localStorage.setItem(
      'eventticket.access-token',
      `header.${btoa(JSON.stringify(payload))}.signature`,
    );
  }

  async function render(): Promise<HTMLElement> {
    const fixture = TestBed.createComponent(App);
    await fixture.whenStable();

    return fixture.nativeElement as HTMLElement;
  }

  it('renders the shell around a router outlet', async () => {
    const fixture = TestBed.createComponent(App);
    await fixture.whenStable();

    const element: HTMLElement = fixture.nativeElement;

    expect(element.querySelector('.app-header__brand')?.textContent).toContain(
      'Event & Ticket Management',
    );

    // Every screen in the application is rendered through this one outlet. If it stops
    // being here, no route can draw anything, and no route test would explain why.
    expect(element.querySelector('router-outlet')).not.toBeNull();
    expect(element.querySelector('.app-footer')).not.toBeNull();
    expect(element.querySelector('.app-footer__tagline')).not.toBeNull();
    expect(element.querySelectorAll('.app-footer__column').length).toBeGreaterThan(0);
  });

  it('shows role-based footer columns when signed in', async () => {
    signIn('Participant');
    const element = await render();

    expect(element.textContent).toContain('My account');
    expect(element.querySelector('a[href="/tickets/mine"]')).not.toBeNull();
    expect(element.querySelector('a[href="/favourites/mine"]')).not.toBeNull();
  });

  it('shows sign-in and sign-up links when nobody is signed in', async () => {
    const fixture = TestBed.createComponent(App);
    await fixture.whenStable();

    const element: HTMLElement = fixture.nativeElement;

    expect(element.querySelector('a[href="/sign-in"]')).not.toBeNull();
    expect(element.querySelector('a[href="/sign-up"]')).not.toBeNull();
  });

  it('offers the language switcher before signing in, not only after', async () => {
    // It first shipped inside the signed-in-only search bar, which meant an anonymous
    // visitor on the sign-in or sign-up screen had no way to reach it at all - exactly the
    // screens the translations were built for.
    const element = await render();

    expect(element.querySelector('.app-header__language')).not.toBeNull();
  });

  it('changing the language re-translates text already on screen', async () => {
    const fixture = TestBed.createComponent(App);
    await fixture.whenStable();

    const element: HTMLElement = fixture.nativeElement;

    expect(element.querySelector('a[href="/sign-in"]')?.textContent).toBe('Sign in');

    const toggle: HTMLButtonElement = element.querySelector('.app-header__language-toggle')!;
    toggle.click();
    await fixture.whenStable();

    const options = Array.from(
      element.querySelectorAll<HTMLButtonElement>('.app-header__menu-option'),
    );
    const turkish = options.find((option) => option.textContent?.includes('Türkçe'))!;
    turkish.click();
    await fixture.whenStable();

    expect(element.querySelector('a[href="/sign-in"]')?.textContent).toBe('Giriş yap');
    // Choosing an option also closes the menu, rather than leaving it open over the page.
    expect(element.querySelector('.app-header__menu')).toBeNull();
  });

  it('shows a flag badge for the current language and closes the menu on the backdrop', async () => {
    const fixture = TestBed.createComponent(App);
    await fixture.whenStable();

    const element: HTMLElement = fixture.nativeElement;

    // A flag drawn as shapes, not an emoji - Windows falls back to the two-letter country
    // code as plain text for most flag emoji, which is what sent this looking for a fix.
    expect(
      element.querySelector('.app-header__language-toggle .app-header__flag svg'),
    ).not.toBeNull();

    element.querySelector<HTMLButtonElement>('.app-header__language-toggle')!.click();
    await fixture.whenStable();
    expect(element.querySelector('.app-header__menu')).not.toBeNull();

    element.querySelector<HTMLButtonElement>('.app-header__menu-backdrop')!.click();
    await fixture.whenStable();

    expect(element.querySelector('.app-header__menu')).toBeNull();
  });

  it('shows an avatar with the user\'s initial instead of a bare name and role', async () => {
    signIn('Organizer');
    const element = await render();

    expect(element.querySelector('.app-header__avatar')?.textContent?.trim()).toBe('T');
  });

  it('lists Profile and Sign out in the account menu behind the avatar, not loose in the header', async () => {
    // Both used to sit in their own separate spot in the header - Profile in the
    // destinations row, Sign out as a bare text link - which is the complaint that sent
    // them both behind one avatar instead.
    signIn('Organizer');
    const fixture = TestBed.createComponent(App);
    await fixture.whenStable();

    const element: HTMLElement = fixture.nativeElement;
    const header = element.querySelector('.app-header') as HTMLElement;
    expect(header.querySelector('a[href="/profile"]')).toBeNull();
    expect(element.querySelector('.app-footer a[href="/profile"]')).not.toBeNull();

    element.querySelector<HTMLButtonElement>('.app-header__avatar')!.click();
    await fixture.whenStable();

    const options = Array.from(
      element.querySelectorAll<HTMLElement>('.app-header__menu-option'),
    ).map((option) => option.textContent?.trim());

    expect(options).toContain('Profile');
    expect(options.some((text) => text?.includes('Sign out'))).toBe(true);
  });

  it('offers a participant their tickets, and not the scanner', async () => {
    // Both routes existed before this and neither was linked from anywhere; a participant
    // could only reach their own tickets by knowing the URL.
    signIn('Participant');
    const element = await render();

    expect(element.querySelector('a[href="/tickets/mine"]')).not.toBeNull();
    expect(element.querySelector('a[href="/check-in"]')).toBeNull();
  });

  it('offers staff the scanner, and not somebody else\'s tickets', async () => {
    signIn('Staff');
    const element = await render();

    expect(element.querySelector('a[href="/check-in"]')).not.toBeNull();
    expect(element.querySelector('a[href="/tickets/mine"]')).toBeNull();
  });

  it('offers an organizer their events and a way to start one', async () => {
    signIn('Organizer');
    const element = await render();

    expect(element.querySelector('a[href="/organizer/events"]')).not.toBeNull();
    expect(element.querySelector('a[href="/organizer/events/new"]')).not.toBeNull();
  });

  it('offers an admin the approval queue', async () => {
    signIn('Admin');
    const element = await render();

    expect(element.querySelector('a[href="/admin/approvals"]')).not.toBeNull();
  });

  it('offers a signed-out visitor the events list, and only that', async () => {
    // This asserted the destinations nav was absent entirely until #160. It has to be there
    // now: browsing is what somebody does before deciding to have an account, and a visitor
    // who reached /events any other way had no link back to it.
    const element = await render();

    expect(element.querySelector('a[href="/events"]')).not.toBeNull();
  });

  it('offers a signed-out visitor nothing that would bounce them to sign-in', async () => {
    // The control. Rendering the nav for everybody is the generous failure, and the worse
    // one: a header advertising a cart and a ticket list that redirect the moment they are
    // clicked reads as broken rather than as locked.
    const element = await render();

    for (const path of ['/tickets/mine', '/cart', '/check-in', '/admin/approvals', '/organizer/events']) {
      expect(element.querySelector(`a[href="${path}"]`), `${path} was offered anonymously`).toBeNull();
    }
  });

  it('sends a signed-out user away from the page they were on', async () => {
    // Otherwise signing out from an organizer- or staff-only screen leaves that screen on
    // the glass, now rendered for an anonymous visitor.
    signIn('Organizer');
    const fixture = TestBed.createComponent(App);
    await fixture.whenStable();

    const router = TestBed.inject(Router);
    const navigateByUrl = vi.spyOn(router, 'navigateByUrl').mockResolvedValue(true);

    // Sign out lives behind the account menu now, next to Profile - opening it is part of
    // reaching the button, not a detail this test can skip past.
    const element: HTMLElement = fixture.nativeElement;
    element.querySelector<HTMLButtonElement>('.app-header__avatar')!.click();
    await fixture.whenStable();

    const signOutButton = Array.from(
      element.querySelectorAll<HTMLButtonElement>('.app-header__menu-option'),
    ).find((button) => button.textContent?.includes('Sign out'))!;
    signOutButton.click();

    expect(navigateByUrl).toHaveBeenCalledWith('/');
  });

  it('the theme toggle flips data-theme on the document element', async () => {
    const fixture = TestBed.createComponent(App);
    await fixture.whenStable();

    const toggle: HTMLButtonElement = fixture.nativeElement.querySelector(
      '.app-header__theme-toggle',
    );
    toggle.click();
    await fixture.whenStable();

    expect(document.documentElement.getAttribute('data-theme')).toBe('dark');
  });

  it('paints the ghost wash on every screen', async () => {
    const router = TestBed.inject(Router);
    await router.navigateByUrl('/events');

    const fixture = TestBed.createComponent(App);
    fixture.detectChanges();
    await fixture.whenStable();

    const header = fixture.nativeElement.querySelector('.app-header') as HTMLElement;
    expect(header.classList.contains('app-header--over-hero')).toBe(false);
  });

  it('pins the header over the cover only on the front door', async () => {
    const router = TestBed.inject(Router);
    await router.navigateByUrl('/');

    const fixture = TestBed.createComponent(App);
    fixture.detectChanges();
    await fixture.whenStable();

    const header = fixture.nativeElement.querySelector('.app-header') as HTMLElement;
    expect(header.classList.contains('app-header--over-hero')).toBe(true);
  });

  it('drops the overlay header as soon as navigation leaves the front door', async () => {
    const router = TestBed.inject(Router);
    await router.navigateByUrl('/');

    const fixture = TestBed.createComponent(App);
    fixture.detectChanges();
    await fixture.whenStable();

    const header = () =>
      fixture.nativeElement.querySelector('.app-header') as HTMLElement;
    const main = () => fixture.nativeElement.querySelector('.app-main') as HTMLElement;

    expect(header().classList.contains('app-header--over-hero')).toBe(true);

    const navigation = router.navigateByUrl('/events');
    fixture.detectChanges();

    expect(header().classList.contains('app-header--over-hero')).toBe(false);
    expect(main().classList.contains('app-main--nav-hidden')).toBe(true);

    await navigation;
    fixture.detectChanges();
    await fixture.whenStable();

    expect(main().classList.contains('app-main--nav-hidden')).toBe(false);
  });

  it('hides Events and pins the overlay as soon as navigation heads home', async () => {
    const router = TestBed.inject(Router);
    await router.navigateByUrl('/events');

    const fixture = TestBed.createComponent(App);
    fixture.detectChanges();
    await fixture.whenStable();

    const header = () =>
      fixture.nativeElement.querySelector('.app-header') as HTMLElement;
    const main = () => fixture.nativeElement.querySelector('.app-main') as HTMLElement;

    expect(header().classList.contains('app-header--over-hero')).toBe(false);

    const navigation = router.navigateByUrl('/');
    fixture.detectChanges();

    expect(header().classList.contains('app-header--over-hero')).toBe(true);
    expect(main().classList.contains('app-main--nav-hidden')).toBe(true);

    await navigation;
    fixture.detectChanges();
    await fixture.whenStable();

    expect(header().classList.contains('app-header--over-hero')).toBe(true);
    expect(main().classList.contains('app-main--nav-hidden')).toBe(false);
  });

  it('applies the overlay in the same turn home lands, not a frame later', async () => {
    const router = TestBed.inject(Router);
    await router.navigateByUrl('/events');

    const fixture = TestBed.createComponent(App);
    fixture.detectChanges();
    await fixture.whenStable();

    const header = () =>
      fixture.nativeElement.querySelector('.app-header') as HTMLElement;
    let overlayClassOnEnd = false;
    const subscription = router.events.subscribe((event) => {
      if (event instanceof NavigationEnd && event.urlAfterRedirects.split('?')[0] === '/') {
        overlayClassOnEnd = header().classList.contains('app-header--over-hero');
      }
    });

    await router.navigateByUrl('/');
    subscription.unsubscribe();

    expect(overlayClassOnEnd).toBe(true);
  });

  it('arrives on home with the overlay from every header destination', async () => {
    const router = TestBed.inject(Router);
    const destinations = [
      '/events',
      '/sign-in',
      '/sign-up',
      '/profile',
      '/tickets/mine',
      '/favourites/mine',
      '/cart',
      '/organizer/events',
      '/organizer/events/new',
      '/organizer/reports',
      '/admin/approvals',
      '/check-in',
      '/admin/venues',
      '/admin/categories',
    ];

    const fixture = TestBed.createComponent(App);
    fixture.detectChanges();
    await fixture.whenStable();

    const header = () => fixture.nativeElement.querySelector('.app-header') as HTMLElement;

    for (const path of destinations) {
      await router.navigateByUrl(path);
      fixture.detectChanges();
      await fixture.whenStable();
      expect(header().classList.contains('app-header--over-hero')).toBe(false);

      await router.navigateByUrl('/');
      fixture.detectChanges();
      await fixture.whenStable();
      expect(header().classList.contains('app-header--over-hero')).toBe(true);
    }
  });

  it('hides the outlet during organizer navigation too', async () => {
    const router = TestBed.inject(Router);
    await router.navigateByUrl('/organizer/events');

    const fixture = TestBed.createComponent(App);
    fixture.detectChanges();
    await fixture.whenStable();

    const main = () => fixture.nativeElement.querySelector('.app-main') as HTMLElement;

    const navigation = router.navigateByUrl('/organizer/reports');
    fixture.detectChanges();

    expect(main().classList.contains('app-main--nav-hidden')).toBe(true);

    await navigation;
    fixture.detectChanges();
    await fixture.whenStable();

    expect(main().classList.contains('app-main--nav-hidden')).toBe(false);
  });

  it('hides the site footer on check-in and the live dashboard', async () => {
    const router = TestBed.inject(Router);
    const fixture = TestBed.createComponent(App);
    fixture.detectChanges();
    await fixture.whenStable();

    const footer = () => fixture.nativeElement.querySelector('.app-footer');

    await router.navigateByUrl('/events');
    fixture.detectChanges();
    await fixture.whenStable();
    expect(footer()).not.toBeNull();

    await router.navigateByUrl('/check-in');
    fixture.detectChanges();
    await fixture.whenStable();
    expect(footer()).toBeNull();

    await router.navigateByUrl('/events/0199a1b2-c3d4-7e5f-8a9b-000000000001/dashboard');
    fixture.detectChanges();
    await fixture.whenStable();
    expect(footer()).toBeNull();

    await router.navigateByUrl('/sign-in');
    fixture.detectChanges();
    await fixture.whenStable();
    expect(footer()).not.toBeNull();
  });

  it('does not hide the catalogue when only the filter query string changes', async () => {
    const router = TestBed.inject(Router);
    await router.navigateByUrl('/events');

    const fixture = TestBed.createComponent(App);
    fixture.detectChanges();
    await fixture.whenStable();

    const main = () => fixture.nativeElement.querySelector('.app-main') as HTMLElement;
    const navigation = router.navigateByUrl('/events?city=Istanbul');
    fixture.detectChanges();

    expect(main().classList.contains('app-main--nav-hidden')).toBe(false);

    await navigation;
    fixture.detectChanges();
    await fixture.whenStable();

    expect(main().classList.contains('app-main--nav-hidden')).toBe(false);
  });
});
