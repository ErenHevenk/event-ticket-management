import { provideZonelessChangeDetection } from '@angular/core';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';
import { beforeEach, describe, expect, it } from 'vitest';
import { NotFoundPage } from './not-found-page';

describe('NotFoundPage', () => {
  let fixture: ComponentFixture<NotFoundPage>;

  beforeEach(async () => {
    TestBed.configureTestingModule({
      providers: [provideZonelessChangeDetection(), provideRouter([])],
    });

    fixture = TestBed.createComponent(NotFoundPage);
    await fixture.whenStable();
  });

  it('says the page was not found and offers a way back', () => {
    const element: HTMLElement = fixture.nativeElement;

    expect(element.textContent).toContain('Page not found');
    expect(element.querySelector('a[href="/"]')).not.toBeNull();
  });
});
