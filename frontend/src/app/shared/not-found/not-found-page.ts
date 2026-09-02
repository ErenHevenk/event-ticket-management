import { Component } from '@angular/core';
import { RouterLink } from '@angular/router';

/**
 * The catch-all at the bottom of the route table. Without it, an unmatched URL renders
 * nothing rather than telling the visitor what happened - see PR #12 review.
 */
@Component({
  selector: 'app-not-found-page',
  imports: [RouterLink],
  templateUrl: './not-found-page.html',
  styleUrl: './not-found-page.scss',
})
export class NotFoundPage {}
