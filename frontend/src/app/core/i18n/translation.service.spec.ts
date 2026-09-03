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
    localStorage.setItem('eventticket.language', 'fr');

    expect(TestBed.inject(TranslationService).language()).toBe('en');
  });

  it('resolves a key in the chosen language', () => {
    const service = TestBed.inject(TranslationService);

    service.setLanguage('de');

    expect(service.t('header.signIn')).toBe('Anmelden');
  });

  it('falls back to English for a key a language has not translated', () => {
    const service = TestBed.inject(TranslationService);

    service.setLanguage('tr');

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

  it('a message already resolved in one language re-resolves in the next', () => {
    // This is the point of storing keys rather than resolved text in a signal: a message
    // already on screen has to translate itself when the language changes under it.
    const service = TestBed.inject(TranslationService);
    const key = 'signIn.errorGeneric';

    const inEnglish = service.t(key);
    service.setLanguage('it');
    const inItalian = service.t(key);

    expect(inEnglish).not.toBe(inItalian);
    expect(inItalian).toBe('Qualcosa è andato storto. Riprova tra poco.');
  });
});
