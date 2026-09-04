import { provideHttpClient } from '@angular/common/http';
import {
  HttpTestingController,
  provideHttpClientTesting,
} from '@angular/common/http/testing';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { By } from '@angular/platform-browser';
import { Router, provideRouter } from '@angular/router';
import { afterEach, beforeEach, describe, expect, it } from 'vitest';
import { environment } from '../../../../environments/environment';
import { AiDescriptionAssistant } from '../../ai/ai-description-assistant/ai-description-assistant';
import { EventForm } from './event-form';

/**
 * What the form hands the description assistant, and what it does with a draft that comes
 * back.
 *
 * The assistant sends the named fields it is given and builds no prompt of its own
 * (ADR-0009), so what the form passes is the whole of the input. A category id where a
 * category name belongs would mean nothing to a model, and nothing would report it.
 *
 * Everything here is driven through the DOM rather than through the form object, for the
 * reason `docs/TEAM_SYNC.md` gives: the question is what the screen actually does.
 */
describe('EventForm and the description assistant', () => {
  const api = environment.apiBaseUrl;

  let fixture: ComponentFixture<EventForm>;
  let http: HttpTestingController;

  beforeEach(async () => {
    await TestBed.configureTestingModule({
      imports: [EventForm],
      providers: [
        provideHttpClient(),
        provideHttpClientTesting(),
        // A saved event navigates to its detail page. Without somewhere for that to land,
        // the navigation rejects and vitest reports an unhandled error beside a green suite.
        provideRouter([
          { path: 'events/:id', children: [] },
          { path: 'organizer/events', children: [] },
        ]),
      ],
    }).compileComponents();

    fixture = TestBed.createComponent(EventForm);
    http = TestBed.inject(HttpTestingController);

    fixture.detectChanges();

    http.expectOne((r) => r.url === `${api}/api/venues`).flush({
      items: [{ id: 'venue-1', name: 'Main Auditorium', address: 'Teknopark', capacity: 250 }],
      page: 1,
      pageSize: 100,
      totalCount: 1,
      totalPages: 1,
      hasPrevious: false,
      hasNext: false,
    });

    http.expectOne((r) => r.url === `${api}/api/categories`).flush([
      { id: 'category-1', name: 'Software' },
      { id: 'category-2', name: 'Music' },
    ]);

    fixture.detectChanges();
  });

  afterEach(() => http.verify());

  /** The assistant instance the form is hosting. */
  function assistant(): AiDescriptionAssistant {
    return fixture.debugElement.query(By.directive(AiDescriptionAssistant))
      .componentInstance as AiDescriptionAssistant;
  }

  function element<T extends HTMLElement>(selector: string): T {
    return (fixture.nativeElement as HTMLElement).querySelector<T>(selector)!;
  }

  function type(selector: string, value: string): void {
    const field = element<HTMLInputElement | HTMLTextAreaElement>(selector);
    field.value = value;
    field.dispatchEvent(new Event('input'));
    fixture.detectChanges();
  }

  function choose(selector: string, value: string): void {
    const field = element<HTMLSelectElement>(selector);
    field.value = value;
    field.dispatchEvent(new Event('change'));
    fixture.detectChanges();
  }

  it('is on the form at all', () => {
    expect(element('app-ai-description-assistant')).not.toBeNull();
    expect(element('input#targetAudience')).not.toBeNull();
    expect(element('input#notes')).not.toBeNull();
  });

  it('passes the category name, not the id', () => {
    choose('select#categoryId', 'category-2');

    expect(assistant().category()).toBe('Music');
  });

  it('passes nothing for a category that has not been chosen', () => {
    expect(assistant().category()).toBe('');
  });

  it('works out the duration from the two dates', () => {
    type('input#startDate', '2026-10-15T10:00');
    type('input#endDate', '2026-10-15T14:00');

    expect(assistant().durationHours()).toBe(4);
  });

  it('passes no duration while a date is missing', () => {
    type('input#startDate', '2026-10-15T10:00');

    expect(assistant().durationHours()).toBeNull();
  });

  it('passes no duration for a range that ends before it starts', () => {
    type('input#startDate', '2026-10-15T14:00');
    type('input#endDate', '2026-10-15T10:00');

    expect(assistant().durationHours()).toBeNull();
  });

  it('passes the title, the audience and the notes as typed', () => {
    type('input#title', 'Istanbul Angular Summit');
    type('input#targetAudience', 'Junior developers');
    type('input#notes', 'Hands-on, bring a laptop');

    expect(assistant().title()).toBe('Istanbul Angular Summit');
    expect(assistant().targetAudience()).toBe('Junior developers');
    expect(assistant().notes()).toBe('Hands-on, bring a laptop');
  });

  it('puts an accepted draft into the description and saves nothing on its own', () => {
    // Nothing generated is published by itself. Accepting fills the control the organizer
    // can then edit; saving stays a separate, deliberate action. That no request went out
    // is enforced by http.verify() in afterEach.
    assistant().descriptionAccepted.emit('A day of talks about signals.');
    fixture.detectChanges();

    expect(element<HTMLTextAreaElement>('textarea#description').value).toBe(
      'A day of talks about signals.',
    );
  });

  it('does not send the audience or the notes to the API', () => {
    // They exist to ask for a description; they are not event fields. If they ever reached
    // the request, the API would reject the body, which is a confusing way to find out.
    type('input#title', 'Istanbul Angular Summit');
    choose('select#categoryId', 'category-1');
    choose('select#venueId', 'venue-1');
    type('input#startDate', '2026-10-15T10:00');
    type('input#endDate', '2026-10-15T14:00');
    type('input#registrationStartDate', '2026-09-15T00:00');
    type('input#registrationEndDate', '2026-10-15T10:00');
    type('input#capacity', '100');
    type('input#targetAudience', 'Junior developers');
    type('input#notes', 'Hands-on, bring a laptop');

    element<HTMLButtonElement>('button[type="submit"]').click();

    const request = http.expectOne((r) => r.method === 'POST' && r.url === `${api}/api/events`);
    const body = request.request.body as Record<string, unknown>;

    expect(Object.keys(body)).not.toContain('targetAudience');
    expect(Object.keys(body)).not.toContain('notes');
    expect(body['title']).toBe('Istanbul Angular Summit');

    request.flush({ id: 'event-1' });
  });

  /**
   * Where each save leaves the organizer. The two differ on purpose, so both are pinned:
   * a draft is still theirs to work on and its detail page is where Edit lives, while a
   * submission is the moment it stops being theirs - it is waiting on an Admin, invisible
   * to participants, and its own page offers no move they are allowed to make.
   */
  describe('where a save lands', () => {
    function fillTheForm(): void {
      type('input#title', 'Istanbul Angular Summit');
      choose('select#categoryId', 'category-1');
      choose('select#venueId', 'venue-1');
      type('input#startDate', '2026-10-15T10:00');
      type('input#endDate', '2026-10-15T14:00');
      type('input#registrationStartDate', '2026-09-15T00:00');
      type('input#registrationEndDate', '2026-10-15T10:00');
      type('input#capacity', '100');
    }

    function button(label: RegExp): HTMLButtonElement {
      return [...(fixture.nativeElement as HTMLElement).querySelectorAll('button')].find(
        (candidate) => label.test(candidate.textContent ?? ''),
      ) as HTMLButtonElement;
    }

    it('sends a submission back to the organizer list, not to the event page', async () => {
      fillTheForm();

      button(/submit for approval/i).click();

      http
        .expectOne((r) => r.method === 'POST' && r.url === `${api}/api/events`)
        .flush({ id: 'event-1', status: 'Draft' });

      http
        .expectOne(
          (r) =>
            r.method === 'POST' && r.url === `${api}/api/events/event-1/submit-for-approval`,
        )
        .flush({ id: 'event-1', status: 'PendingApproval' });

      await fixture.whenStable();

      expect(TestBed.inject(Router).url).toBe('/organizer/events');
    });

    it('still sends a saved draft to its own page, where Edit is', async () => {
      fillTheForm();

      button(/save as draft/i).click();

      http
        .expectOne((r) => r.method === 'POST' && r.url === `${api}/api/events`)
        .flush({ id: 'event-1', status: 'Draft' });

      await fixture.whenStable();

      expect(TestBed.inject(Router).url).toBe('/events/event-1');
    });
  });

  /**
   * Pressing Save on an incomplete form sends nothing. It always did; what it did not do was
   * say so, and the button stays enabled either way - so it looked exactly like a broken
   * button and was reported as one twice.
   *
   * The four date controls were the ones with nothing to show: title, category and venue all
   * had their error markup from the start, which is why the gap survived. That
   * `http.verify()` in `afterEach` passes is what proves nothing was sent.
   */
  describe('when a required field is missing', () => {
    function errors(): string[] {
      return [...(fixture.nativeElement as HTMLElement).querySelectorAll('.field__error')].map(
        (element) => element.textContent?.trim() ?? '',
      );
    }

    function saveAsDraft(): void {
      element<HTMLButtonElement>('button[type="submit"]').click();
      fixture.detectChanges();
    }

    it('names every date that is missing, not just the fields that always had errors', () => {
      type('input#title', 'Istanbul Angular Summit');
      choose('select#categoryId', 'category-1');
      choose('select#venueId', 'venue-1');

      saveAsDraft();

      // One per empty date control. Before this they were the only required fields on the
      // form that could be empty, touched and completely silent.
      expect(errors().filter((text) => text === 'A date is required.')).toHaveLength(4);
    });

    it('says so next to the button, since the fields can be off screen', () => {
      type('input#title', 'Istanbul Angular Summit');

      saveAsDraft();

      expect(errors()).toContain('Some fields above still need filling in.');
    });

    it('says nothing until Save has actually been pressed', () => {
      // form.touched goes true the moment somebody tabs out of the title, so hanging the
      // summary off it would nag before anybody had tried anything.
      type('input#title', 'Istanbul Angular Summit');

      expect(errors()).not.toContain('Some fields above still need filling in.');
    });

    it('clears the summary once the form is complete again', () => {
      type('input#title', 'Istanbul Angular Summit');
      saveAsDraft();
      expect(errors()).toContain('Some fields above still need filling in.');

      choose('select#categoryId', 'category-1');
      choose('select#venueId', 'venue-1');
      type('input#startDate', '2026-10-15T10:00');
      type('input#endDate', '2026-10-15T14:00');
      type('input#registrationStartDate', '2026-09-15T00:00');
      type('input#registrationEndDate', '2026-10-15T10:00');
      type('input#capacity', '100');

      expect(errors()).not.toContain('Some fields above still need filling in.');
    });
  });

  /**
   * The three schedule rules mirror `EventRules.HasCoherentSchedule`. They were the only
   * rules on this form that were not mirrored, so a save had to reach the API to discover
   * them - and the API answers in English on purpose, because ADR-0012 pins it to the
   * invariant culture. An organizer with the interface in Turkish got an English sentence
   * prefixed with a C# property name, which is what this stops.
   *
   * `http.verify()` in `afterEach` is what proves the request never went out.
   */
  describe('the schedule rules, mirrored so they never reach the API', () => {
    function errors(): string[] {
      return [...(fixture.nativeElement as HTMLElement).querySelectorAll('.field__error')].map(
        (element) => element.textContent?.trim() ?? '',
      );
    }

    function fillExcept(overrides: Record<string, string>): void {
      const dates: Record<string, string> = {
        startDate: '2026-10-15T10:00',
        endDate: '2026-10-15T14:00',
        registrationStartDate: '2026-09-15T00:00',
        registrationEndDate: '2026-10-15T10:00',
        ...overrides,
      };

      type('input#title', 'Istanbul Angular Summit');
      choose('select#categoryId', 'category-1');
      choose('select#venueId', 'venue-1');
      type('input#capacity', '100');
      for (const [control, value] of Object.entries(dates)) {
        type(`input#${control}`, value);
      }
    }

    it('refuses an event that ends before it starts', () => {
      fillExcept({ endDate: '2026-10-15T09:00' });

      expect(errors()).toContain('An event must end after it starts.');
    });

    it('refuses registration that closes before it opens', () => {
      fillExcept({ registrationStartDate: '2026-10-01T00:00', registrationEndDate: '2026-09-20T00:00' });

      expect(errors()).toContain('Registration must close after it opens.');
    });

    it('refuses registration that is still open once the event has started', () => {
      fillExcept({ registrationEndDate: '2026-10-15T12:00' });

      expect(errors()).toContain('Registration cannot stay open after the event has started.');
    });

    it('sends nothing while the schedule is incoherent', () => {
      fillExcept({ endDate: '2026-10-15T09:00' });

      element<HTMLButtonElement>('button[type="submit"]').click();
      fixture.detectChanges();

      // Nothing to expectOne - afterEach's http.verify() fails if anything was sent.
      expect(errors()).toContain('Some fields above still need filling in.');
    });

    it('says nothing while only one of the two dates is filled in', () => {
      // Half a comparison is an incomplete form, not an incoherent one, and the required
      // errors already cover it. Complaining here would mean shouting at somebody mid-type.
      type('input#startDate', '2026-10-15T10:00');

      expect(errors()).not.toContain('An event must end after it starts.');
    });

    it('lets a coherent schedule through', () => {
      fillExcept({});

      element<HTMLButtonElement>('button[type="submit"]').click();

      http
        .expectOne((r) => r.method === 'POST' && r.url === `${api}/api/events`)
        .flush({ id: 'event-1', status: 'Draft' });
    });
  });
});
