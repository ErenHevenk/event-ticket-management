import { provideZonelessChangeDetection } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest';
import { ThemeService } from './theme.service';

describe('ThemeService', () => {
  let changeListeners: Array<(event: { matches: boolean }) => void>;

  function stubMatchMedia(matches: boolean): void {
    changeListeners = [];
    vi.stubGlobal(
      'matchMedia',
      vi.fn().mockReturnValue({
        matches,
        media: '(prefers-color-scheme: dark)',
        addEventListener: (_: string, listener: (event: { matches: boolean }) => void) =>
          changeListeners.push(listener),
        removeEventListener: () => {},
      }),
    );
  }

  const fireSystemChange = (matches: boolean) =>
    changeListeners.forEach((listener) => listener({ matches }));

  beforeEach(() => {
    localStorage.clear();
    document.documentElement.removeAttribute('data-theme');
    stubMatchMedia(false);

    TestBed.configureTestingModule({
      providers: [provideZonelessChangeDetection()],
    });
  });

  afterEach(() => vi.unstubAllGlobals());

  it('follows the OS when nothing has been chosen', () => {
    stubMatchMedia(true);

    expect(TestBed.inject(ThemeService).isDark()).toBe(true);
  });

  it('an explicit light choice overrides a dark OS', () => {
    localStorage.setItem('eventticket.theme', 'light');
    stubMatchMedia(true);

    expect(TestBed.inject(ThemeService).isDark()).toBe(false);
  });

  it('an explicit dark choice overrides a light OS', () => {
    localStorage.setItem('eventticket.theme', 'dark');

    expect(TestBed.inject(ThemeService).isDark()).toBe(true);
  });

  it('toggle flips the displayed theme and persists it', () => {
    const service = TestBed.inject(ThemeService);

    service.toggle();

    expect(service.isDark()).toBe(true);
    expect(localStorage.getItem('eventticket.theme')).toBe('dark');
    expect(document.documentElement.getAttribute('data-theme')).toBe('dark');
  });

  it('toggle from a dark OS with no explicit choice goes light on the first click', () => {
    stubMatchMedia(true);
    const service = TestBed.inject(ThemeService);

    service.toggle();

    expect(service.isDark()).toBe(false);
    expect(localStorage.getItem('eventticket.theme')).toBe('light');
  });

  it('updates live when the OS preference changes with no explicit choice', () => {
    const service = TestBed.inject(ThemeService);

    fireSystemChange(true);

    expect(service.isDark()).toBe(true);
  });

  it('an explicit choice is not disturbed by a later OS change', () => {
    localStorage.setItem('eventticket.theme', 'light');
    const service = TestBed.inject(ThemeService);

    fireSystemChange(true);

    expect(service.isDark()).toBe(false);
  });
});
