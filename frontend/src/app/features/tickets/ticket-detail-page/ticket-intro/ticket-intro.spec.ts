import { provideZonelessChangeDetection } from '@angular/core';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { beforeEach, describe, expect, it } from 'vitest';
import { TicketIntro } from './ticket-intro';

describe('TicketIntro', () => {
  let fixture: ComponentFixture<TicketIntro>;

  const root = (): HTMLElement => fixture.nativeElement.querySelector('.ticket-intro');
  const caption = (): string =>
    fixture.nativeElement.querySelector('.ticket-intro__caption')?.textContent ?? '';
  const skipButton = (): HTMLButtonElement =>
    fixture.nativeElement.querySelector('.ticket-intro__skip');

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
    expect(caption()).toContain('Warming up for the show');
  });

  it('renders the fallback scene for an unrecognised category', async () => {
    await createFor('Cooking');

    expect(root().className).toContain('ticket-intro--celebration');
  });

  it('emits skip when the skip control is clicked', async () => {
    await createFor('Sports');

    let skipped = false;
    fixture.componentInstance.skip.subscribe(() => {
      skipped = true;
    });

    skipButton().click();

    expect(skipped).toBe(true);
  });
});
