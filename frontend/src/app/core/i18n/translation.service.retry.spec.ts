import { provideZonelessChangeDetection } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { beforeEach, describe, expect, it } from 'vitest';
import { I18N_LOADERS, LanguageLoaders, TranslationService } from './translation.service';
import realDe from './translations.de';

/**
 * `ensureLoaded`'s retry behaviour, found in review on #183: a chunk that fails once - a flaky
 * connection, or a deploy that replaced the hashed filename under an open tab - must not leave
 * every later switch to that language returning the same cached rejection forever.
 *
 * `I18N_LOADERS` exists as its own token rather than a plain constant specifically so this is
 * testable at all: this project's harness refuses `vi.mock` on a relative import ("Please use
 * Angular TestBed for mocking dependencies"), so a real dynamic import cannot be made to fail
 * on demand any other way.
 */
describe('TranslationService - a chunk that fails once', () => {
  let callCount = 0;

  beforeEach(() => {
    localStorage.clear();
    document.documentElement.lang = '';
    callCount = 0;

    const loaders: LanguageLoaders = {
      tr: () => import('./translations.tr'),
      // Fails exactly once, then answers with the real dictionary - so the test proves a
      // retry actually happens rather than merely that the initial call can fail.
      de: () => {
        callCount += 1;
        return callCount === 1
          ? Promise.reject(new Error('simulated chunk load failure'))
          : Promise.resolve({ default: realDe });
      },
      ru: () => import('./translations.ru'),
      it: () => import('./translations.it'),
      fr: () => import('./translations.fr'),
    };

    TestBed.configureTestingModule({
      providers: [provideZonelessChangeDetection(), { provide: I18N_LOADERS, useValue: loaders }],
    });
  });

  it('retries on the next call rather than returning the same rejection forever', async () => {
    const service = TestBed.inject(TranslationService);

    // The first switch hits the simulated failure. t() stays on the English fallback - the
    // point of ADR-0023's design - and nothing here is meant to suppress the rejection as an
    // uncaught error, only to prove the promise actually rejects.
    await expect(service.setLanguage('de')).rejects.toThrow('simulated chunk load failure');
    expect(service.t('header.signIn')).toBe('Sign in');

    // Before the fix, the rejected promise stayed cached in `loading` and every later call
    // returned that same rejection - this is the request that used to fail forever.
    await expect(service.ensureLoaded('de')).resolves.toBeUndefined();
    expect(service.t('header.signIn')).toBe('Anmelden');
    expect(callCount).toBe(2);
  });
});
