import { ComponentFixture, TestBed } from '@angular/core/testing';
import { beforeEach, describe, expect, it } from 'vitest';
import { Language } from './languages';
import { FlagIcon } from './flag-icon';

describe('FlagIcon', () => {
  let fixture: ComponentFixture<FlagIcon>;

  beforeEach(async () => {
    await TestBed.configureTestingModule({ imports: [FlagIcon] }).compileComponents();
    fixture = TestBed.createComponent(FlagIcon);
  });

  function render(code: Language): SVGElement | null {
    fixture.componentRef.setInput('code', code);
    fixture.detectChanges();

    return fixture.nativeElement.querySelector('svg');
  }

  it.each(['en', 'tr', 'de', 'ru', 'it'] as Language[])(
    'draws a flag for %s',
    (code) => {
      // Shapes, not an emoji glyph - the whole point is not depending on the platform's
      // font to draw the flag, so this only has to prove something was drawn.
      expect(render(code)).not.toBeNull();
    },
  );

  it('draws a different flag for each language', () => {
    const markup = (['en', 'tr', 'de', 'ru', 'it'] as Language[]).map(
      (code) => render(code)!.outerHTML,
    );

    expect(new Set(markup).size).toBe(markup.length);
  });
});
