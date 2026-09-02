import { ChangeDetectionStrategy, Component, input } from '@angular/core';
import { EventForm } from './event-form';

/**
 * The page behind `organizer/events/:id/edit`.
 *
 * It declares the one input the route genuinely supplies and passes it on, which is what
 * keeps EventForm out of the router's reach. See ADR-0500.
 */
@Component({
  selector: 'app-edit-event-page',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [EventForm],
  template: `<app-event-form [eventId]="id()" />`,
})
export class EditEventPage {
  /** The route really does supply this. */
  readonly id = input.required<string>();
}
