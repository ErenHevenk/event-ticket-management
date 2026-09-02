import { Component } from '@angular/core';
import { RouterLink } from '@angular/router';

@Component({
  selector: 'app-access-denied-page',
  imports: [RouterLink],
  templateUrl: './access-denied-page.html',
  styleUrl: '../auth-forms.scss',
})
export class AccessDeniedPage {}
