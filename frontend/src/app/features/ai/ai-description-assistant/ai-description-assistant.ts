import { ChangeDetectionStrategy, Component, computed, inject, input, output, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { TranslationService } from '../../../core/i18n/translation.service';
import { AiApiService } from '../ai-api.service';
import { AiFailureReason, describeFailure } from '../ai.models';

type AssistState = 'idle' | 'generating' | 'ready' | 'failed';

/**
 * The "generate a description" helper for the event form.
 *
 * Meant to sit next to the description field:
 *
 *   <app-ai-description-assistant
 *     [title]="form.controls.title.value"
 *     [category]="selectedCategoryName()"
 *     [targetAudience]="form.controls.targetAudience.value"
 *     [durationHours]="durationHours()"
 *     [notes]="form.controls.notes.value"
 *     (descriptionAccepted)="form.controls.description.setValue($event)" />
 *
 * Three things it deliberately does not do:
 *
 * - It sends no prompt. It passes the named fields it was given, and the backend decides
 *   what is actually asked.
 * - It writes nothing anywhere. The draft lands in a textarea the organizer can edit, and
 *   only a deliberate click hands it to the form. Saving the event stays a separate action.
 * - It never blocks. A failure is a note beside a form that goes on working.
 */
@Component({
  selector: 'app-ai-description-assistant',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [FormsModule],
  templateUrl: './ai-description-assistant.html',
  styleUrl: './ai-description-assistant.scss',
})
export class AiDescriptionAssistant {
  private readonly api = inject(AiApiService);
  protected readonly i18n = inject(TranslationService);

  readonly title = input('');
  readonly category = input('');
  readonly targetAudience = input('');
  readonly durationHours = input<number | null>(null);
  readonly notes = input('');

  /** Emitted only when the organizer clicks to accept the draft. */
  readonly descriptionAccepted = output<string>();

  protected readonly state = signal<AssistState>('idle');
  protected readonly draft = signal('');
  protected readonly failureReason = signal<AiFailureReason | null>(null);

  protected readonly failureMessage = computed(() => describeFailure(this.failureReason()));

  protected readonly isGenerating = computed(() => this.state() === 'generating');

  /**
   * Title and category are what the backend validator requires. Checking here as well means
   * an organizer gets told what is missing instead of a 400 they have to interpret.
   */
  protected readonly canGenerate = computed(
    () => this.title().trim().length > 0 && this.category().trim().length > 0,
  );

  protected generate(): void {
    if (!this.canGenerate() || this.isGenerating()) {
      return;
    }

    this.state.set('generating');
    this.failureReason.set(null);

    this.api
      .generateEventDescription({
        title: this.title().trim(),
        category: this.category().trim(),
        targetAudience: emptyToNull(this.targetAudience()),
        durationHours: this.durationHours(),
        notes: emptyToNull(this.notes()),
      })
      .subscribe((response) => {
        if (response.success && response.text?.trim()) {
          this.draft.set(response.text);
          this.state.set('ready');
          return;
        }

        // A success carrying nothing is not the same as a failure with no reason given. An
        // empty string is falsy, so this used to fall through with failureReason still null
        // and show the catch-all wording instead of the EmptyResponse message, which is the
        // one that actually tells an organizer what to do about it.
        this.failureReason.set(response.success ? 'EmptyResponse' : response.failureReason);
        this.state.set('failed');
      });
  }

  protected accept(): void {
    const text = this.draft().trim();
    if (text.length === 0) {
      return;
    }

    this.descriptionAccepted.emit(text);
    this.reset();
  }

  protected reset(): void {
    this.state.set('idle');
    this.draft.set('');
    this.failureReason.set(null);
  }
}

function emptyToNull(value: string): string | null {
  const trimmed = value.trim();
  return trimmed.length > 0 ? trimmed : null;
}
