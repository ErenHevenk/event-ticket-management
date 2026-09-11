import { provideHttpClient } from '@angular/common/http';
import {
  HttpTestingController,
  provideHttpClientTesting,
} from '@angular/common/http/testing';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';
import { afterEach, beforeEach, describe, expect, it } from 'vitest';
import { environment } from '../../../../environments/environment';
import { AuthService } from '../../../core/auth/auth.service';
import { TranslationService } from '../../../core/i18n/translation.service';
import { By } from '@angular/platform-browser';
import { EventFeedbackSection } from '../../feedback/event-feedback-section/event-feedback-section';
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
  const favouritesUrl = `${environment.apiBaseUrl}/api/favourites/mine`;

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

    // setAccessToken persists to localStorage, which outlives this TestBed - without clearing
    // it, the first test that signs in decides what every later one sees, here and in whatever
    // file runs next.
    localStorage.clear();
  });

  function load(overrides: Record<string, unknown> = {}): void {
    fixture.componentRef.setInput('id', 'event-1');
    fixture.detectChanges();

    http.expectOne(`${base}/event-1`).flush({
      id: 'event-1',
      title: 'Istanbul Angular Summit',
      description: 'A day of talks.',
      coverImageUrl: 'https://cdn.example.com/events/cover.jpg',
      posterImageUrl: 'https://cdn.example.com/events/poster.jpg',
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
      price: 250,
      status: 'Published',
      rejectionReason: null,
      requiredAttendeeFields: ['FirstName', 'Surname'],
      createdDate: '2026-09-01T00:00:00Z',
      ...overrides,
    });

    fixture.detectChanges();
    answerTheReviews('event-1');
  }

  /**
   * A second event through the same component instance. The router reuses `EventDetail`
   * across `/events/:id` - `toObservable(this.id)` exists precisely so a 404 does not kill
   * the stream - so anything remembered from the previous event is still remembered here.
   */
  function loadAnother(id: string, overrides: Record<string, unknown> = {}): void {
    fixture.componentRef.setInput('id', id);
    fixture.detectChanges();

    http.expectOne(`${base}/${id}`).flush({
      id,
      title: 'Ankara Jazz Night',
      description: 'A different event entirely.',
      coverImageUrl: 'https://cdn.example.com/events/other-cover.jpg',
      posterImageUrl: 'https://cdn.example.com/events/other-poster.jpg',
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
      price: 250,
      status: 'Published',
      rejectionReason: null,
      requiredAttendeeFields: ['FirstName', 'Surname'],
      createdDate: '2026-09-01T00:00:00Z',
      ...overrides,
    });

    fixture.detectChanges();
    answerTheReviews(id);
  }

  /**
   * The reviews section mounts with the event and reads its own endpoint (#199). Answered
   * here so every test in this file stays about the card above it - what the section does
   * with the answer is its own spec's question. `match` rather than `expectOne` because a
   * load that ends in an error never mounts it at all.
   *
   * One helper for both loads, keyed on the id: a second event opened through the same
   * component makes a second reviews request, for that event rather than the first.
   */
  function answerTheReviews(id: string): void {
    http
      .match((request) => request.url === `${base}/${id}/feedback/public`)
      .forEach((request) =>
        request.flush({
          eventId: id,
          totalCount: 0,
          averageRating: 0,
          ratingDistribution: { '1': 0, '2': 0, '3': 0, '4': 0, '5': 0 },
          comments: {
            items: [],
            page: 1,
            pageSize: 5,
            totalCount: 0,
            totalPages: 0,
            hasPrevious: false,
            hasNext: false,
          },
        }),
      );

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


  it('shows what a ticket costs', () => {
    load();

    expect(text()).toContain('Price');
    expect(text()).toContain('250.00 ₺');
  });

  it('says free rather than a formatted zero', () => {
    // Zero is a different answer to "what does this cost", not a small number. Printed as
    // `0,00 ₺` a participant reads a price before noticing there is not one.
    load({ price: 0 });

    expect(text()).toContain('Free');
    // No lira sign at all, rather than 'not 0.00' - which would still pass if the screen
    // found some other way to print a zero amount.
    expect(text()).not.toContain('₺');
  });

  it('formats the price for the chosen language', async () => {
    // The grouping and the decimal separator move with the language; the lira sign does not,
    // because there is one currency and no column for it (ADR-0020 §2).
    load({ price: 1234.5 });

    expect(text()).toContain('1,234.50 ₺');

    await TestBed.inject(TranslationService).setLanguage('tr');
    fixture.detectChanges();

    expect(text()).toContain('1.234,50 ₺');
  });

  it('translates free, so it does not survive the switch either', async () => {
    // The one part of the price that is a label rather than a number, and so the one part
    // that can silently stay English.
    load({ price: 0 });

    await TestBed.inject(TranslationService).setLanguage('tr');
    fixture.detectChanges();

    expect(text(), '"Free" survived the switch to Turkish').not.toContain('Free');
    expect(text()).toContain('Ücretsiz');
  });

  it('leaves no English label behind when the language changes', async () => {
    // The guard this screen wanted. Each of these is a label that was written straight into
    // the template before, and each would survive the switch unchanged if it still were.
    load();

    await TestBed.inject(TranslationService).setLanguage('tr');
    fixture.detectChanges();

    for (const english of [
      'All events',
      'Starts',
      'Ends',
      'Registration',
      'Venue',
      'Capacity',
      'Price',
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

  it('translates the category, so the detail agrees with the tile that led here', async () => {
    // ADR-0208. The discovery panel says Sinema; without this the page it opens says Cinema,
    // which is the mixed-language outcome the decision exists to avoid, one click later.
    load();

    await TestBed.inject(TranslationService).setLanguage('tr');
    fixture.detectChanges();

    expect(text()).toContain('Sinema');
    expect(text()).not.toContain('Cinema');
  });

  it('shows an Admin-added category exactly as it was typed', async () => {
    // No slug means data somebody chose, in the language they chose it. Falling back to the
    // name is the correct behaviour here rather than a gap.
    load({ categoryName: 'Yoga on the roof', categorySlug: null });

    await TestBed.inject(TranslationService).setLanguage('tr');
    fixture.detectChanges();

    expect(text()).toContain('Yoga on the roof');
  });

  /**
   * #159: the register endpoint has no price check, so "Register" beside a priced event handed
   * out the paid ticket for nothing and sent it straight to My tickets.
   *
   * These assert on the rendered elements rather than on button text, because the question is
   * which component is on the page at all - a disabled or relabelled button would still be a
   * way in. `signInAsParticipant` is what makes them meaningful: without a Participant role
   * neither button renders, so a test written without it passes no matter what this decides.
   */
  describe('what a participant is offered', () => {
    function signInAsParticipant(): void {
      TestBed.inject(AuthService).setAccessToken(
        'header.' +
          btoa(
            JSON.stringify({
              sub: '0199a1b2-c3d4-7e5f-8a9b-000000000001',
              name: 'Pat Participant',
              email: 'pat@eventticket.local',
              role: 'Participant',
              exp: Math.floor(Date.now() / 1000) + 3600,
            }),
          ) +
          '.signature',
      );
    }

    function signInAsOrganizer(): void {
      TestBed.inject(AuthService).setAccessToken(
        'header.' +
          btoa(
            JSON.stringify({
              sub: '0199a1b2-c3d4-7e5f-8a9b-000000000002',
              name: 'Olivia Organizer',
              email: 'olivia@eventticket.local',
              role: 'Organizer',
              exp: Math.floor(Date.now() / 1000) + 3600,
            }),
          ) +
          '.signature',
      );
    }

    /**
     * #160's review: `CartController` is `[Authorize(Roles = Roles.Participant)]`, so Staff is
     * excluded from `canTakePart` for the same reason Organizer and Admin are - offering the
     * button would be offering a guaranteed 403. Nothing here had pinned that before Eren's
     * review caught the comment claiming only two roles were excluded when the code excluded
     * three.
     */
    function signInAsStaff(): void {
      TestBed.inject(AuthService).setAccessToken(
        'header.' +
          btoa(
            JSON.stringify({
              sub: '0199a1b2-c3d4-7e5f-8a9b-000000000003',
              name: 'Sam Staff',
              email: 'sam@eventticket.local',
              role: 'Staff',
              exp: Math.floor(Date.now() / 1000) + 3600,
            }),
          ) +
          '.signature',
      );
    }

    const registerButton = (): Element | null =>
      (fixture.nativeElement as HTMLElement).querySelector('app-register-button');
    const cartButton = (): Element | null =>
      (fixture.nativeElement as HTMLElement).querySelector('app-add-to-cart-button');
    const favouriteButton = (): Element | null =>
      (fixture.nativeElement as HTMLElement).querySelector('app-favourite-button');

    /**
     * A signed-in participant also gets the heart (#106): `app-favourite-button` mounts and
     * `FavouritesStore` fetches the caller's list the moment it does, which is a request this
     * file's `load()` knows nothing about.
     */
    function flushFavourites(): void {
      http.expectOne({ method: 'GET', url: favouritesUrl }).flush([]);
      fixture.detectChanges();
    }

    it('offers a priced event through the cart only, never registration', () => {
      signInAsParticipant();
      load({ price: 250 });
      flushFavourites();

      expect(cartButton()).not.toBeNull();
      expect(registerButton()).toBeNull();
    });

    it('offers a signed-in participant the heart, whatever the event costs', () => {
      signInAsParticipant();
      load({ price: 250 });
      flushFavourites();

      expect(favouriteButton()).not.toBeNull();
    });

    /**
     * ADR-0507: a free event goes through the same one door as a priced one. Register used to
     * sit beside the cart here, which is how #159 happened - two calls to action, only one of
     * which claimed a seat on the spot.
     *
     * `cartButton` is the control. Without something that is still rendered, "no register
     * button" would pass just as well on a screen that had stopped drawing any participant
     * action at all.
     */
    it('offers a free event through the cart too, never registration', () => {
      signInAsParticipant();
      load({ price: 0 });
      flushFavourites();

      expect(cartButton()).not.toBeNull();
      expect(registerButton()).toBeNull();
    });

    /**
     * #160: a signed-out visitor used to get nothing at all on this screen - no button, so
     * nothing that could send them to sign-in and back. `AddToCartButton` still mounts; it is
     * the component's own job to swap in a "sign in to buy" link rather than its usual controls
     * (see `add-to-cart-button.spec.ts`'s "signed out" block for that half).
     */
    it('still mounts the cart entry point for a signed-out visitor, so there is something to press', () => {
      load({ price: 0 });

      expect(registerButton()).toBeNull();
      expect(cartButton()).not.toBeNull();
      expect(favouriteButton()).toBeNull();
    });

    it('offers neither to a signed-in Organizer - a role that could never take part', () => {
      signInAsOrganizer();
      load({ price: 0, organizerId: 'user-2' });

      expect(registerButton()).toBeNull();
      expect(cartButton()).toBeNull();
      expect(favouriteButton()).toBeNull();
    });

    /**
     * The third excluded role, and the one Eren's review on #192 found missing here: the
     * comment named Organizer and Admin, the code also excluded Staff, and nothing pinned that
     * gap. `CartController` is `[Authorize(Roles = Roles.Participant)]`, so offering the button
     * to Staff would be offering a 403.
     */
    it('offers neither to a signed-in Staff member - the cart endpoint refuses them too', () => {
      signInAsStaff();
      load({ price: 0 });

      expect(registerButton()).toBeNull();
      expect(cartButton()).toBeNull();
      expect(favouriteButton()).toBeNull();
    });

    // The API 404s a draft to a participant, so this combination never arrives over the wire.
    // The guard is still worth pinning: it is the half of canTakePart that is not about price,
    // and nothing else in this file would notice if it were dropped.
    it('offers neither on an event that is not published, whatever it costs', () => {
      signInAsParticipant();
      load({ price: 0, status: 'Draft' });
      flushFavourites();

      expect(registerButton()).toBeNull();
      expect(cartButton()).toBeNull();
    });
  });
  /**
   * The re-layout (ADR-0212, #195). A rearrangement, not a rewrite of what the page can do,
   * so the first test here is the inventory: every action the page offered before the cover
   * and the poster arrived is still on it afterwards.
   *
   * jsdom has no layout engine, so nothing here can say the two columns sit side by side or
   * that they stack on a narrow screen. That was checked in a browser and said so in the pull
   * request. What a spec *can* pin is that both photographs are drawn from the right fields,
   * that they are in the right halves of the page, and that nothing was dropped on the way.
   */
  describe('the page rebuilt around the two photographs', () => {
    function signInAsParticipant(): void {
      TestBed.inject(AuthService).setAccessToken(
        'header.' +
          btoa(
            JSON.stringify({
              sub: '0199a1b2-c3d4-7e5f-8a9b-000000000001',
              name: 'Pat Participant',
              email: 'pat@eventticket.local',
              role: 'Participant',
              exp: Math.floor(Date.now() / 1000) + 3600,
            }),
          ) +
          '.signature',
      );
    }

    function element<T extends Element>(selector: string): T | null {
      return (fixture.nativeElement as HTMLElement).querySelector<T>(selector);
    }

    it('still offers everything it offered before', () => {
      signInAsParticipant();
      load();
      http.expectOne({ method: 'GET', url: favouritesUrl }).flush([]);
      fixture.detectChanges();

      // The inventory, taken from the template before it was rearranged.
      expect(element('a[href="/events"]')).not.toBeNull();
      expect(element('h1')?.textContent).toContain('Istanbul Angular Summit');
      expect(element('app-event-status-badge')).not.toBeNull();
      expect(element('app-favourite-button')).not.toBeNull();
      expect(element('app-add-to-cart-button')).not.toBeNull();
      expect(text()).toContain('Cinema · organised by Olivia Organizer');
      expect(text()).toContain('A day of talks.');
      expect(text()).toContain('Main Auditorium');
      expect(element('.detail__facts')?.querySelectorAll('dt').length).toBe(6);
    });

    it('draws the cover across the top and the poster beside the description', () => {
      load();

      const cover = element<HTMLImageElement>('.detail__cover-image')!;
      const poster = element<HTMLImageElement>('.detail__poster-image')!;

      expect(cover.getAttribute('src')).toBe('https://cdn.example.com/events/cover.jpg');
      expect(poster.getAttribute('src')).toBe('https://cdn.example.com/events/poster.jpg');

      // The poster belongs to the description's half of the page; the cover is above it.
      expect(element('.detail__body')!.contains(poster)).toBe(true);
      expect(element('.detail__body')!.contains(cover)).toBe(false);
      expect(element('.detail__story')!.contains(poster)).toBe(false);
    });

    it('does not draw the cover in both places', () => {
      load();

      expect(element<HTMLImageElement>('.detail__cover-image')!.getAttribute('src')).not.toBe(
        element<HTMLImageElement>('.detail__poster-image')!.getAttribute('src'),
      );
    });

    it('takes a photograph away rather than leaving a broken one', () => {
      load();

      element<HTMLImageElement>('.detail__cover-image')!.dispatchEvent(new Event('error'));
      fixture.detectChanges();

      expect(element('.detail__cover-image--gone')).not.toBeNull();

      // Only that one. The poster, the title and the facts are untouched.
      expect(element('.detail__poster-image--gone')).toBeNull();
      expect(element('.detail__poster-image')).not.toBeNull();
      expect(element('h1')).not.toBeNull();
      expect(element('.detail__facts')).not.toBeNull();
    });

    /**
     * The card gives its top padding up so the cover can run edge to edge, which leaves the
     * title against the border on the one page that has no cover to show. jsdom cannot say
     * how far apart they are, but it can say the marker the stylesheet keys on is there -
     * measured in a browser as 1px before and 20px after.
     */
    it('marks the card so it can take its padding back when the cover is gone', () => {
      load();

      expect(element('.detail__card .detail__cover-image--gone')).toBeNull();

      element<HTMLImageElement>('.detail__cover-image')!.dispatchEvent(new Event('error'));
      fixture.detectChanges();

      expect(element('.detail__card .detail__cover-image--gone')).not.toBeNull();
    });

    /**
     * The component outlives the event (#205 review). A photograph that failed on one event
     * must not be remembered on the next one: the `--gone` class is what the stylesheet
     * hides the figure by, so carrying it over hides a perfectly good banner and the reader
     * has no way to tell it apart from an event that simply has no picture.
     *
     * The reset belongs beside `loading`/`notFound`/`failed`, which the same `tap` already
     * clears for exactly this reason.
     */
    it('forgets a failed cover when a different event is opened', () => {
      load();
      element<HTMLImageElement>('.detail__cover-image')!.dispatchEvent(new Event('error'));
      fixture.detectChanges();
      expect(element('.detail__cover-image--gone')).not.toBeNull();

      loadAnother('event-2');

      expect(element('.detail__cover-image--gone')).toBeNull();
      expect(element<HTMLImageElement>('.detail__cover-image')!.getAttribute('src')).toBe(
        'https://cdn.example.com/events/other-cover.jpg',
      );
    });

    it('forgets a failed poster the same way', () => {
      load();
      element<HTMLImageElement>('.detail__poster-image')!.dispatchEvent(new Event('error'));
      fixture.detectChanges();
      expect(element('.detail__poster-image--gone')).not.toBeNull();

      loadAnother('event-2');

      expect(element('.detail__poster-image--gone')).toBeNull();
      expect(element<HTMLImageElement>('.detail__poster-image')!.getAttribute('src')).toBe(
        'https://cdn.example.com/events/other-poster.jpg',
      );
    });

    /**
     * The slot this rebuild left for the comments is filled now (#199, #204): the section
     * stands where it stood, after the card and last on the page. This used to pin the slot
     * as empty, which was the point of it; what it pins now is the placement, in this layout.
     * Eren's test below pins the binding - both inputs - so the two do not overlap.
     */
    it('puts the reviews section where the slot was: after the card, last on the page', () => {
      load();

      const section = element('app-event-feedback-section');
      expect(section).not.toBeNull();

      const card = element('.detail__card')!;
      expect(card.compareDocumentPosition(section!) & Node.DOCUMENT_POSITION_FOLLOWING).toBeTruthy();

      // Last on the page: nothing of this screen's own comes after it.
      expect(element('.detail')!.lastElementChild).toBe(section);

      // And it is not inside the card, where it would inherit the two-column body.
      expect(card.contains(section)).toBe(false);
    });
  });

  /**
   * The page ends with what people said about the event (#199), and this page is being rebuilt
   * around its two photographs at the same time (#205). A rebuild that drops the element - or
   * keeps it and drops `[eventStatus]` - is **invisible**: the section still renders for
   * everybody, and the only thing that disappears is the way in to the feedback form for a
   * participant who was actually there.
   *
   * So the binding is asserted, not just the presence. The event id is checked twice over,
   * because `load()` above also answers a request for `event-1`'s reviews specifically.
   */
  it('ends with the reviews section, bound to this event and its status', () => {
    load();

    const section = fixture.debugElement.query(By.directive(EventFeedbackSection));

    expect(section).not.toBeNull();
    expect(section.componentInstance.eventId()).toBe('event-1');
    expect(section.componentInstance.eventStatus()).toBe('Published');
  });

  it('does not draw the reviews section for an event that failed to load', () => {
    fixture.componentRef.setInput('id', 'event-1');
    fixture.detectChanges();
    http.expectOne(`${base}/event-1`).flush(null, { status: 404, statusText: 'Not Found' });
    fixture.detectChanges();

    // The control for the test above, and the reason `load()` flushes the section's request
    // with `match` rather than `expectOne`: on this path it is never made at all.
    expect(fixture.debugElement.query(By.directive(EventFeedbackSection))).toBeNull();
  });
});
