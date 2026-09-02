import { ChangeDetectionStrategy, Component, input } from '@angular/core';
import { ParticipantFeedbackForm } from './participant-feedback-form/participant-feedback-form';

/**
 * A stand-in host for the participant feedback form until the event detail screen exists.
 *
 * The route cannot point at ParticipantFeedbackForm directly. withComponentInputBinding
 * sets every input the route has no value for to undefined, so the form's own defaults are
 * overwritten: canSubmit becomes booleanAttribute(undefined), which is false, and
 * unavailableReason becomes empty. The screen then renders a blank note and never offers
 * the form. A host that passes the inputs explicitly is what keeps the defaults intact.
 *
 * Offering the form is all this decides. Whether the review is actually allowed is settled
 * by the API, which re-checks that the event is completed, that the participant held a
 * ticket, and that they have not reviewed it already - and the form shows whichever of
 * those it answers with. When Intern 2 builds the event detail screen the form moves into
 * it with a real canSubmit, and this page goes away.
 */
@Component({
  selector: 'app-participant-feedback-page',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [ParticipantFeedbackForm],
  template: `<app-participant-feedback-form [eventId]="eventId()" [canSubmit]="true" />`,
})
export class ParticipantFeedbackPage {
  /** Bound from the route parameter of the same name. */
  readonly eventId = input.required<string>();
}
