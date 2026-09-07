import { provideHttpClient } from '@angular/common/http';
import {
  HttpTestingController,
  provideHttpClientTesting,
} from '@angular/common/http/testing';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';
import { afterEach, beforeEach, describe, expect, it } from 'vitest';
import { environment } from '../../../../environments/environment';
import { TranslationService } from '../../../core/i18n/translation.service';
import { EventDetail } from './event-detail';

/**
 * The public event page, and the thing this screen was missing: it had no spec at all.
 *
 * The interesting assertion is not that a label reads "Starts" - it is that **nothing on the
 * screen stays English when the language changes**. A hard-coded string looks perfectly
 * correct in English and is invisible to review; switching the language is the only thing
 * that shows it, because the untranslated half simply does not move.
 *
 * That is what this screen was until now: every label written straight into the template,
 * reading identically in all six languages.
 */
describe('EventDetail', () => {
  const base = `${environment.apiBaseUrl}/api/events`;

  let fixture: ComponentFixture<EventDetail>;
  let http: HttpTestingController;

  beforeEach(async () => {
    await TestBed.configureTestingModule({
      imports: [EventDetail],
      providers: [provideHttpClient(), provideHttpClientTesting(), provideRouter([])],
    }).compileComponents();

    fixture = TestBed.createComponent(EventDetail);
    http = TestBed.inject(HttpTestingController);

    // The language is persisted, so a test that changes it would otherwise decide what the
    // next one sees. Isolation is on now, but this file should not depend on that.
    TestBed.inject(TranslationService).setLanguage('en');
  });

  afterEach(() => {
    http.verify();
    TestBed.inject(TranslationService).setLanguage('en');
  });

  function load(overrides: Record<string, unknown> = {}): void {
    fixture.componentRef.setInput('id', 'event-1');
    fixture.detectChanges();

    http.expectOne(`${base}/event-1`).flush({
      id: 'event-1',
      title: 'Istanbul Angular Summit',
      description: 'A day of talks.',
      imageUrl: null,
      organizerId: 'user-1',
      organizerName: 'Olivia Organizer',
      categoryId: 'category-1',
      categoryName: 'Cinema',
      categorySlug: 'cinema',
      venueId: 'venue-1',
      venueName: 'Main Auditorium',
      venueAddress: 'Teknopark Istanbul',
      venueCapacity: 250,
      startDate: '2026-10-15T10:00:00Z',
      endDate: '2026-10-15T14:00:00Z',
      registrationStartDate: '2026-09-15T00:00:00Z',
      registrationEndDate: '2026-10-15T10:00:00Z',
      capacity: 100,
      status: 'Published',
      rejectionReason: null,
      requiredAttendeeFields: ['FirstName', 'Surname'],
      createdDate: '2026-09-01T00:00:00Z',
      ...overrides,
    });

    fixture.detectChanges();
  }

  function text(): string {
    return (fixture.nativeElement as HTMLElement).textContent ?? '';
  }

  it('shows the event, with its labels in English', () => {
    load();

    expect(text()).toContain('Istanbul Angular Summit');
    expect(text()).toContain('Starts');
    expect(text()).toContain('Venue');
    expect(text()).toContain('100 of 250 seats in the room');
  });

  it('names the category and the organizer together', () => {
    load();

    expect(text()).toContain('Cinema · organised by Olivia Organizer');
  });

  it('leaves no English label behind when the language changes', () => {
    // The guard this screen wanted. Each of these is a label that was written straight into
    // the template before, and each would survive the switch unchanged if it still were.
    load();

    TestBed.inject(TranslationService).setLanguage('tr');
    fixture.detectChanges();

    for (const english of [
      'All events',
      'Starts',
      'Ends',
      'Registration',
      'Venue',
      'Capacity',
      'organised by',
      'seats in the room',
    ]) {
      expect(text(), `"${english}" survived the switch to Turkish`).not.toContain(english);
    }

    expect(text()).toContain('Başlangıç');
    expect(text()).toContain('Salondaki 250 yerin 100 tanesi');
  });

  it('says the same thing for a draft as for an event that does not exist', () => {
    // The API answers 404 to both on purpose, so a status code cannot be used to discover
    // that a draft exists. The screen must not undo that by wording them differently.
    fixture.componentRef.setInput('id', 'event-1');
    fixture.detectChanges();

    http.expectOne(`${base}/event-1`).flush(null, { status: 404, statusText: 'Not Found' });
    fixture.detectChanges();

    expect(text()).toContain('does not exist, or it is still a draft');
  });

  it('reports a failure that is not a 404 differently', () => {
    fixture.componentRef.setInput('id', 'event-1');
    fixture.detectChanges();

    http.expectOne(`${base}/event-1`).flush(null, { status: 500, statusText: 'Server Error' });
    fixture.detectChanges();

    expect(text()).toContain('could not be loaded');
  });

  it('translates the category, so the detail agrees with the tile that led here', () => {
    // ADR-0208. The discovery panel says Sinema; without this the page it opens says Cinema,
    // which is the mixed-language outcome the decision exists to avoid, one click later.
    load();

    TestBed.inject(TranslationService).setLanguage('tr');
    fixture.detectChanges();

    expect(text()).toContain('Sinema');
    expect(text()).not.toContain('Cinema');
  });

  it('shows an Admin-added category exactly as it was typed', () => {
    // No slug means data somebody chose, in the language they chose it. Falling back to the
    // name is the correct behaviour here rather than a gap.
    load({ categoryName: 'Yoga on the roof', categorySlug: null });

    TestBed.inject(TranslationService).setLanguage('tr');
    fixture.detectChanges();

    expect(text()).toContain('Yoga on the roof');
  });
});
