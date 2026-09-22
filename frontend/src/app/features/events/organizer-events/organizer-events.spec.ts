import { provideHttpClient } from '@angular/common/http';
import {
  HttpTestingController,
  provideHttpClientTesting,
} from '@angular/common/http/testing';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';
import { afterEach, beforeEach, describe, expect, it } from 'vitest';
import { environment } from '../../../../environments/environment';
import { fieldSelectOptionLabels } from '../../../core/forms/field-select/field-select.spec-helper';
import { TranslationService } from '../../../core/i18n/translation.service';
import { EventListItem, EventStatus } from '../events.models';
import { OrganizerEvents } from './organizer-events';

/**
 * The grid draws a button for every move the lifecycle allows and none for the moves it
 * does not. That table is enforced by the API; drawing a button it would refuse is a 409
 * the organizer did nothing to deserve, so this is what keeps the two in step.
 */
describe('OrganizerEvents', () => {
  const base = `${environment.apiBaseUrl}/api/events`;

  let fixture: ComponentFixture<OrganizerEvents>;
  let http: HttpTestingController;

  beforeEach(async () => {
    await TestBed.configureTestingModule({
      imports: [OrganizerEvents],
      providers: [provideHttpClient(), provideHttpClientTesting(), provideRouter([])],
    }).compileComponents();

    fixture = TestBed.createComponent(OrganizerEvents);
    http = TestBed.inject(HttpTestingController);
  });

  afterEach(() => {
    http.verify();
    // The language is persisted, so a test that changes it would otherwise decide what the
    // next one sees.
    TestBed.inject(TranslationService).setLanguage('en');
  });

  /** Answers the load the component fires on creation, then renders. */
  function load(...statuses: EventStatus[]): void {
    fixture.detectChanges();

    http.expectOne((r) => r.url === `${base}/mine`).flush({
      items: statuses.map((status, index) => row(status, index)),
      page: 1,
      pageSize: 12,
      totalCount: statuses.length,
      totalPages: 1,
      hasPrevious: false,
      hasNext: false,
    });

    fixture.detectChanges();
  }

  function buttonLabels(): string[] {
    return Array.from(
      fixture.nativeElement.querySelectorAll('.mine__actions button') as NodeListOf<HTMLElement>,
    ).map((button) => button.textContent?.trim() ?? '');
  }

  function clickLabel(label: string): void {
    const button = Array.from(
      fixture.nativeElement.querySelectorAll('button') as NodeListOf<HTMLButtonElement>,
    ).find((candidate) => candidate.textContent?.trim() === label);

    if (!button) {
      throw new Error(`No button labelled ${label}`);
    }

    button.click();
  }

  it('offers a draft the two moves it has', () => {
    load('Draft');

    expect(buttonLabels()).toEqual(['Submit for approval', 'Cancel']);
  });

  it('offers a published event its three', () => {
    load('Published');

    expect(buttonLabels()).toEqual(['Close registration', 'Mark completed', 'Cancel']);
  });

  it.each(['Completed', 'Cancelled'] as EventStatus[])(
    'offers %s nothing at all',
    (status) => {
      // Terminal. Any button here would earn a 409 and nothing else.
      load(status);

      expect(buttonLabels()).toEqual([]);
    },
  );

  it.each(['Completed', 'Cancelled'] as EventStatus[])('does not offer to edit %s', (status) => {
    load(status);

    const linkLabels = Array.from(
      fixture.nativeElement.querySelectorAll('.mine__actions a') as NodeListOf<HTMLElement>,
    ).map((link) => link.textContent?.trim());
    expect(linkLabels).not.toContain('Edit');
    // The dashboard stays reachable regardless of status - there is no rule against reading it.
    expect(linkLabels).toContain('Dashboard');
  });

  it('offers Cancelled as a status filter', () => {
    load('Published');

    const labels = fieldSelectOptionLabels(fixture.nativeElement, '#mine-status', () =>
      fixture.detectChanges(),
    );

    expect(labels).toContain('Cancelled');
  });

  it('asks before cancelling, and Go Back sends nothing', () => {
    load('Draft');

    clickLabel('Cancel');
    fixture.detectChanges();

    expect(text()).toContain('Are you sure?');
    expect(text()).toContain('Go Back');
    expect(text()).toContain('Cancel Event');
    http.expectNone(`${base}/event-0/cancel`);

    clickLabel('Go Back');
    fixture.detectChanges();

    expect(text()).not.toContain('Are you sure?');
    http.expectNone(`${base}/event-0/cancel`);
  });

  it('cancels only after Cancel Event is chosen', () => {
    load('Published');

    clickLabel('Cancel');
    fixture.detectChanges();
    clickLabel('Cancel Event');

    const request = http.expectOne(`${base}/event-0/cancel`);
    expect(request.request.method).toBe('POST');
    request.flush({});

    http.expectOne((r) => r.url === `${base}/mine`).flush(emptyPage());
    fixture.detectChanges();
  });

  it('offers to edit an event that is still open to it', () => {
    load('Published');

    const link = fixture.nativeElement.querySelector('.mine__actions a') as HTMLElement;
    expect(link.textContent?.trim()).toBe('Edit');
  });

  it('submits through the submit-for-approval route and reloads afterwards', () => {
    load('Draft');

    const submit = fixture.nativeElement.querySelector(
      '.mine__actions button',
    ) as HTMLButtonElement;
    submit.click();

    const request = http.expectOne(`${base}/event-0/submit-for-approval`);
    expect(request.request.method).toBe('POST');
    request.flush({});

    // The row has changed status, so the grid asks for the list again rather than guessing.
    http.expectOne((r) => r.url === `${base}/mine`).flush(emptyPage());
    fixture.detectChanges();
  });

  it('shows the message the API wrote rather than one of its own', () => {
    // "Main Auditorium is already taken by 'Jazz Night'" is worth more to an organizer than
    // any wording this screen could invent.
    load('Draft');

    (fixture.nativeElement.querySelector('.mine__actions button') as HTMLButtonElement).click();

    http.expectOne(`${base}/event-0/submit-for-approval`).flush(
      { detail: "Main Auditorium is already taken by 'Jazz Night' from A to B." },
      { status: 409, statusText: 'Conflict' },
    );

    fixture.detectChanges();

    const note = fixture.nativeElement.querySelector('.note--error') as HTMLElement;
    expect(note.textContent).toContain('Jazz Night');
  });

  it('says so when there is nothing to show yet', () => {
    load();

    const note = fixture.nativeElement.querySelector('.note') as HTMLElement;
    expect(note.textContent).toContain('not created an event yet');
  });


  it('shows what the organizer set the ticket price to', () => {
    // The grid is where an organizer checks their own event reads correctly, so the price
    // they typed into the form has to be visible back to them here.
    loadPriced(250);

    expect(text()).toContain('250.00 ₺');
  });

  it('says free on the grid rather than a formatted zero', () => {
    loadPriced(0);

    expect(text()).toContain('Free');
    expect(text()).not.toContain('₺');
  });

  it('gives the organizer the same answer a participant gets', async () => {
    // The organizer grid, the participant card and the detail share one helper. An organizer
    // reading a different number from the one on sale is the failure this prevents.
    loadPriced(1234.5);

    await TestBed.inject(TranslationService).setLanguage('tr');
    fixture.detectChanges();

    expect(text()).toContain('1.234,50 ₺');
  });

  // jsdom has no layout, and it does not resolve Angular's scoped selectors either, so no spec
  // can show the button stays on the page - that was measured in a browser. This pins the rule.
  it('lets the new-event button wrap under the heading instead of running off a phone', () => {
    load('Draft');

    expect(componentRule('.mine__head')).toMatch(/flex-wrap:\s*wrap/);
  });

  /** The declarations emitted for one selector of this component's own stylesheet. */
  function componentRule(selector: string): string {
    const css = Array.from(document.head.querySelectorAll('style'), (style) => style.textContent ?? '').join('\n');
    const escaped = selector.replace(/[.*+?^${}()|[\]\\]/g, '\\$&');
    return css.match(new RegExp(`${escaped}\\[_ngcontent-[^\\]]+\\]\\s*\\{([^}]*)\\}`))?.[1] ?? '';
  }

  /** One published row at a given price, then rendered. */
  function loadPriced(price: number): void {
    fixture.detectChanges();

    http.expectOne((r) => r.url === `${base}/mine`).flush({
      items: [{ ...row('Published', 0), price }],
      page: 1,
      pageSize: 12,
      totalCount: 1,
      totalPages: 1,
      hasPrevious: false,
      hasNext: false,
    });

    fixture.detectChanges();
  }

  function text(): string {
    return (fixture.nativeElement as HTMLElement).textContent ?? '';
  }

  function row(status: EventStatus, index: number): EventListItem {
    return {
      id: `event-${index}`,
      title: `Event ${index}`,
      categoryId: 'category-1',
      categoryName: 'Software',
      categorySlug: null,
      venueId: 'venue-1',
      venueName: 'Main Auditorium',
      startDate: '2026-10-15T10:00:00Z',
      endDate: '2026-10-15T14:00:00Z',
      registrationStartDate: '2026-09-15T00:00:00Z',
      registrationEndDate: '2026-10-15T10:00:00Z',
      capacity: 100,
      price: 0,
      status,
      rejectionReason: null,
      coverImageUrl: 'https://cdn.example.com/events/cover.jpg',
      posterImageUrl: 'https://cdn.example.com/events/poster.jpg',
    };
  }

  function emptyPage() {
    return {
      items: [],
      page: 1,
      pageSize: 12,
      totalCount: 0,
      totalPages: 0,
      hasPrevious: false,
      hasNext: false,
    };
  }
});
