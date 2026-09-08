import { ChangeDetectionStrategy, Component, computed, input } from '@angular/core';
import { sceneFor } from './ticket-intro.scenes';

/**
 * A category-themed scene over the ticket, covering the viewport behind it - a one-off burst of
 * sparks firing in from both sides, plus a backdrop, fireworks and per-scene props that keep
 * looping for as long as the ticket stays on screen. It never hides the ticket: it plays on top
 * of it the instant this component mounts, and it is a CSS animation throughout - no timer,
 * nothing to skip, and nothing for `TicketDetailPage` to own. See ADR-0305.
 */
@Component({
  selector: 'app-ticket-intro',
  changeDetection: ChangeDetectionStrategy.OnPush,
  templateUrl: './ticket-intro.html',
  // Two files, one component: the props/environment half alone pushed a single stylesheet
  // past Angular's anyComponentStyle budget (8kB) - see ADR-0305's update log. The split is by
  // size, not by meaning; both are compiled and scoped to this component exactly as one file
  // would be.
  styleUrls: ['./ticket-intro.scss', './ticket-intro-scene.scss'],
})
export class TicketIntro {
  readonly category = input.required<string>();

  /** Null for a category an Admin typed; the shipped ten carry one (ADR-0208). */
  readonly categorySlug = input<string | null>(null);

  protected readonly scene = computed(() =>
    sceneFor({ name: this.category(), slug: this.categorySlug() }),
  );
}
