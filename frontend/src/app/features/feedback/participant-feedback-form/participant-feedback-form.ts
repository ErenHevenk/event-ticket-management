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
import { TranslationService } from '../../../core/i18n/translation.service';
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

  protected readonly i18n = inject(TranslationService);

  readonly eventId = input.required<string>();

  /** Set false to explain why the form is unavailable instead of offering it. */
  readonly canSubmit = input(true, { transform: booleanAttribute });

  /**
   * Why it is unavailable, when the host screen knows. A translation key, resolved by the
   * template - text that is not a key resolves to itself, so a host with a sentence of its
   * own still works, it just will not follow the language.
   */
  readonly unavailableReason = input('feedback.form.unavailable');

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
 *
 * Returns a translation key rather than a sentence, so a message already on screen follows
 * a language change instead of staying in whichever language was active when it was set.
 * The one exception is the 409, where the API sends the specific reason as `detail` - that
 * arrives already worded and passes through `t` unchanged, because an unknown key resolves
 * to itself.
 */
function describeSubmitError(error: HttpErrorResponse): string {
  switch (error.status) {
    case 400:
      return 'feedback.form.errorInvalid';
    case 401:
      return 'feedback.form.errorSessionExpired';
    case 403:
      return 'feedback.form.errorNotRegistered';
    case 404:
      return 'feedback.form.errorEventGone';
    case 409:
      return error.error?.detail ?? 'feedback.form.errorNotAllowed';
    case 0:
      return 'feedback.form.errorOffline';
    default:
      return 'feedback.form.errorGeneric';
  }
}

/**
 * "A star has been chosen" as its own rule, so the sentinel is checked by name rather than
 * by whichever range validator happens to reject it.
 */
function ratingChosen(control: AbstractControl): ValidationErrors | null {
  return control.value === 0 ? { required: true } : null;
}
