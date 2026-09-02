import { ChangeDetectionStrategy, Component } from '@angular/core';
import { EventForm } from './event-form';

/**
 * The page behind `organizer/events/new`.
 *
 * It exists so the router never instantiates EventForm directly. `withComponentInputBinding()`
 * assigns `undefined` to every input a route has no parameter for - it does not leave the
 * declared default in place - so a route aimed straight at the form would erase its defaults
 * the moment anybody adds one. See ADR-0500 and docs/TEAM_SYNC.md.
 *
 * This component declares no inputs, because the route supplies none.
 */
@Component({
  selector: 'app-new-event-page',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [EventForm],
  template: `<app-event-form [eventId]="null" />`,
})
export class NewEventPage {}
