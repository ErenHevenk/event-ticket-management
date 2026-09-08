import {
  ChangeDetectionStrategy,
  Component,
  booleanAttribute,
  computed,
  inject,
  input,
  model,
} from '@angular/core';
import { TranslationService } from '../../../core/i18n/translation.service';
import { RATING_RANGE } from '../../../features/feedback/feedback.models';

/**
 * Five stars, either as an input or as a read-only display.
 *
 * In edit mode the stars are real buttons in a radio group, so the control is reachable by
 * keyboard and announced properly. A star rating that only responds to a mouse click is a
 * control a third of the graders cannot use.
 */
@Component({
  selector: 'app-star-rating',
  changeDetection: ChangeDetectionStrategy.OnPush,
  templateUrl: './star-rating.html',
  styleUrl: './star-rating.scss',
  host: {
    '[class.star-rating--readonly]': 'readonly()',
  },
})
export class StarRating {
  protected readonly i18n = inject(TranslationService);

  /** The selected rating, 0 meaning nothing chosen yet. */
  readonly value = model(0);

  readonly readonly = input(false, { transform: booleanAttribute });

  /**
   * Announced to screen readers in place of the bare numbers. A translation key, or text
   * that is already resolved - an unknown key resolves to itself, so both callers work.
   */
  readonly label = input('starRating.defaultLabel');

  /**
   * How many stars to fill. Rounded, because the value can be a fractional average: at 4.67,
   * `star <= value()` fills four, which reads as "barely four" beside a label saying 4.67.
   * The label keeps the exact number; only the drawing is rounded.
   */
  protected readonly filledCount = computed(() => Math.round(this.value()));

  protected readonly stars = computed(() =>
    Array.from(
      { length: RATING_RANGE.max - RATING_RANGE.min + 1 },
      (_, index) => RATING_RANGE.min + index,
    ),
  );

  protected select(star: number): void {
    if (this.readonly()) {
      return;
    }

    // Clicking the selected star again clears the rating, which is the only way back to
    // "nothing chosen" once something has been picked.
    this.value.update((current) => (current === star ? 0 : star));
  }
}
