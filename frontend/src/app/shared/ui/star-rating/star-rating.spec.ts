import { provideZonelessChangeDetection } from '@angular/core';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { beforeEach, describe, expect, it } from 'vitest';
import { StarRating } from './star-rating';

describe('StarRating', () => {
  let fixture: ComponentFixture<StarRating>;

  const stars = () => fixture.nativeElement.querySelectorAll('.star');
  const buttons = (): HTMLButtonElement[] =>
    Array.from(fixture.nativeElement.querySelectorAll('button.star--button'));
  const filled = () => fixture.nativeElement.querySelectorAll('.star--filled').length;

  beforeEach(async () => {
    TestBed.configureTestingModule({
      providers: [provideZonelessChangeDetection()],
    });

    fixture = TestBed.createComponent(StarRating);
    await fixture.whenStable();
  });

  it('draws five stars and fills none until one is chosen', () => {
    expect(stars()).toHaveLength(5);
    expect(filled()).toBe(0);
  });

  it('fills every star up to the chosen one', async () => {
    fixture.componentRef.setInput('value', 3);
    await fixture.whenStable();

    expect(filled()).toBe(3);
  });

  it('reports the star that was clicked', async () => {
    buttons()[3].click();
    await fixture.whenStable();

    expect(fixture.componentInstance.value()).toBe(4);
    expect(filled()).toBe(4);
  });

  it('clears the rating when the chosen star is clicked again', async () => {
    buttons()[3].click();
    await fixture.whenStable();
    buttons()[3].click();
    await fixture.whenStable();

    // Clearing is the only way back to "nothing chosen", so it has to keep working.
    expect(fixture.componentInstance.value()).toBe(0);
    expect(filled()).toBe(0);
  });

  it('offers keyboard-reachable radio buttons while it is editable', () => {
    expect(buttons()).toHaveLength(5);
    expect(buttons()[0].getAttribute('role')).toBe('radio');
    expect(buttons()[0].getAttribute('aria-label')).toBe('1 out of 5');
  });

  describe('read-only', () => {
    beforeEach(async () => {
      fixture.componentRef.setInput('readonly', true);
      fixture.componentRef.setInput('value', 4);
      await fixture.whenStable();
    });

    it('still shows the rating', () => {
      expect(filled()).toBe(4);
    });

    it('rounds a fractional average instead of flooring it', async () => {
      fixture.componentRef.setInput('value', 3.67);
      await fixture.whenStable();

      // star <= value() filled three, which reads as "barely three" beside a label saying
      // 3.67. The label keeps the exact number; only the drawing rounds.
      expect(filled()).toBe(4);
    });

    it('exposes no control a reader could try to operate', () => {
      expect(buttons()).toHaveLength(0);
      expect(fixture.nativeElement.querySelector('[role=radiogroup]')).toBeNull();
    });

    it('announces the rating in words rather than five bare stars', () => {
      const display = fixture.nativeElement.querySelector('.star-rating__display');

      expect(display.getAttribute('aria-label')).toBe('Rating: 4 out of 5');
    });
  });
});
