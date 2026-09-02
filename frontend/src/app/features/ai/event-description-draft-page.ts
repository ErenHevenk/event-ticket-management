import { ChangeDetectionStrategy, Component, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { AiDescriptionAssistant } from './ai-description-assistant/ai-description-assistant';

/**
 * A stand-in host for the description assistant until the event form exists.
 *
 * It carries the same five fields the event form will, so the assistant can be used and
 * demonstrated today. When Intern 2 builds the event form, the assistant component moves
 * into it unchanged and this page goes away.
 */
@Component({
  selector: 'app-event-description-draft-page',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [FormsModule, AiDescriptionAssistant],
  template: `
    <section class="card">
      <h2 class="card__title">Description assistant</h2>

      <p class="note">
        A stand-in for the event form. The assistant below is the component that moves into
        the real form once it exists.
      </p>

      <div class="field">
        <label class="field__label" for="draft-title">Title</label>
        <input id="draft-title" class="field__control" [ngModel]="title()"
               (ngModelChange)="title.set($event)" placeholder="Angular and .NET Meetup" />
      </div>

      <div class="field">
        <label class="field__label" for="draft-category">Category</label>
        <input id="draft-category" class="field__control" [ngModel]="category()"
               (ngModelChange)="category.set($event)" placeholder="Software" />
      </div>

      <div class="field">
        <label class="field__label" for="draft-audience">Target audience</label>
        <input id="draft-audience" class="field__control" [ngModel]="targetAudience()"
               (ngModelChange)="targetAudience.set($event)" placeholder="Junior Developers" />
      </div>

      <div class="field">
        <label class="field__label" for="draft-duration">Duration in hours</label>
        <input id="draft-duration" class="field__control" type="number" min="1" max="24"
               [ngModel]="durationHours()" (ngModelChange)="durationHours.set($event)" />
      </div>

      <div class="field">
        <label class="field__label" for="draft-notes">Notes</label>
        <textarea id="draft-notes" class="field__control" rows="3" [ngModel]="notes()"
                  (ngModelChange)="notes.set($event)"
                  placeholder="Hands-on sessions on Angular 22 and .NET 10"></textarea>
      </div>

      <app-ai-description-assistant
        [title]="title()"
        [category]="category()"
        [targetAudience]="targetAudience()"
        [durationHours]="durationHours()"
        [notes]="notes()"
        (descriptionAccepted)="description.set($event)"
      />

      <div class="field">
        <label class="field__label" for="draft-description">Description</label>
        <textarea id="draft-description" class="field__control" rows="8"
                  [ngModel]="description()" (ngModelChange)="description.set($event)"
                  placeholder="Write it yourself, or accept a draft above."></textarea>
      </div>
    </section>
  `,
})
export class EventDescriptionDraftPage {
  protected readonly title = signal('Angular and .NET Meetup');
  protected readonly category = signal('Software');
  protected readonly targetAudience = signal('Junior Developers');
  protected readonly durationHours = signal<number | null>(4);
  protected readonly notes = signal('Hands-on sessions on Angular 22 and .NET 10');

  /** Where an accepted draft lands. In the real form this is the description control. */
  protected readonly description = signal('');
}
