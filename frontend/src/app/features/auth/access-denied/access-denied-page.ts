import { Component, inject } from '@angular/core';
import { RouterLink } from '@angular/router';
import { TranslationService } from '../../../core/i18n/translation.service';

@Component({
  selector: 'app-access-denied-page',
  imports: [RouterLink],
  templateUrl: './access-denied-page.html',
  styleUrl: './access-denied-page.scss',
})
export class AccessDeniedPage {
  protected readonly i18n = inject(TranslationService);
}
