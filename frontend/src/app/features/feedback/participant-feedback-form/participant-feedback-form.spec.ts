import { provideZonelessChangeDetection } from '@angular/core';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { beforeEach, describe, expect, it } from 'vitest';
import { environment } from '../../../../environments/environment';
import { TranslationService } from '../../../core/i18n/translation.service';
import { ParticipantFeedbackForm } from './participant-feedback-form';

const EVENT_ID = '0199a1b2-c3d4-7e5f-8a9b-0c1d2e3f4a5b';

/** Built from the environment rather than hard-coded, so the spec follows the real base URL. */
const FEEDBACK_URL = `${environment.apiBaseUrl}/api/events/${EVENT_ID}/feedback`;

describe('ParticipantFeedbackForm', () => {
  let fixture: ComponentFixture<ParticipantFeedbackForm>;
  let http: HttpTestingController;

  const text = () => fixture.nativeElement.textContent ?? '';
  const form = () => fixture.nativeElement.querySelector('form');
  // Every note except the one that says the review will be public - that one appears
  // *with* the form (ADR-0509 §3), so a bare '.note' would now find it and read as the
  // unavailable message these assertions are about.
  const note = () => fixture.nativeElement.querySelector('.note:not(.note--public)');
  const publicNotice = () => fixture.nativeElement.querySelector('.note--public');

  async function choose(star: number): Promise<void> {
    const buttons: HTMLButtonElement[] =
      Array.from(fixture.nativeElement.querySelectorAll('button.star--button'));
    buttons[star - 1].click();
    await fixture.whenStable();
  }

  async function submit(): Promise<void> {
    fixture.nativeElement.querySelector('button[type=submit]').click();
    await fixture.whenStable();
  }

  beforeEach(async () => {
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

    fixture = TestBed.createComponent(ParticipantFeedbackForm);
    fixture.componentRef.setInput('eventId', EVENT_ID);
    await fixture.whenStable();
  });

  it('offers the form by default', () => {
    expect(form()).not.toBeNull();
    expect(note()).toBeNull();
  });

  it('says the review will be public, before the box rather than after the button', () => {
    const notice = publicNotice();

    expect(notice).not.toBeNull();
    expect(notice.textContent).toContain('appear on the event page');

    // Before, not after: a warning underneath the button is read once the writing is done.
    expect(notice.compareDocumentPosition(form()) & Node.DOCUMENT_POSITION_FOLLOWING).toBeTruthy();
  });

  it('posts the rating and the trimmed comment', async () => {
    await choose(4);

    const box: HTMLTextAreaElement =
      fixture.nativeElement.querySelector('textarea#feedback-comment');
    box.value = '  The room was warm.  ';
    box.dispatchEvent(new Event('input'));
    await fixture.whenStable();

    await submit();

    const request = http.expectOne(FEEDBACK_URL);
    expect(request.request.method).toBe('POST');
    expect(request.request.body).toEqual({ rating: 4, comment: 'The room was warm.' });
  });

  it('sends no comment at all when only whitespace was typed', async () => {
    await choose(5);

    const box: HTMLTextAreaElement =
      fixture.nativeElement.querySelector('textarea#feedback-comment');
    box.value = '   ';
    box.dispatchEvent(new Event('input'));
    await fixture.whenStable();

    await submit();

    // A whitespace comment is not a comment. It must arrive as null, not as spaces, or it
    // travels on to the summary as an empty quotation.
    expect(http.expectOne(FEEDBACK_URL).request.body).toEqual({
      rating: 5,
      comment: null,
    });
  });

  it('refuses to post without a rating', async () => {
    await submit();

    http.expectNone(FEEDBACK_URL);
    expect(text()).toContain('Choose between 1 and 5 stars.');
  });

  it('thanks the participant and takes the form away once it is saved', async () => {
    await choose(5);
    await submit();

    http.expectOne(FEEDBACK_URL).flush({
      id: '0199a1b2-c3d4-7e5f-8a9b-000000000101',
      eventId: EVENT_ID,
      userId: '0199a1b2-c3d4-7e5f-8a9b-000000000002',
      userName: 'Pat Participant',
      rating: 5,
      comment: null,
      createdDate: '2026-08-24T08:00:00+00:00',
    });
    await fixture.whenStable();

    expect(text()).toContain('Thank you.');
    expect(form()).toBeNull();
  });

  it('shows what the API said when it refuses a second review', async () => {
    await choose(3);
    await submit();

    http.expectOne(FEEDBACK_URL).flush(
      { detail: 'You have already left feedback for this event.' },
      { status: 409, statusText: 'Conflict' },
    );
    await fixture.whenStable();

    expect(text()).toContain('You have already left feedback for this event.');

    // The form has to survive the refusal: a participant who mis-clicked needs it back.
    expect(form()).not.toBeNull();
  });

  it('explains a rejected role rather than leaving the participant guessing', async () => {
    await choose(3);
    await submit();

    http.expectOne(FEEDBACK_URL).flush(null, {
      status: 403,
      statusText: 'Forbidden',
    });
    await fixture.whenStable();

    expect(text()).toContain('Only a participant who registered for this event can review it.');
  });

  it('reads in the chosen language, not the language it was built in', async () => {
    await TestBed.inject(TranslationService).setLanguage('tr');
    fixture.detectChanges();
    await fixture.whenStable();

    expect(text()).toContain('Geri bildirim bırakın');
    expect(text()).toContain('Yorum (isteğe bağlı)');
    expect(text()).toContain('Geri bildirimi gönder');
    expect(text()).not.toContain('Leave feedback');
    expect(text()).not.toContain('Submit feedback');
  });

  it('translates an error the API only gave it a status for', async () => {
    await TestBed.inject(TranslationService).setLanguage('tr');
    await choose(3);
    await submit();

    http.expectOne(FEEDBACK_URL).flush(null, { status: 403, statusText: 'Forbidden' });
    await fixture.whenStable();

    expect(text()).toContain('Bu etkinliği yalnızca kayıt olmuş bir katılımcı değerlendirebilir.');
    expect(text()).not.toContain('Only a participant who registered');
  });

  it('passes a message the API worded itself through untranslated', async () => {
    // The 409 is the one case where the API sends the reason rather than a status to look
    // up, so it arrives already worded and there is no key to resolve. Resolving it anyway
    // has to leave it alone rather than blank it or print a key.
    await TestBed.inject(TranslationService).setLanguage('tr');
    await choose(3);
    await submit();

    http.expectOne(FEEDBACK_URL).flush(
      { detail: 'You have already left feedback for this event.' },
      { status: 409, statusText: 'Conflict' },
    );
    await fixture.whenStable();

    expect(text()).toContain('You have already left feedback for this event.');
  });

  describe('when the host says it cannot be reviewed', () => {
    beforeEach(async () => {
      fixture.componentRef.setInput('canSubmit', false);
      await fixture.whenStable();
    });

    it('explains why instead of offering the form', () => {
      expect(form()).toBeNull();
      expect(note()).not.toBeNull();
    });

    it('never renders that explanation empty', () => {
      // An empty note is the failure this component had when the route bound its inputs:
      // no form, and no reason given either. A blank grey box tells a participant nothing.
      expect(note().textContent.trim()).not.toBe('');
      expect(text()).toContain('You can review this event once it has finished.');
    });
  });
});
