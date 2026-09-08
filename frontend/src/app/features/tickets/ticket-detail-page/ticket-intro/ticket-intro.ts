import { ChangeDetectionStrategy, Component, computed, input } from '@angular/core';
import { sceneFor } from './ticket-intro.scenes';
import { videoFor } from './ticket-intro.videos';

/**
 * A looping video plays full-viewport behind the ticket the instant this component mounts,
 * category-tinted via `--intro-accent` on the dark scrim over it - see ADR-0305 for why this
 * covers the page rather than the ticket's own box, and ADR-0305's video update for why a real
 * video replaced the hand-drawn CSS scene. It never hides the ticket, and it is not a timer:
 * `TicketDetailPage` owns nothing here, so a fresh `ticket()` tears this down and remounts it
 * the same way the rest of the page's content already does.
 */
@Component({
  selector: 'app-ticket-intro',
  changeDetection: ChangeDetectionStrategy.OnPush,
  templateUrl: './ticket-intro.html',
  styleUrl: './ticket-intro.scss',
})
export class TicketIntro {
  readonly category = input.required<string>();

  /** Null for a category an Admin typed; the shipped ten carry one (ADR-0208). */
  readonly categorySlug = input<string | null>(null);

  protected readonly scene = computed(() =>
    sceneFor({ name: this.category(), slug: this.categorySlug() }),
  );

  /** One of the ten shipped categories' own clip, or null - see ticket-intro.videos.ts. */
  protected readonly video = computed(() =>
    videoFor({ name: this.category(), slug: this.categorySlug() }),
  );

  // Read once, not tracked live: this component is torn down and remounted for every fresh
  // ticket() anyway (see the class doc above), so there is no case where the OS preference
  // needs to be caught mid-mount. Checked here rather than left to CSS alone so that under
  // `reduce` the <video> element never gets created in the first place - no network fetch, no
  // decode, nothing playing off-screen - matching the point ADR-0305's reduced-motion fix made:
  // suppress the whole overlay outright rather than trying to freeze it into looking like nothing.
  protected readonly prefersReducedMotion =
    typeof matchMedia === 'function' && matchMedia('(prefers-reduced-motion: reduce)').matches;

  /**
   * Data Saver, checked the same way and for the same reason as `prefersReducedMotion` above -
   * an explicit request from the person holding the phone, on the one screen here that fetches
   * several megabytes of decorative video the instant it mounts. `navigator.connection` is the
   * Network Information API, unsupported in Safari and Firefox, so this fails safe: nothing
   * here ever throws on a browser that cannot report it, and an unsupported browser simply
   * never blocks the video on account of a signal it cannot send.
   */
  protected readonly prefersReducedData =
    typeof navigator !== 'undefined' &&
    (navigator as Navigator & { connection?: { saveData?: boolean } }).connection?.saveData ===
      true;
}
