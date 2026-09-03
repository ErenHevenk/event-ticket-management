import { ChangeDetectionStrategy, Component, computed, inject, input } from '@angular/core';
import { TranslationService } from '../../../core/i18n/translation.service';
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
  private readonly i18n = inject(TranslationService);

  readonly status = input.required<EventStatus>();

  /** "RegistrationClosed" is not a word - `eventStatus.RegistrationClosed` is already split. */
  protected readonly label = computed(() => this.i18n.t(`eventStatus.${this.status()}`));

  protected readonly modifier = computed(() => `badge--${this.status().toLowerCase()}`);
}
