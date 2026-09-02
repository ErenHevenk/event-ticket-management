import { HttpErrorResponse } from '@angular/common/http';
import {
  ChangeDetectionStrategy,
  Component,
  booleanAttribute,
  computed,
  inject,
  input,
  output,
  signal,
} from '@angular/core';
import { toSignal } from '@angular/core/rxjs-interop';
import {
  AbstractControl,
  FormBuilder,
  ReactiveFormsModule,
  ValidationErrors,
  Validators,
} from '@angular/forms';
import { StarRating } from '../../../shared/ui/star-rating/star-rating';
import { FeedbackApiService } from '../feedback-api.service';
import { Feedback, MAX_COMMENT_LENGTH, RATING_RANGE } from '../feedback.models';

type FormState = 'editing' | 'submitting' | 'submitted';

/**
 * The rating and comment a participant leaves on an event they attended.
 *
 * Meant to be dropped into the event detail screen:
 *
 *   <app-participant-feedback-form [eventId]="event().id" [canSubmit]="event().canReview" />
 *
 * `canSubmit` only decides whether the form is offered. Whether the review is actually
 * allowed is settled by the API, which re-checks all three conditions - the event is
 * completed, the participant held a ticket, and they have not reviewed it already.
 */
@Component({
  selector: 'app-participant-feedback-form',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [ReactiveFormsModule, StarRating],
  templateUrl: './participant-feedback-form.html',
  styleUrl: './participant-feedback-form.scss',
})
export class ParticipantFeedbackForm {
  private readonly api = inject(FeedbackApiService);
  private readonly formBuilder = inject(FormBuilder);

  readonly eventId = input.required<string>();

  /** Set false to explain why the form is unavailable instead of offering it. */
  readonly canSubmit = input(true, { transform: booleanAttribute });

  /** Why it is unavailable, when the host screen knows. */
  readonly unavailableReason = input('You can review this event once it has finished.');

  readonly submitted = output<Feedback>();

  protected readonly maxCommentLength = MAX_COMMENT_LENGTH;

  protected readonly state = signal<FormState>('editing');
  protected readonly errorMessage = signal<string | null>(null);

  protected readonly form = this.formBuilder.nonNullable.group({
    rating: [
      0,
      // Not Validators.required: it treats 0 as a value and passes, and 0 is precisely what
      // "no star chosen" means here. Rejecting an unrated submission used to rest entirely on
      // the min validator doing it as a side effect, which would stop being true the moment
      // anyone decided the two were redundant.
      [ratingChosen, Validators.min(RATING_RANGE.min), Validators.max(RATING_RANGE.max)],
    ],
    comment: ['', [Validators.maxLength(MAX_COMMENT_LENGTH)]],
  });

  /**
   * Read from the control rather than kept alongside it. The counter used to be updated only
   * from the native input event, so any later feature that set the value in code - clearing
   * the form after a submit, restoring a draft - would have left the number stale.
   */
  protected readonly commentLength = computed(() => this.commentValue().length);

  private readonly commentValue = toSignal(this.form.controls.comment.valueChanges, {
    initialValue: '',
  });

  protected readonly isBusy = computed(() => this.state() === 'submitting');

  protected setRating(rating: number): void {
    this.form.controls.rating.setValue(rating);
    this.form.controls.rating.markAsTouched();
  }

  protected submit(): void {
    if (this.form.invalid || this.isBusy()) {
      this.form.markAllAsTouched();
      return;
    }

    this.state.set('submitting');
    this.errorMessage.set(null);

    const { rating, comment } = this.form.getRawValue();

    this.api
      .submit(this.eventId(), {
        rating,
        comment: comment.trim().length > 0 ? comment.trim() : null,
      })
      .subscribe({
        next: (feedback) => {
          this.state.set('submitted');
          this.submitted.emit(feedback);
        },
        error: (error: HttpErrorResponse) => {
          this.state.set('editing');
          this.errorMessage.set(describeSubmitError(error));
        },
      });
  }
}

/**
 * Turns the status the API answered with into something a participant can act on. The
 * conditions are re-checked server-side, so this is where the user finds out that the form
 * was offered when it should not have been.
 */
function describeSubmitError(error: HttpErrorResponse): string {
  switch (error.status) {
    case 400:
      return 'Please choose a rating between 1 and 5 and keep the comment under 2000 characters.';
    case 401:
      return 'Your session has expired. Sign in again to leave feedback.';
    case 403:
      return 'Only a participant who registered for this event can review it.';
    case 404:
      return 'This event no longer exists.';
    case 409:
      return error.error?.detail ?? 'This event cannot be reviewed right now.';
    case 0:
      return 'The server could not be reached. Check your connection and try again.';
    default:
      return 'Something went wrong while saving your feedback. Please try again.';
  }
}

/**
 * "A star has been chosen" as its own rule, so the sentinel is checked by name rather than
 * by whichever range validator happens to reject it.
 */
function ratingChosen(control: AbstractControl): ValidationErrors | null {
  return control.value === 0 ? { required: true } : null;
}
