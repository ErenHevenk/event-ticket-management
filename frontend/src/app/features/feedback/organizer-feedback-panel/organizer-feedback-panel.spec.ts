import { provideZonelessChangeDetection } from '@angular/core';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting, TestRequest } from '@angular/common/http/testing';
import { beforeEach, describe, expect, it } from 'vitest';
import { environment } from '../../../../environments/environment';
import { TranslationService } from '../../../core/i18n/translation.service';
import { OrganizerFeedbackPanel } from './organizer-feedback-panel';

const EVENT_A = '0199a1b2-c3d4-7e5f-8a9b-00000000000a';
const EVENT_B = '0199a1b2-c3d4-7e5f-8a9b-00000000000b';

function summaryOf(eventId: string, totalCount: number, averageRating: number) {
  return {
    eventId,
    totalCount,
    averageRating,
    ratingDistribution: { '1': 0, '2': 0, '3': 0, '4': 0, '5': totalCount },
  };
}

function pageOf(eventId: string, page: number, comments: string[], totalPages = 1) {
  return {
    items: comments.map((comment, index) => ({
      id: `${eventId}-${page}-${index}`,
      eventId,
      userId: '0199a1b2-c3d4-7e5f-8a9b-000000000001',
      userName: `Reviewer ${page}-${index}`,
      rating: 5,
      comment,
      createdDate: '2026-08-24T08:00:00+00:00',
    })),
    page,
    pageSize: 10,
    totalCount: comments.length,
    totalPages,
    hasPrevious: page > 1,
    hasNext: page < totalPages,
  };
}

describe('OrganizerFeedbackPanel', () => {
  let fixture: ComponentFixture<OrganizerFeedbackPanel>;
  let http: HttpTestingController;

  const text = () => (fixture.nativeElement as HTMLElement).textContent ?? '';
  const summaryUrl = (id: string) => `${environment.apiBaseUrl}/api/events/${id}/feedback/summary`;

  /** The rendered bar widths, top row (5 stars) first, straight off the elements. */
  const barWidths = (): string[] =>
    [...(fixture.nativeElement as HTMLElement).querySelectorAll<HTMLElement>('.distribution__bar')]
      .map((bar) => bar.style.width);

  /** The list request in flight, newest first when several are open at once. */
  const listRequests = (id: string): TestRequest[] =>
    http.match((request) => request.url === `${environment.apiBaseUrl}/api/events/${id}/feedback`);

  async function settle(): Promise<void> {
    await fixture.whenStable();
    fixture.detectChanges();
    await fixture.whenStable();
  }

  async function mount(eventId: string): Promise<void> {
    fixture = TestBed.createComponent(OrganizerFeedbackPanel);
    fixture.componentRef.setInput('eventId', eventId);
    await settle();
  }

  beforeEach(() => {
    TestBed.configureTestingModule({
      providers: [
        provideZonelessChangeDetection(),
        provideHttpClient(),
        provideHttpClientTesting(),
      ],
    });

    http = TestBed.inject(HttpTestingController);

    // The choice is persisted, so a spec that changes it would otherwise leak into the next
    // one. Every assertion below except the two language tests reads English.
    TestBed.inject(TranslationService).setLanguage('en');
  });

  it('shows the average, the distribution and the comments', async () => {
    await mount(EVENT_A);

    http.expectOne(summaryUrl(EVENT_A)).flush(summaryOf(EVENT_A, 2, 4.5));
    listRequests(EVENT_A)[0].flush(pageOf(EVENT_A, 1, ['Worth the afternoon.']));
    await settle();

    expect(text()).toContain('4.5');
    expect(text()).toContain('Worth the afternoon.');
  });

  it('scales every bar to the total, so an even spread does not read as unanimous', async () => {
    await mount(EVENT_A);

    // Three responses, one each at 5, 4 and 2. Scaled to the largest bucket these drew at
    // 100% apiece, so an average of 3.67 looked like three ratings everybody agreed on.
    http.expectOne(summaryUrl(EVENT_A)).flush({
      eventId: EVENT_A,
      totalCount: 3,
      averageRating: 3.67,
      ratingDistribution: { '1': 0, '2': 1, '3': 0, '4': 1, '5': 1 },
    });
    listRequests(EVENT_A)[0].flush(pageOf(EVENT_A, 1, ['One of three.']));
    await settle();

    expect(barWidths()).toEqual(['33%', '33%', '0%', '33%', '0%']);
  });

  it('still gives the dominant rating a full-looking bar', async () => {
    await mount(EVENT_A);

    http.expectOne(summaryUrl(EVENT_A)).flush({
      eventId: EVENT_A,
      totalCount: 10,
      averageRating: 4.9,
      ratingDistribution: { '1': 0, '2': 0, '3': 0, '4': 1, '5': 9 },
    });
    listRequests(EVENT_A)[0].flush(pageOf(EVENT_A, 1, ['Nine of ten.']));
    await settle();

    // What scaling to the total costs the top bar: 90% instead of 100%. What it buys is the
    // row below reading as a tenth of the responses rather than a ninth of the top bar.
    expect(barWidths()).toEqual(['90%', '10%', '0%', '0%', '0%']);
  });

  describe('when one of the two requests fails', () => {
    it('still shows the comments that did load', async () => {
      await mount(EVENT_A);

      http.expectOne(summaryUrl(EVENT_A)).flush(null, { status: 500, statusText: 'Server Error' });
      listRequests(EVENT_A)[0].flush(pageOf(EVENT_A, 1, ['This one arrived fine.']));
      await settle();

      // A single shared error signal used to blank the whole screen, so an organizer lost
      // comments the server had already returned.
      expect(text()).toContain('This one arrived fine.');
      expect(text()).toContain('Feedback could not be loaded.');
    });

    it('still shows the average when it is the comment list that fails', async () => {
      await mount(EVENT_A);

      http.expectOne(summaryUrl(EVENT_A)).flush(summaryOf(EVENT_A, 2, 4.5));
      listRequests(EVENT_A)[0].flush(null, { status: 500, statusText: 'Server Error' });
      await settle();

      expect(text()).toContain('4.5');
      expect(text()).toContain('Feedback could not be loaded.');
    });
  });

  it('ignores a response for the event it has already navigated away from', async () => {
    // Two loads in flight at once, which is what the request token exists for. Switching
    // events is the way to get there: the pager cannot, because its buttons are drawn from
    // the loaded result rather than from currentPage, so clicking Next twice quickly asks
    // for the same page twice instead of skipping ahead.
    await mount(EVENT_A);

    fixture.componentRef.setInput('eventId', EVENT_B);
    await settle();

    const staleList = listRequests(EVENT_A)[0];
    const freshList = listRequests(EVENT_B)[0];

    // The abandoned event answers last, which is the order that used to win.
    freshList.flush(pageOf(EVENT_B, 1, ['Comment on the event being viewed.']));
    await settle();
    staleList.flush(pageOf(EVENT_A, 1, ['Comment on the event left behind.']));
    await settle();

    expect(text()).toContain('Comment on the event being viewed.');
    expect(text()).not.toContain('Comment on the event left behind.');
  });

  it('starts a different event at page one', async () => {
    await mount(EVENT_A);
    http.expectOne(summaryUrl(EVENT_A)).flush(summaryOf(EVENT_A, 30, 4.2));
    listRequests(EVENT_A)[0].flush(pageOf(EVENT_A, 1, ['Page one of event A.'], 5));
    await settle();

    // Page forward for real, so currentPage actually moves. Flushing a response that merely
    // claims to be page 3 does not: currentPage is only written by the pager, and a test that
    // skipped this passed against a version with no reset at all.
    const next = Array.from(
      (fixture.nativeElement as HTMLElement).querySelectorAll('button'),
    ).find((button) => button.textContent?.trim() === 'Next');
    next!.click();
    await settle();

    http.expectOne(summaryUrl(EVENT_A)).flush(summaryOf(EVENT_A, 30, 4.2));
    listRequests(EVENT_A)[0].flush(pageOf(EVENT_A, 2, ['Page two of event A.'], 5));
    await settle();

    fixture.componentRef.setInput('eventId', EVENT_B);
    await settle();

    // Carrying page 2 over to an event that may only have one asks for a page that does not
    // exist, and an empty result used to take the pager away with it.
    expect(listRequests(EVENT_B)[0].request.params.get('page')).toBe('1');
  });

  it('says so when a page comes back with nothing on it', async () => {
    await mount(EVENT_A);

    http.expectOne(summaryUrl(EVENT_A)).flush(summaryOf(EVENT_A, 5, 4.0));
    listRequests(EVENT_A)[0].flush(pageOf(EVENT_A, 1, []));
    await settle();

    // The card used to vanish entirely, leaving an average with no comments and no reason.
    expect(text()).toContain('No comments yet.');
  });

  it('reports an empty assist answer as empty rather than as a generic failure', async () => {
    await mount(EVENT_A);
    http.expectOne(summaryUrl(EVENT_A)).flush(summaryOf(EVENT_A, 2, 4.5));
    listRequests(EVENT_A)[0].flush(pageOf(EVENT_A, 1, ['Something to summarise.']));
    await settle();

    (fixture.nativeElement as HTMLElement)
      .querySelectorAll('button')
      .forEach((button) => button.textContent?.includes('Summarize') && button.click());
    await settle();

    http
      .expectOne(`${environment.apiBaseUrl}/api/ai/events/${EVENT_A}/feedback-summary`)
      .flush({ success: true, text: '', failureReason: null });
    await settle();

    // '' is falsy, so this used to fall through to the catch-all message with no reason set.
    expect(text()).toContain('The assistant came back with nothing.');
  });

  it('reads in the chosen language, not the language it was built in', async () => {
    await TestBed.inject(TranslationService).setLanguage('tr');
    await mount(EVENT_A);

    http.expectOne(summaryUrl(EVENT_A)).flush(summaryOf(EVENT_A, 2, 4.5));
    listRequests(EVENT_A)[0].flush(pageOf(EVENT_A, 1, ['Worth the afternoon.']));
    await settle();

    expect(text()).toContain('Yorumlar');
    expect(text()).toContain('2 yanıt');
    expect(text()).toContain('Yorumları özetle');
    expect(text()).not.toContain('Comments');
    expect(text()).not.toContain('responses');
    expect(text()).not.toContain('Summarize reviews');

    // The comment itself is what a participant wrote. Translating it would be a bug.
    expect(text()).toContain('Worth the afternoon.');
  });

  it('translates an assist failure, which is decided in one language and read in another', async () => {
    // The reason arrives while English is active and is only rendered after the switch, so
    // this fails if the message is resolved at the moment of failure rather than at render.
    await mount(EVENT_A);
    http.expectOne(summaryUrl(EVENT_A)).flush(summaryOf(EVENT_A, 2, 4.5));
    listRequests(EVENT_A)[0].flush(pageOf(EVENT_A, 1, ['Something to summarise.']));
    await settle();

    (fixture.nativeElement as HTMLElement)
      .querySelectorAll('button')
      .forEach((button) => button.textContent?.includes('Summarize') && button.click());
    await settle();

    http
      .expectOne(`${environment.apiBaseUrl}/api/ai/events/${EVENT_A}/feedback-summary`)
      .flush({ success: false, text: null, failureReason: 'RateLimited' });
    await settle();

    expect(text()).toContain('The assistant is busy.');

    await TestBed.inject(TranslationService).setLanguage('tr');
    await settle();

    expect(text()).toContain('Asistan meşgul. Biraz bekleyip tekrar deneyin.');
    expect(text()).not.toContain('The assistant is busy.');
  });
});
