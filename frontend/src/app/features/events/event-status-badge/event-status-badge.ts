import { ChangeDetectionStrategy, Component, computed, input } from '@angular/core';
import { EventStatus } from '../events.models';

/**
 * The five statuses as a badge. One component, so a status reads the same on the organizer
 * grid, the detail page and anywhere else it turns up.
 */
@Component({
  selector: 'app-event-status-badge',
  changeDetection: ChangeDetectionStrategy.OnPush,
  templateUrl: './event-status-badge.html',
  styleUrl: './event-status-badge.scss',
})
export class EventStatusBadge {
  readonly status = input.required<EventStatus>();

  /** "RegistrationClosed" is not a word. Split it where the capitals are. */
  protected readonly label = computed(() => this.status().replace(/([a-z])([A-Z])/g, '$1 $2'));

  protected readonly modifier = computed(() => `badge--${this.status().toLowerCase()}`);
}
