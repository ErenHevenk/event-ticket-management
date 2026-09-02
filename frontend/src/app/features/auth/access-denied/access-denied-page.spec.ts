import { provideZonelessChangeDetection } from '@angular/core';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';
import { beforeEach, describe, expect, it } from 'vitest';
import { AccessDeniedPage } from './access-denied-page';

describe('AccessDeniedPage', () => {
  let fixture: ComponentFixture<AccessDeniedPage>;

  beforeEach(async () => {
    TestBed.configureTestingModule({
      providers: [provideZonelessChangeDetection(), provideRouter([])],
    });

    fixture = TestBed.createComponent(AccessDeniedPage);
    await fixture.whenStable();
  });

  it('says access was denied and offers a way back', () => {
    const element: HTMLElement = fixture.nativeElement;

    expect(element.textContent).toContain('Erişim engellendi');

    const link = element.querySelector('a[href="/profile"]');
    expect(link).not.toBeNull();
  });
});
