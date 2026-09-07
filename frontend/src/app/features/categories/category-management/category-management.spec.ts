import { provideZonelessChangeDetection } from '@angular/core';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { afterEach, beforeEach, describe, expect, it } from 'vitest';
import { environment } from '../../../../environments/environment';
import { CategoryManagement } from './category-management';
import { Category } from '../categories.models';

describe('CategoryManagement', () => {
  const url = `${environment.apiBaseUrl}/api/categories`;

  // An Admin-added category: no slug, so it reads exactly as typed (ADR-0208).
  const SOFTWARE: Category = { id: 'c1', name: 'Software', slug: null };
  const MUSIC: Category = { id: 'c2', name: 'Music', slug: null };

  let fixture: ComponentFixture<CategoryManagement>;
  let http: HttpTestingController;

  const text = (): string => fixture.nativeElement.textContent ?? '';
  const nameField = (): HTMLInputElement => fixture.nativeElement.querySelector('#category-name');
  const submit = (): HTMLButtonElement =>
    fixture.nativeElement.querySelector('button[type="submit"]');
  const renameButtons = (): HTMLButtonElement[] =>
    Array.from(fixture.nativeElement.querySelectorAll('.categories__item button'));

  beforeEach(() => {
    TestBed.configureTestingModule({
      providers: [
        provideZonelessChangeDetection(),
        provideHttpClient(),
        provideHttpClientTesting(),
      ],
    });

    http = TestBed.inject(HttpTestingController);
  });

  afterEach(() => http.verify());

  async function load(categories: Category[] = [SOFTWARE, MUSIC]): Promise<void> {
    fixture = TestBed.createComponent(CategoryManagement);
    await fixture.whenStable();

    http.expectOne((r) => r.url === url && r.method === 'GET').flush(categories);
    await fixture.whenStable();
  }

  function type(value: string): void {
    const input = nameField();
    input.value = value;
    input.dispatchEvent(new Event('input'));
  }

  it('lists the categories it loads', async () => {
    await load();

    expect(text()).toContain('Software');
    expect(text()).toContain('Music');
  });

  it('posts a new category and reloads the list', async () => {
    await load();

    type('Theatre');
    await fixture.whenStable();

    submit().click();
    await fixture.whenStable();

    const request = http.expectOne((r) => r.url === url && r.method === 'POST');
    expect(request.request.body).toEqual({ name: 'Theatre' });

    request.flush({ id: 'c3', name: 'Theatre' });
    await fixture.whenStable();

    http.expectOne((r) => r.url === url && r.method === 'GET').flush([SOFTWARE, MUSIC]);
    await fixture.whenStable();
  });

  it('renames through PUT rather than creating a second category', async () => {
    await load();

    renameButtons()[0].click();
    await fixture.whenStable();

    expect(nameField().value).toBe('Software');

    type('Software & Data');
    await fixture.whenStable();

    submit().click();
    await fixture.whenStable();

    const request = http.expectOne((r) => r.url === `${url}/c1` && r.method === 'PUT');
    expect(request.request.body).toEqual({ name: 'Software & Data' });

    request.flush({ id: 'c1', name: 'Software & Data' });
    await fixture.whenStable();

    http.expectOne((r) => r.url === url && r.method === 'GET').flush([SOFTWARE]);
    await fixture.whenStable();
  });

  it('shows the refusal the API wrote rather than one of its own', async () => {
    // A duplicate name is the refusal an admin will actually hit, and the API names it.
    await load();

    type('Music');
    await fixture.whenStable();

    submit().click();
    await fixture.whenStable();

    http
      .expectOne((r) => r.method === 'POST')
      .flush({ detail: 'A category named Music already exists.' }, { status: 409, statusText: 'Conflict' });
    await fixture.whenStable();

    expect(text()).toContain('already exists');
  });
});
