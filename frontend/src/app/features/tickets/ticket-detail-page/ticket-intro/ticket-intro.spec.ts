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
});
