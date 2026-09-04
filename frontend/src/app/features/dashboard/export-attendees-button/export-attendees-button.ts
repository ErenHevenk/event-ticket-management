import { Component, inject, input, signal } from '@angular/core';
import { TranslationService } from '../../../core/i18n/translation.service';
import { AttendeeExportApiService } from '../attendee-export-api.service';

/** Drop this into the organizer's live dashboard. It only needs the event id. */
@Component({
  selector: 'app-export-attendees-button',
  templateUrl: './export-attendees-button.html',
  styleUrl: './export-attendees-button.scss',
})
export class ExportAttendeesButton {
  readonly eventId = input.required<string>();

  private readonly exportApi = inject(AttendeeExportApiService);
  protected readonly i18n = inject(TranslationService);

  protected readonly downloading = signal(false);
  protected readonly errorMessage = signal<string | null>(null);

  protected download(): void {
    this.downloading.set(true);
    this.errorMessage.set(null);

    this.exportApi.export(this.eventId()).subscribe({
      next: ({ blob, fileName }) => {
        this.downloading.set(false);
        saveBlob(blob, fileName);
      },
      error: (message: string) => {
        this.downloading.set(false);
        this.errorMessage.set(message);
      },
    });
  }
}

/** No native "save this blob" call exists - a temporary link click is the standard workaround. */
function saveBlob(blob: Blob, fileName: string): void {
  const url = URL.createObjectURL(blob);
  const link = document.createElement('a');
  link.href = url;
  link.download = fileName;
  link.click();
  URL.revokeObjectURL(url);
}
