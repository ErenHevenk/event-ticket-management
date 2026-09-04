import { ChangeDetectionStrategy, Component, computed, input } from '@angular/core';
import { sceneFor } from './ticket-intro.scenes';

/**
 * A one-off, category-themed burst over the ticket - sparks firing in from both sides and one
 * larger prop popping in the middle, themed to read as "music", "theatre", "sports" and so on.
 * It never hides the ticket: it plays on top of it the instant this component mounts, and a
 * CSS animation with nothing looping is the whole lifecycle - no timer, nothing to skip, and
 * nothing for `TicketDetailPage` to own. See ADR-0305.
 */
@Component({
  selector: 'app-ticket-intro',
  changeDetection: ChangeDetectionStrategy.OnPush,
  templateUrl: './ticket-intro.html',
  styleUrl: './ticket-intro.scss',
})
export class TicketIntro {
  readonly category = input.required<string>();

  protected readonly scene = computed(() => sceneFor(this.category()));
}
