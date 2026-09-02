import { provideHttpClient } from '@angular/common/http';
import { provideHttpClientTesting } from '@angular/common/http/testing';
import { provideZonelessChangeDetection } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';
import { beforeEach, describe, expect, it, vi } from 'vitest';
import { App } from './app';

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
    localStorage.clear();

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
        provideRouter([]),
        provideHttpClient(),
        provideHttpClientTesting(),
      ],
    });
  });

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
  });

  it('shows sign-in and sign-up links when nobody is signed in', async () => {
    const fixture = TestBed.createComponent(App);
    await fixture.whenStable();

    const element: HTMLElement = fixture.nativeElement;

    expect(element.querySelector('a[href="/sign-in"]')).not.toBeNull();
    expect(element.querySelector('a[href="/sign-up"]')).not.toBeNull();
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
});
