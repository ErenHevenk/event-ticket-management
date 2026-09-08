import { Component, signal } from '@angular/core';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { afterEach, beforeEach, describe, expect, it } from 'vitest';
import { LANGUAGES } from './languages';
import { LocalisedDatePipe } from './localised-date.pipe';
import { TranslationService } from './translation.service';

/**
 * The bug this fixes was visible rather than assertable: a page translated into German down to
 * the last label still said `Wednesday 16 September 2026`, because Angular's date pipe formats
 * in the locale the app was compiled with and nothing had ever told it otherwise.
 *
 * So these assert the property rather than a format string. Pinning "16. September 2026"
 * would be pinning Angular's CLDR data, which is not ours and does change between versions;
 * what matters is that two languages disagree, that the disagreement is the right way round,
 * and that switching back returns.
 */
@Component({
  imports: [LocalisedDatePipe],
  template: `{{ value() | date: format() }}`,
})
class Host {
  // Signals rather than plain fields: change detection is zoneless, so a bare assignment
  // never marks the view dirty and detectChanges() would refresh nothing.
  readonly value = signal<string | null>('2026-09-16T13:00:00Z');
  readonly format = signal('EEEE d MMMM y');
}

describe('LocalisedDatePipe', () => {
  let fixture: ComponentFixture<Host>;
  let i18n: TranslationService;

  beforeEach(async () => {
    await TestBed.configureTestingModule({ imports: [Host] }).compileComponents();

    fixture = TestBed.createComponent(Host);
    i18n = TestBed.inject(TranslationService);
    i18n.setLanguage('en');
    fixture.detectChanges();
  });

  afterEach(() => i18n.setLanguage('en'));

  function text(): string {
    return ((fixture.nativeElement as HTMLElement).textContent ?? '').trim();
  }

  function inLanguage(language: 'en' | 'tr' | 'de' | 'ru' | 'it' | 'fr'): string {
    i18n.setLanguage(language);
    fixture.detectChanges();
    return text();
  }

  it('writes the month in the chosen language', () => {
    // The failing case from #83: a fully German page with an English date on it.
    expect(inLanguage('en')).toContain('September');
    expect(inLanguage('de')).toContain('September');
    expect(inLanguage('de')).not.toContain('Wednesday');
    expect(inLanguage('de')).toContain('Mittwoch');
  });

  it('gives German and Turkish different words for the same instant', () => {
    const german = inLanguage('de');
    const turkish = inLanguage('tr');

    expect(german).not.toBe(turkish);
    expect(german).toContain('Mittwoch');
    expect(turkish).toContain('Eylül');
  });

  it('comes back to English when the reader switches back', () => {
    // A one-way conversion would look correct in every screenshot anybody took.
    const first = inLanguage('en');
    inLanguage('ru');

    expect(inLanguage('en')).toBe(first);
    expect(inLanguage('en')).toContain('Wednesday');
  });

  it('has data for every language the switcher offers', () => {
    // The switcher and the locale registration are two lists, and a language added to one and
    // not the other renders a blank date rather than failing loudly.
    for (const { code } of LANGUAGES) {
      expect(inLanguage(code), `${code} formatted to nothing`).toBeTruthy();
      expect(inLanguage(code)).toContain('2026');
    }
  });

  it('follows the language for a named format too, not only an explicit one', () => {
    // `longDate` and `medium` are the two named formats in the app, and they are the ones
    // whose day/month order comes from the locale rather than from the template.
    fixture.componentInstance.format.set('longDate');

    const english = inLanguage('en');
    const italian = inLanguage('it');

    expect(english).not.toBe(italian);
    expect(italian).toContain('settembre');
  });

  it('reads English as en-GB, so the named formats match the day-first templates', () => {
    // The one deliberate change to English. `longDate` was "September 16, 2026" under en-US,
    // sitting next to rows the templates render as "16 September 2026".
    fixture.componentInstance.format.set('longDate');

    expect(inLanguage('en')).toBe('16 September 2026');
  });

  it('renders nothing for an absent date rather than the word null', () => {
    fixture.componentInstance.value.set(null);
    fixture.detectChanges();

    expect(text()).toBe('');
  });

  it('renders nothing for a value that is not a date rather than throwing', () => {
    // Angular's pipe throws here, which on a list screen would take the whole page down over
    // one bad row.
    fixture.componentInstance.value.set('not a date');
    fixture.detectChanges();

    expect(text()).toBe('');
  });
});
