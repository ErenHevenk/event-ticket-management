import { ChangeDetectionStrategy, Component, computed, input, output } from '@angular/core';
import { sceneFor } from './ticket-intro.scenes';

/**
 * A five-second, category-themed curtain in front of the ticket - three small figures and a
 * floating prop that read as "music", "theatre", "sports" and so on. `TicketDetailPage` owns
 * the timer and the QR code stays behind this until it fires or the viewer skips; this
 * component only knows how to draw one scene and say when it was skipped.
 */
@Component({
  selector: 'app-ticket-intro',
  changeDetection: ChangeDetectionStrategy.OnPush,
  templateUrl: './ticket-intro.html',
  styleUrl: './ticket-intro.scss',
})
export class TicketIntro {
  readonly category = input.required<string>();
  readonly skip = output<void>();

  protected readonly scene = computed(() => sceneFor(this.category()));

  protected skipClicked(): void {
    this.skip.emit();
  }
}
