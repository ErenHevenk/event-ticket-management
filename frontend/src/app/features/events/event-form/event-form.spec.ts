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
import { LANGUAGES } from '../../../core/i18n/languages';
import { TRANSLATIONS } from '../../../core/i18n/translations';

/**
 * The form: what it hands the description assistant, and what it does when it is asked to
 * save something it cannot.
 *
 * What the form hands the assistant, and what it does with a draft that comes
 * back.
 *
 * The assistant sends the named fields it is given and builds no prompt of its own
 * (ADR-0009), so what the form passes is the whole of the input. A category id where a
 * category name belongs would mean nothing to a model, and nothing would report it.
 *
 * Everything here is driven through the DOM rather than through the form object, for the
 * reason `docs/TEAM_SYNC.md` gives: the question is what the screen actually does.
 */
describe('EventForm', () => {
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
    type('input#coverImageUrl', 'https://cdn.example.com/events/cover.jpg');
    type('input#posterImageUrl', 'https://cdn.example.com/events/poster.jpg');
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
   * Being refused, and being told so.
   *
   * The form used to take a press it could not act on and return in silence: nothing sent,
   * nothing said, the page unmoved (issue #82). Every test here is one of the three ways
   * that showed - no message, no marks, no cursor - so a return to silence fails loudly.
   */
  describe('when it cannot save what it has', () => {
    function fillEverything(): void {
      type('input#title', 'Istanbul Angular Summit');
      choose('select#categoryId', 'category-1');
      choose('select#venueId', 'venue-1');
      type('input#startDate', '2026-10-15T10:00');
      type('input#endDate', '2026-10-15T14:00');
      type('input#registrationStartDate', '2026-09-15T00:00');
      type('input#registrationEndDate', '2026-10-15T10:00');
      type('input#capacity', '100');
      type('input#coverImageUrl', 'https://cdn.example.com/events/cover.jpg');
      type('input#posterImageUrl', 'https://cdn.example.com/events/poster.jpg');
    }

    function save(): void {
      element<HTMLButtonElement>('button[type="submit"]').click();
      fixture.detectChanges();
    }

    function notes(): string[] {
      return Array.from(
        (fixture.nativeElement as HTMLElement).querySelectorAll('.note--error'),
      ).map((note) => note.textContent?.trim() ?? '');
    }

    it('says so, rather than sending nothing and standing still', () => {
      // That no request went out is enforced by http.verify() in afterEach: an empty form
      // has nothing the API would accept.
      save();

      expect(notes().join(' ')).toContain('Nothing was saved');
    });

    it('marks every field it is waiting for', () => {
      // The complaint that started this: aria-invalid was on nothing at all, so a screen
      // reader was told the form was fine while the organizer was stuck on it.
      save();

      const marked = Array.from(
        (fixture.nativeElement as HTMLElement).querySelectorAll('[aria-invalid="true"]'),
      ).map((field) => field.id);

      expect(marked).toEqual(
        expect.arrayContaining([
          'title',
          'categoryId',
          'venueId',
          'startDate',
          'endDate',
          'registrationStartDate',
          'registrationEndDate',
        ]),
      );
    });

    it('writes a message under each of the dates, which used to say nothing', () => {
      save();

      for (const id of ['startDate', 'endDate', 'registrationStartDate', 'registrationEndDate']) {
        const field = element(`input#${id}`).closest('.field')!;
        expect(field.querySelector('.field__error'), id).not.toBeNull();
      }
    });

    it('puts the cursor in the first field it is waiting for', () => {
      // A note at the top of a form this long says that something is wrong and not where.
      save();

      expect(document.activeElement?.id).toBe('title');
    });

    it('keeps the buttons pressable, because pressing is how you find out', () => {
      // Disabling them instead would be the other half of the same bug: a fresh form has
      // touched nothing, so nothing is marked, and a dead button explains none of it.
      expect(element<HTMLButtonElement>('button[type="submit"]').disabled).toBe(false);
    });

    it('refuses a capacity the room cannot hold, and puts the cursor on it', () => {
      // The number itself is valid, so the control never carries ng-invalid; only the venue
      // makes it wrong. It has to be found by the other route.
      fillEverything();
      type('input#capacity', '400');

      save();

      // The note at the top says a save was refused; which room and how many it holds is
      // said under the field itself, where the number that has to change is.
      expect(notes().join(' ')).toContain('Nothing was saved');
      expect(element('input#capacity').closest('.field')!.textContent).toContain(
        'Main Auditorium',
      );
      expect(document.activeElement?.id).toBe('capacity');
      expect(element('input#capacity').getAttribute('aria-invalid')).toBe('true');
    });

    it('saves once the form is filled in, and takes the message back down', () => {
      save();
      expect(notes().join(' ')).toContain('Nothing was saved');

      fillEverything();
      save();

      const request = http.expectOne((r) => r.method === 'POST' && r.url === `${api}/api/events`);
      request.flush({ id: 'event-1' });
      fixture.detectChanges();

      expect(notes().join(' ')).not.toContain('Nothing was saved');
    });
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
      type('input#coverImageUrl', 'https://cdn.example.com/events/cover.jpg');
      type('input#posterImageUrl', 'https://cdn.example.com/events/poster.jpg');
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
   * The three schedule rules, mirrored from `EventRules.HasCoherentSchedule`.
   *
   * They were the last rules on this form a save had to reach the API to discover, and the
   * API answers in English on purpose - ADR-0012 pins it to the invariant culture. So an
   * organizer with the interface in Turkish was shown the server's own sentence with a C#
   * property name in front of it. These check the same thing here instead.
   *
   * Each lives on the group rather than on a control, because each compares two dates. That
   * is the same shape as capacity against the venue, and it has the same consequence: no
   * control is ever `ng-invalid` for them, so `isBad()` cannot see them and the focus move
   * needs its own fallback.
   */
  describe('the schedule rules', () => {
    function fillWith(overrides: Record<string, string>): void {
      const values: Record<string, string> = {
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
      type('input#coverImageUrl', 'https://cdn.example.com/events/cover.jpg');
      type('input#posterImageUrl', 'https://cdn.example.com/events/poster.jpg');
      for (const [control, value] of Object.entries(values)) {
        type(`input#${control}`, value);
      }
    }

    function errors(): string[] {
      return Array.from(
        (fixture.nativeElement as HTMLElement).querySelectorAll('.field__error'),
      ).map((error) => error.textContent?.trim() ?? '');
    }

    it('refuses an event that ends before it starts', () => {
      fillWith({ endDate: '2026-10-15T09:00' });

      expect(errors()).toContain('An event must end after it starts.');
    });

    it('refuses registration that closes before it opens', () => {
      fillWith({
        registrationStartDate: '2026-10-01T00:00',
        registrationEndDate: '2026-09-20T00:00',
      });

      expect(errors()).toContain('Registration must close after it opens.');
    });

    /**
     * The boundaries, because the API draws them and a mirror that rounds them differently
     * is worse than no mirror: the form would wave through exactly what the server refuses.
     *
     * Two of the three are strict - `GreaterThan` - and the last is not. Without these,
     * relaxing `<=` to `<` in the validator passes the whole suite, which is how the first
     * version of this got written.
     */
    it('refuses an event that ends at the very instant it starts', () => {
      fillWith({ startDate: '2026-10-15T10:00', endDate: '2026-10-15T10:00' });

      expect(errors()).toContain('An event must end after it starts.');
    });

    it('refuses registration that closes at the very instant it opens', () => {
      fillWith({
        registrationStartDate: '2026-10-01T09:00',
        registrationEndDate: '2026-10-01T09:00',
      });

      expect(errors()).toContain('Registration must close after it opens.');
    });

    it('allows registration that closes exactly as the event starts', () => {
      // LessThanOrEqualTo on the API side: closing on the hour the doors open is fine.
      fillWith({ startDate: '2026-10-15T10:00', registrationEndDate: '2026-10-15T10:00' });

      expect(errors()).not.toContain(
        'Registration cannot stay open after the event has started.',
      );
    });

    it('refuses registration still open once the event has started', () => {
      fillWith({ registrationEndDate: '2026-10-15T12:00' });

      expect(errors()).toContain('Registration cannot stay open after the event has started.');
    });

    it('marks the date the organizer has to change, since no control is ng-invalid', () => {
      fillWith({ endDate: '2026-10-15T09:00' });

      expect(element('input#endDate').getAttribute('aria-invalid')).toBe('true');
    });

    it('puts the cursor on it too, which the ng-invalid selector alone cannot do', () => {
      fillWith({ registrationEndDate: '2026-10-15T12:00' });

      element<HTMLButtonElement>('button[type="submit"]').click();
      fixture.detectChanges();

      expect(document.activeElement?.id).toBe('registrationEndDate');
    });

    it('sends nothing while the schedule is incoherent', () => {
      // http.verify() in afterEach is what proves it: nothing to flush means nothing went.
      fillWith({ endDate: '2026-10-15T09:00' });

      element<HTMLButtonElement>('button[type="submit"]').click();
      fixture.detectChanges();

      expect(errors()).toContain('An event must end after it starts.');
    });

    it('says nothing while only one date of a pair is filled in', () => {
      // Half a comparison is an incomplete form, not an incoherent one. requiredError
      // already covers that, and complaining here would mean arguing with somebody
      // halfway through typing.
      type('input#startDate', '2026-10-15T10:00');

      expect(errors()).not.toContain('An event must end after it starts.');
    });

    it('lets a coherent schedule through', () => {
      fillWith({});

      element<HTMLButtonElement>('button[type="submit"]').click();

      http
        .expectOne((r) => r.method === 'POST' && r.url === `${api}/api/events`)
        .flush({ id: 'event-1', status: 'Draft' });
    });
  });

  describe('the attendee details the organizer ticks', () => {
    function box(field: string): HTMLInputElement {
      return element<HTMLInputElement>(`input[data-field="${field}"]`);
    }

    function tick(field: string): void {
      const checkbox = box(field);
      checkbox.click();
      fixture.detectChanges();
    }

    function fillTheForm(): void {
      type('input#title', 'Istanbul Angular Summit');
      choose('select#categoryId', 'category-1');
      choose('select#venueId', 'venue-1');
      type('input#startDate', '2026-10-15T10:00');
      type('input#endDate', '2026-10-15T14:00');
      type('input#registrationStartDate', '2026-09-15T00:00');
      type('input#registrationEndDate', '2026-10-15T10:00');
      type('input#capacity', '100');
      type('input#coverImageUrl', 'https://cdn.example.com/events/cover.jpg');
      type('input#posterImageUrl', 'https://cdn.example.com/events/poster.jpg');
    }

    function saveAsDraft(): void {
      [...(fixture.nativeElement as HTMLElement).querySelectorAll('button')]
        .find((candidate) => /save as draft/i.test(candidate.textContent ?? ''))!
        .click();
    }

    it('offers the whole vocabulary, and only that', () => {
      const offered = [
        ...(fixture.nativeElement as HTMLElement).querySelectorAll<HTMLInputElement>(
          'input[data-field]',
        ),
      ].map((checkbox) => checkbox.dataset['field']);

      expect(offered).toEqual([
        'FirstName',
        'Surname',
        'DateOfBirth',
        'Gender',
        'Nationality',
        'IdNumber',
      ]);
    });

    it('shows the two names ticked and not tickable', () => {
      for (const name of ['FirstName', 'Surname']) {
        expect(box(name).checked, name).toBe(true);
        expect(box(name).disabled, name).toBe(true);
      }
    });

    it('leaves the other four unticked and tickable on a new event', () => {
      for (const field of ['DateOfBirth', 'Gender', 'Nationality', 'IdNumber']) {
        expect(box(field).checked, field).toBe(false);
        expect(box(field).disabled, field).toBe(false);
      }
    });

    it('sends the two names even though nobody ticked them', () => {
      fillTheForm();
      saveAsDraft();

      const request = http.expectOne(
        (r) => r.method === 'POST' && r.url === `${api}/api/events`,
      );

      expect(request.request.body.requiredAttendeeFields).toEqual(['FirstName', 'Surname']);

      request.flush({ id: 'event-1', status: 'Draft' });
    });

    it('sends what was ticked, in vocabulary order rather than click order', () => {
      fillTheForm();
      tick('IdNumber');
      tick('Gender');

      saveAsDraft();

      const request = http.expectOne(
        (r) => r.method === 'POST' && r.url === `${api}/api/events`,
      );

      expect(request.request.body.requiredAttendeeFields).toEqual([
        'FirstName',
        'Surname',
        'Gender',
        'IdNumber',
      ]);

      request.flush({ id: 'event-1', status: 'Draft' });
    });

    it('unticking takes a field back off the request', () => {
      fillTheForm();
      tick('Gender');
      tick('Gender');

      saveAsDraft();

      const request = http.expectOne(
        (r) => r.method === 'POST' && r.url === `${api}/api/events`,
      );

      expect(request.request.body.requiredAttendeeFields).not.toContain('Gender');

      request.flush({ id: 'event-1', status: 'Draft' });
    });

    it('marks the ID number out from the other five', () => {
      // Ticking it is the only thing that asks anyone for a TC or passport number, so the
      // row that does it should not look like the row that asks for a first name.
      const row = box('IdNumber').closest('.details__item');
      const other = box('Gender').closest('.details__item');

      expect(row?.classList.contains('details__item--sensitive')).toBe(true);
      expect(other?.classList.contains('details__item--sensitive')).toBe(false);
    });
  });

  describe('the attendee details of an event being edited', () => {
    function box(field: string): HTMLInputElement {
      return element<HTMLInputElement>(`input[data-field="${field}"]`);
    }

    /** Loads an event into the form, the way the edit page does. */
    function load(status: string, requiredAttendeeFields: string[]): void {
      fixture.componentRef.setInput('eventId', 'event-1');
      fixture.detectChanges();

      http.expectOne(`${api}/api/events/event-1`).flush({
        id: 'event-1',
        title: 'Istanbul Angular Summit',
        description: 'A day of talks.',
        coverImageUrl: 'https://cdn.example.com/events/cover.jpg',
        posterImageUrl: 'https://cdn.example.com/events/poster.jpg',
        organizerId: 'user-1',
        organizerName: 'Olivia Organizer',
        categoryId: 'category-1',
        categoryName: 'Software',
        venueId: 'venue-1',
        venueName: 'Main Auditorium',
        venueAddress: 'Teknopark',
        venueCapacity: 250,
        startDate: '2026-10-15T10:00:00Z',
        endDate: '2026-10-15T14:00:00Z',
        registrationStartDate: '2026-09-15T00:00:00Z',
        registrationEndDate: '2026-10-15T10:00:00Z',
        capacity: 100,
        price: 0,
        status,
        rejectionReason: null,
        requiredAttendeeFields,
        createdDate: '2026-09-01T00:00:00Z',
      });

      fixture.detectChanges();
    }

    it('ticks what the event actually asks for, not the defaults', () => {
      load('Draft', ['FirstName', 'Surname', 'Nationality']);

      expect(box('Nationality').checked).toBe(true);
      expect(box('Gender').checked).toBe(false);
      expect(box('IdNumber').checked).toBe(false);
    });

    it('leaves them tickable while the event is still a draft', () => {
      load('Draft', ['FirstName', 'Surname']);

      expect(box('Gender').disabled).toBe(false);
      expect(element('.note--info')).toBeNull();
    });

    it('locks them once the event has left the draft, and says why', () => {
      // ADR-0207: the set is fixed at submission, so offering a change here would offer a
      // 409. Unlike the save buttons there is nothing to find out by pressing.
      load('Published', ['FirstName', 'Surname', 'Gender']);

      for (const field of ['DateOfBirth', 'Gender', 'Nationality', 'IdNumber']) {
        expect(box(field).disabled, field).toBe(true);
      }

      expect(element('.note--info').textContent).toMatch(/fixed when the event was submitted/i);
    });

    it('still shows what a locked event collects', () => {
      // Locked is not hidden: "what does this event ask for" is the question the organizer
      // opened the form to answer.
      load('Published', ['FirstName', 'Surname', 'Gender']);

      expect(box('Gender').checked).toBe(true);
      expect(box('Nationality').checked).toBe(false);
    });

    it('sends the unchanged set back on a save, so the API does not read a rename as a change', () => {
      // The whole form is posted on every save. If the locked fields were dropped from the
      // request the API would see the set change and answer 409 on a rename.
      load('Published', ['FirstName', 'Surname', 'Gender']);

      element<HTMLInputElement>('input#title').value = 'Renamed Summit';
      element<HTMLInputElement>('input#title').dispatchEvent(new Event('input'));
      fixture.detectChanges();

      [...(fixture.nativeElement as HTMLElement).querySelectorAll('button')]
        .find((candidate) => /save/i.test(candidate.textContent ?? ''))!
        .click();

      const request = http.expectOne(
        (r) => r.method === 'PUT' && r.url === `${api}/api/events/event-1`,
      );

      expect(request.request.body.requiredAttendeeFields).toEqual([
        'FirstName',
        'Surname',
        'Gender',
      ]);

      request.flush({ id: 'event-1', status: 'Published' });
    });

    it('ticks the two names even if the response leaves them out', () => {
      // They are always collected, so a payload without them is malformed rather than a
      // legal state. Showing them unticked would show something the organizer cannot fix.
      load('Draft', ['Gender']);

      expect(box('FirstName').checked).toBe(true);
      expect(box('Surname').checked).toBe(true);
    });
  });

  describe('the ticket price', () => {
    function fillTheForm(): void {
      type('input#title', 'Istanbul Angular Summit');
      choose('select#categoryId', 'category-1');
      choose('select#venueId', 'venue-1');
      type('input#startDate', '2026-10-15T10:00');
      type('input#endDate', '2026-10-15T14:00');
      type('input#registrationStartDate', '2026-09-15T00:00');
      type('input#registrationEndDate', '2026-10-15T10:00');
      type('input#capacity', '100');
      type('input#coverImageUrl', 'https://cdn.example.com/events/cover.jpg');
      type('input#posterImageUrl', 'https://cdn.example.com/events/poster.jpg');
    }

    function saveAsDraft(): void {
      [...(fixture.nativeElement as HTMLElement).querySelectorAll('button')]
        .find((candidate) => /save as draft/i.test(candidate.textContent ?? ''))!
        .click();

      // A refused press marks the controls and draws their messages; without this the DOM
      // still shows the form as it was before the button was touched.
      fixture.detectChanges();
    }

    it('starts free, and says so rather than leaving the box blank', () => {
      // Zero is the default because it is what every event was before ADR-0020, and an empty
      // box would be a price nobody has decided rather than a free event.
      expect(element<HTMLInputElement>('input#price').value).toBe('0');
      expect((fixture.nativeElement as HTMLElement).textContent).toMatch(/free/i);
    });

    it('sends zero for a free event rather than omitting it', () => {
      fillTheForm();
      saveAsDraft();

      const request = http.expectOne(
        (r) => r.method === 'POST' && r.url === `${api}/api/events`,
      );

      expect(request.request.body.price).toBe(0);

      request.flush({ id: 'event-1', status: 'Draft' });
    });

    it('sends the price as a number, with its kurus intact', () => {
      // The column is numeric(10,2). A price that arrives as a string, or rounded, is the
      // start of a total Intern 4 cannot reconcile.
      fillTheForm();
      type('input#price', '249.50');

      saveAsDraft();

      const request = http.expectOne(
        (r) => r.method === 'POST' && r.url === `${api}/api/events`,
      );

      expect(request.request.body.price).toBe(249.5);
      expect(typeof request.request.body.price).toBe('number');

      request.flush({ id: 'event-1', status: 'Draft' });
    });

    it('stops a negative price before it reaches the API', () => {
      fillTheForm();
      type('input#price', '-5');

      saveAsDraft();

      http.expectNone((r) => r.method === 'POST' && r.url === `${api}/api/events`);
      expect(element('#price')?.getAttribute('aria-invalid')).toBe('true');
    });

    it('explains a priced event differently from a free one', () => {
      fillTheForm();
      type('input#price', '150');

      const text = (fixture.nativeElement as HTMLElement).textContent ?? '';

      expect(text).toContain('pay this before they get a ticket');
      expect(text).not.toMatch(/register without paying/i);
    });
  });
  /**
   * The two photographs (ADR-0212). Both required, and separately: an organizer told "an image
   * is required" on a form with two of them has to guess which one is missing.
   */
  describe('the two photographs', () => {
    const COVER = 'https://cdn.example.com/events/cover.jpg';
    const POSTER = 'https://cdn.example.com/events/poster.jpg';

    function fillTheForm(): void {
      type('input#title', 'Istanbul Angular Summit');
      choose('select#categoryId', 'category-1');
      choose('select#venueId', 'venue-1');
      type('input#startDate', '2026-10-15T10:00');
      type('input#endDate', '2026-10-15T14:00');
      type('input#registrationStartDate', '2026-09-15T00:00');
      type('input#registrationEndDate', '2026-10-15T10:00');
      type('input#capacity', '100');
      type('input#coverImageUrl', COVER);
      type('input#posterImageUrl', POSTER);
    }

    function saveAsDraft(): void {
      [...(fixture.nativeElement as HTMLElement).querySelectorAll('button')]
        .find((candidate) => /save as draft/i.test(candidate.textContent ?? ''))!
        .click();

      fixture.detectChanges();
    }

    function errors(): string[] {
      return Array.from(
        (fixture.nativeElement as HTMLElement).querySelectorAll('.field__error'),
      ).map((error) => error.textContent?.trim() ?? '');
    }

    it('offers a field for each, not one for both', () => {
      expect(element('input#coverImageUrl')).not.toBeNull();
      expect(element('input#posterImageUrl')).not.toBeNull();
      expect(element('input#imageUrl')).toBeNull();
    });

    it('sends both URLs, trimmed', () => {
      fillTheForm();
      type('input#coverImageUrl', `  ${COVER}  `);

      saveAsDraft();

      const request = http.expectOne((r) => r.method === 'POST' && r.url === `${api}/api/events`);
      const body = request.request.body as Record<string, unknown>;

      expect(body['coverImageUrl']).toBe(COVER);
      expect(body['posterImageUrl']).toBe(POSTER);

      request.flush({ id: 'event-1', status: 'Draft' });
    });

    it('will not save without a cover, and says which one is missing', () => {
      fillTheForm();
      type('input#coverImageUrl', '');

      saveAsDraft();

      http.expectNone((r) => r.method === 'POST' && r.url === `${api}/api/events`);
      expect(element('#coverImageUrl')?.getAttribute('aria-invalid')).toBe('true');
      expect(element('#posterImageUrl')?.getAttribute('aria-invalid')).toBeNull();
      expect(errors()).toContain('A cover photograph URL is required.');
      expect(errors()).not.toContain('A poster photograph URL is required.');
    });

    it('will not save without a poster either, and names that one instead', () => {
      fillTheForm();
      type('input#posterImageUrl', '');

      saveAsDraft();

      http.expectNone((r) => r.method === 'POST' && r.url === `${api}/api/events`);
      expect(element('#posterImageUrl')?.getAttribute('aria-invalid')).toBe('true');
      expect(element('#coverImageUrl')?.getAttribute('aria-invalid')).toBeNull();
      expect(errors()).toContain('A poster photograph URL is required.');
      expect(errors()).not.toContain('A cover photograph URL is required.');
    });

    /**
     * #88's ruling, which this form follows everywhere: the save buttons stay live on an
     * invalid form. Pressing one is how an organizer asks what is missing, and a dead button
     * answers nothing. The refusal is the marks and the messages, not a disabled control.
     */
    it('leaves the save buttons pressable while a photograph is missing', () => {
      fillTheForm();
      type('input#coverImageUrl', '');

      const buttons = [...(fixture.nativeElement as HTMLElement).querySelectorAll('button')]
        .filter((candidate) => /save|submit/i.test(candidate.textContent ?? ''));

      expect(buttons.length).toBeGreaterThan(0);
      expect(buttons.every((candidate) => !candidate.disabled)).toBe(true);
    });

    it('previews each photograph beside its own field once there is a URL', () => {
      expect(element('.photo-preview')).toBeNull();

      fillTheForm();

      expect(element<HTMLImageElement>('.photo-preview--cover .photo-preview__image').src).toBe(
        COVER,
      );
      expect(element<HTMLImageElement>('.photo-preview--poster .photo-preview__image').src).toBe(
        POSTER,
      );
    });

    it('says so when an address loads nothing, instead of a broken picture', () => {
      fillTheForm();

      element<HTMLImageElement>('.photo-preview--cover .photo-preview__image').dispatchEvent(
        new Event('error'),
      );
      fixture.detectChanges();

      const text = (fixture.nativeElement as HTMLElement).textContent ?? '';
      expect(text).toContain('This address did not load a picture.');

      // Only the one that failed: the other preview is untouched.
      expect(
        element<HTMLImageElement>('.photo-preview--poster .photo-preview__image'),
      ).not.toBeNull();
    });

    it('clears the failure when a different URL is typed', () => {
      fillTheForm();

      element<HTMLImageElement>('.photo-preview--cover .photo-preview__image').dispatchEvent(
        new Event('error'),
      );
      fixture.detectChanges();
      expect((fixture.nativeElement as HTMLElement).textContent).toContain(
        'This address did not load a picture.',
      );

      // Keyed on the URL rather than a flag, so a new address is not still called broken.
      type('input#coverImageUrl', 'https://cdn.example.com/events/another-cover.jpg');

      expect((fixture.nativeElement as HTMLElement).textContent).not.toContain(
        'This address did not load a picture.',
      );
    });

    /**
     * The trap #195 names: the browser's own validation and ours both speaking, in different
     * languages, about one mistake.
     *
     * `type="url"` is what puts the browser in the conversation - it gives the field a
     * `validity.typeMismatch` and a `validationMessage` written in the **browser's**
     * interface language, which this application neither wrote nor can translate. Measured in
     * a real browser: a Turkish-language page reported "Lütfen bir URL girin." from the
     * browser and nothing from us, because our validators only knew about empty and too long.
     *
     * So the input is plain text with `inputmode="url"`, and the rule is ours.
     */
    it('does not let the browser have an opinion about the value', () => {
      const cover = element<HTMLInputElement>('input#coverImageUrl');
      const poster = element<HTMLInputElement>('input#posterImageUrl');

      expect(cover.getAttribute('type')).toBe('text');
      expect(poster.getAttribute('type')).toBe('text');
      expect(cover.getAttribute('inputmode')).toBe('url');
      expect(poster.getAttribute('inputmode')).toBe('url');
    });

    it('refuses something that is not a web address, in our own words', () => {
      fillTheForm();
      type('input#coverImageUrl', 'not a url at all');

      saveAsDraft();

      http.expectNone((r) => r.method === 'POST' && r.url === `${api}/api/events`);
      expect(errors()).toContain(
        'Enter a web address that starts with http:// or https://.',
      );
    });

    it('refuses an address that is not http or https', () => {
      fillTheForm();
      type('input#posterImageUrl', 'javascript:alert(1)');

      saveAsDraft();

      http.expectNone((r) => r.method === 'POST' && r.url === `${api}/api/events`);
      expect(errors()).toContain(
        'Enter a web address that starts with http:// or https://.',
      );
    });

    /**
     * One message per mistake. An empty field is `required`'s to talk about; the shape rule
     * stays quiet, or the organizer gets told two things about one empty box.
     */
    it('shows one message for an empty field, not two', () => {
      fillTheForm();
      type('input#coverImageUrl', '');

      saveAsDraft();

      const shown = errors().filter((message) => /cover|web address/i.test(message));
      expect(shown).toEqual(['A cover photograph URL is required.']);
    });

    /**
     * One mistake, one message. Before this the pair said two things about a malformed value:
     * the shape rule's, and the preview's "did not load a picture" underneath it - true, and
     * useless, because of course it did not load. Found by looking at it, not by a spec.
     */
    it('does not also complain that a refused address failed to load', () => {
      fillTheForm();
      type('input#coverImageUrl', 'not a url at all');

      saveAsDraft();

      expect(element('.photo-preview--cover')).toBeNull();
      expect((fixture.nativeElement as HTMLElement).textContent).not.toContain(
        'This address did not load a picture.',
      );
      expect(errors()).toContain('Enter a web address that starts with http:// or https://.');
    });

    it('accepts a plain http address as well as https', () => {
      fillTheForm();
      type('input#coverImageUrl', 'http://cdn.example.com/events/cover.jpg');

      saveAsDraft();

      const request = http.expectOne((r) => r.method === 'POST' && r.url === `${api}/api/events`);
      expect((request.request.body as Record<string, unknown>)['coverImageUrl']).toBe(
        'http://cdn.example.com/events/cover.jpg',
      );

      request.flush({ id: 'event-1', status: 'Draft' });
    });

    /**
     * Not covered by `computed-label-keys.spec.ts`: that guard exists for vocabularies whose
     * keys are built by an expression, and keeps itself honest with `Record<Union, true>` -
     * there is no union here, just seven literal keys. `TRANSLATIONS` is typed
     * `Record<Language, Record<string, string>>`, so a language missing one of them compiles
     * and falls back to English, which is exactly how the picker's thirteen keys reached
     * develop without French.
     */
    it('has all seven keys in all six languages', () => {
      const keys = [
        'eventForm.coverImageUrl',
        'eventForm.coverImageUrlHint',
        'eventForm.coverImageUrlError',
        'eventForm.posterImageUrl',
        'eventForm.posterImageUrlHint',
        'eventForm.posterImageUrlError',
        'eventForm.imagePreviewFailed',
      ];

      for (const { code } of LANGUAGES) {
        for (const key of keys) {
          expect(TRANSLATIONS[code][key], `${code} is missing ${key}`).toBeTruthy();
        }
      }
    });

    it('leaves no language reading English for these fields', () => {
      const english = TRANSLATIONS.en;

      for (const { code } of LANGUAGES) {
        if (code === 'en') continue;

        expect(
          TRANSLATIONS[code]['eventForm.coverImageUrl'],
          `${code} repeats the English cover label`,
        ).not.toBe(english['eventForm.coverImageUrl']);
        expect(
          TRANSLATIONS[code]['eventForm.posterImageUrl'],
          `${code} repeats the English poster label`,
        ).not.toBe(english['eventForm.posterImageUrl']);
      }
    });
  });
});
