import { provideZonelessChangeDetection } from '@angular/core';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest';
import { TicketIntro } from './ticket-intro';

describe('TicketIntro', () => {
  let fixture: ComponentFixture<TicketIntro>;

  const root = (): HTMLElement => fixture.nativeElement.querySelector('.ticket-intro');
  const video = (): HTMLVideoElement | null => fixture.nativeElement.querySelector('.ticket-intro__video');

  function stubReducedMotion(matches: boolean): void {
    vi.stubGlobal('matchMedia', vi.fn().mockReturnValue({ matches }));
  }

  /** `navigator.connection` does not exist in jsdom by default, so this adds it rather than
   *  overwriting an existing property - `configurable: true` is what lets afterEach undo it. */
  function stubSaveData(saveData: boolean | undefined): void {
    Object.defineProperty(navigator, 'connection', {
      value: saveData === undefined ? undefined : { saveData },
      configurable: true,
    });
  }

  beforeEach(() => {
    stubReducedMotion(false);
    stubSaveData(false);
    TestBed.configureTestingModule({ providers: [provideZonelessChangeDetection()] });
  });

  afterEach(() => {
    vi.unstubAllGlobals();
    delete (navigator as { connection?: unknown }).connection;
  });

  async function createFor(category: string, categorySlug: string | null = null): Promise<void> {
    fixture = TestBed.createComponent(TicketIntro);
    fixture.componentRef.setInput('category', category);
    fixture.componentRef.setInput('categorySlug', categorySlug);
    await fixture.whenStable();
  }

  it('renders the scene matching the given category, for tinting the overlay', async () => {
    await createFor('Music');

    expect(root().className).toContain('ticket-intro--music');
  });

  it('renders the fallback scene for an unrecognised category', async () => {
    await createFor('Cooking');

    expect(root().className).toContain('ticket-intro--celebration');
  });

  it('matches camping and touring categories to their own scenes', async () => {
    await createFor('Camping Weekend');
    expect(root().className).toContain('ticket-intro--outdoors');

    await createFor('City Tour');
    expect(root().className).toContain('ticket-intro--travel');
  });

  it('plays the reveal video muted, looping, inline and autoplaying', async () => {
    await createFor('Concert', 'concert');

    const el = video();
    expect(el).not.toBeNull();
    expect(el!.getAttribute('src')).toBe('/assets/videos/ticket-reveal-concert.mp4');
    // `hasAttribute` throughout, not the `.autoplay`/`.muted`/`.loop` IDL properties - jsdom
    // does not implement HTMLMediaElement's playback machinery, so those reflect inconsistently
    // there even though every real browser honours the attributes themselves.
    expect(el!.hasAttribute('autoplay')).toBe(true);
    expect(el!.hasAttribute('muted')).toBe(true);
    expect(el!.hasAttribute('loop')).toBe(true);
    expect(el!.hasAttribute('playsinline')).toBe(true);
  });

  it('plays each shipped category its own clip, from the slug', async () => {
    const shipped: ReadonlyArray<readonly [string, string]> = [
      ['Stand-up', 'stand-up'],
      ['Festival', 'festival'],
      ['Concert', 'concert'],
      ['Nature walk', 'nature-walk'],
      ['Theatre', 'theatre'],
      ['Workshop', 'workshop'],
      ['Sports', 'sports'],
      ['Exhibition', 'exhibition'],
      ['Cinema', 'cinema'],
      ['Conference', 'conference'],
    ];

    for (const [name, slug] of shipped) {
      await createFor(name, slug);
      expect(video()!.getAttribute('src'), slug).toBe(`/assets/videos/ticket-reveal-${slug}.mp4`);
    }
  });

  it('takes the clip from the slug, not the translated or renamed name', async () => {
    // Konser is Concert's Turkish label; an Admin could rename the English row too. Neither
    // may change which file plays - the same point ADR-0208 already makes for the scene id.
    await createFor('Konser', 'concert');

    expect(video()!.getAttribute('src')).toBe('/assets/videos/ticket-reveal-concert.mp4');
  });

  it('plays the founding categories their own clip, by name - they carry no slug', async () => {
    // Business, Music and Software predate the shipped vocabulary (ADR-0208) and still have
    // real seeded events on them, so this is not a hypothetical - it is most of what is
    // actually in the database today.
    await createFor('Music', null);
    expect(video()!.getAttribute('src')).toBe('/assets/videos/ticket-reveal-music.mp4');

    await createFor('Business', null);
    expect(video()!.getAttribute('src')).toBe('/assets/videos/ticket-reveal-business.mp4');

    await createFor('Software', null);
    expect(video()!.getAttribute('src')).toBe('/assets/videos/ticket-reveal-software.mp4');
  });

  it('matches a founding category by keyword too, the same as sceneFor already does', async () => {
    await createFor('Tech Talks', null);
    expect(video()!.getAttribute('src')).toBe('/assets/videos/ticket-reveal-software.mp4');

    await createFor('Live Music', null);
    expect(video()!.getAttribute('src')).toBe('/assets/videos/ticket-reveal-music.mp4');
  });

  it('plays no video at all for a category an Admin typed that matches nothing', async () => {
    // No slug and no keyword to key a file on, and guessing which clip "feels generic" for a
    // category nobody made one for is a worse default than showing none - the overlay alone
    // still reads as a deliberate look, not a broken one.
    await createFor('Cooking', null);

    expect(video()).toBeNull();
  });

  it('plays no video for a slug this build has never heard of', async () => {
    // What a newer server talking to an older client looks like - see ticket-intro.videos.ts.
    await createFor('Podcast', 'podcast');

    expect(video()).toBeNull();
  });

  it('never creates the video element under prefers-reduced-motion: reduce', async () => {
    stubReducedMotion(true);

    await createFor('Concert', 'concert');

    expect(video()).toBeNull();
  });

  it('never creates the video element when the browser reports Data Saver', async () => {
    // The one screen this element is on is opened at a door, on whatever data the participant
    // has left - Data Saver is an explicit request from that person, not a guess.
    stubSaveData(true);

    await createFor('Concert', 'concert');

    expect(video()).toBeNull();
  });

  it('plays the video when the browser cannot report Data Saver at all', async () => {
    // navigator.connection is the Network Information API - unsupported in Safari and
    // Firefox. Absent, not merely false, so this has to fail safe rather than fail closed.
    stubSaveData(undefined);

    await createFor('Concert', 'concert');

    expect(video()).not.toBeNull();
  });
});
