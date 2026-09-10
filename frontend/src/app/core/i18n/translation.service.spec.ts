import { provideZonelessChangeDetection } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { beforeEach, describe, expect, it } from 'vitest';
import { TranslationService } from './translation.service';

describe('TranslationService', () => {
  beforeEach(() => {
    localStorage.clear();
    document.documentElement.lang = '';

    TestBed.configureTestingModule({
      providers: [provideZonelessChangeDetection()],
    });
  });

  it('defaults to English with nothing stored', () => {
    const service = TestBed.inject(TranslationService);

    expect(service.language()).toBe('en');
    expect(service.t('header.signIn')).toBe('Sign in');
  });

  it('starts from a previously stored language', () => {
    localStorage.setItem('eventticket.language', 'tr');

    expect(TestBed.inject(TranslationService).language()).toBe('tr');
  });

  it('ignores a stored value that is not one of the offered languages', () => {
    localStorage.setItem('eventticket.language', 'xx');

    expect(TestBed.inject(TranslationService).language()).toBe('en');
  });

  it('resolves a key in the chosen language', async () => {
    const service = TestBed.inject(TranslationService);

    await service.setLanguage('de');

    expect(service.t('header.signIn')).toBe('Anmelden');
  });

  // Before the chunk arrives, this reads no differently from a genuinely untranslated key -
  // both fall back to English - which is exactly the case this asserts, immediately rather
  // than after awaiting the switch.
  it('answers in English for a language whose chunk has not arrived yet', () => {
    const service = TestBed.inject(TranslationService);

    void service.setLanguage('tr');

    expect(service.t('header.signIn')).toBe('Sign in');
  });

  it('falls back to English for a key a language has not translated', async () => {
    const service = TestBed.inject(TranslationService);

    await service.setLanguage('tr');

    expect(service.t('nothing.translated.this.does.not.exist')).toBe(
      'nothing.translated.this.does.not.exist',
    );
  });

  it('persists the choice and updates the document language', () => {
    const service = TestBed.inject(TranslationService);

    service.setLanguage('ru');

    expect(localStorage.getItem('eventticket.language')).toBe('ru');
    expect(document.documentElement.lang).toBe('ru');
  });

  it('fills placeholders from the given params', () => {
    const service = TestBed.inject(TranslationService);

    expect(service.t('home.welcome', { name: 'Pat' })).toBe('Welcome back, Pat');
  });

  it('leaves a placeholder untouched when no matching param was given', () => {
    const service = TestBed.inject(TranslationService);

    expect(service.t('home.welcome', {})).toBe('Welcome back, {name}');
  });

  it('a message already resolved in one language re-resolves in the next', async () => {
    // This is the point of storing keys rather than resolved text in a signal: a message
    // already on screen has to translate itself when the language changes under it.
    const service = TestBed.inject(TranslationService);
    const key = 'signIn.errorGeneric';

    const inEnglish = service.t(key);
    await service.setLanguage('it');
    const inItalian = service.t(key);

    expect(inEnglish).not.toBe(inItalian);
    expect(inItalian).toBe('Qualcosa è andato storto. Riprova tra poco.');
  });

  it('ensureLoaded resolves immediately for English and for an already-loaded language', async () => {
    const service = TestBed.inject(TranslationService);

    await expect(service.ensureLoaded('en')).resolves.toBeUndefined();

    await service.setLanguage('fr');
    await expect(service.ensureLoaded('fr')).resolves.toBeUndefined();
  });

  it('does not start a second import for a language already loading', async () => {
    const service = TestBed.inject(TranslationService);

    // Two calls before either has resolved get back the same in-flight promise rather than
    // each kicking off its own import() - the second import would still resolve to the right
    // dictionary either way, so the only thing that could tell them apart is identity.
    const first = service.ensureLoaded('ru');
    const second = service.ensureLoaded('ru');

    expect(second).toBe(first);

    await first;
  });
});
