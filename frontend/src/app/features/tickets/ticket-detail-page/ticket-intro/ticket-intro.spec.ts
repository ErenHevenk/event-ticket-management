import { provideZonelessChangeDetection } from '@angular/core';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { beforeEach, describe, expect, it } from 'vitest';
import { TicketIntro } from './ticket-intro';

describe('TicketIntro', () => {
  let fixture: ComponentFixture<TicketIntro>;

  const root = (): HTMLElement => fixture.nativeElement.querySelector('.ticket-intro');
  const particles = (): NodeListOf<HTMLElement> =>
    fixture.nativeElement.querySelectorAll('.ticket-intro__particle, .ticket-intro__confetti-piece');

  beforeEach(() => {
    TestBed.configureTestingModule({ providers: [provideZonelessChangeDetection()] });
  });

  async function createFor(category: string): Promise<void> {
    fixture = TestBed.createComponent(TicketIntro);
    fixture.componentRef.setInput('category', category);
    await fixture.whenStable();
  }

  it('renders the scene matching the given category', async () => {
    await createFor('Music');

    expect(root().className).toContain('ticket-intro--music');
  });

  it('renders the fallback scene for an unrecognised category', async () => {
    await createFor('Cooking');

    expect(root().className).toContain('ticket-intro--celebration');
  });

  it('fires particles from both sides, not just one', async () => {
    await createFor('Theatre');

    const left = fixture.nativeElement.querySelectorAll('.ticket-intro__burst--left .ticket-intro__particle');
    const right = fixture.nativeElement.querySelectorAll('.ticket-intro__burst--right .ticket-intro__particle');

    expect(left.length).toBeGreaterThan(0);
    expect(right.length).toBe(left.length);
  });

  it('renders something for every scene, including the fallback', async () => {
    for (const category of ['Music', 'Theatre', 'Sports', 'Business', 'Software', 'Cooking']) {
      await createFor(category);
      expect(particles().length).toBeGreaterThan(0);
    }
  });

  it('matches camping and touring categories to their own scenes', async () => {
    await createFor('Camping Weekend');
    expect(root().className).toContain('ticket-intro--outdoors');

    await createFor('City Tour');
    expect(root().className).toContain('ticket-intro--travel');
  });

  it('renders one large category icon for every scene, and no human figure', async () => {
    for (const category of [
      'Music',
      'Theatre',
      'Sports',
      'Business',
      'Software',
      'Camping',
      'Tour',
      'Cooking',
    ]) {
      await createFor(category);

      expect(fixture.nativeElement.querySelectorAll('.ticket-intro__icon').length).toBe(1);
      expect(fixture.nativeElement.querySelector('.ticket-intro__figure-slot')).toBeNull();
    }
  });

  it('gives each scene its own prop, not a shared placeholder', async () => {
    const propSelectorFor: Record<string, string> = {
      Music: '.ticket-intro__spotlight',
      Theatre: '.ticket-intro__curtain',
      Sports: '.ticket-intro__track',
      Business: '.ticket-intro__bars',
      Software: '.ticket-intro__bracket',
      Camping: '.ticket-intro__tent',
      Tour: '.ticket-intro__balloon',
      Cooking: '.ticket-intro__disco-ball',
    };

    for (const [category, selector] of Object.entries(propSelectorFor)) {
      await createFor(category);
      expect(
        fixture.nativeElement.querySelector(selector),
        `${category} is missing ${selector}`,
      ).not.toBeNull();
    }
  });
});
