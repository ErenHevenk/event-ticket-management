import { ChangeDetectionStrategy, Component } from '@angular/core';

let brandLogoInstance = 0;

/** Ticket-stub mark shared by the header brand link and the footer masthead. */
@Component({
  selector: 'app-brand-logo',
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    <svg viewBox="0 0 32 24" fill="none" aria-hidden="true">
      <defs>
        <linearGradient
          [attr.id]="gradientId"
          x1="4"
          y1="5"
          x2="28"
          y2="19"
          gradientUnits="userSpaceOnUse"
        >
          <stop offset="0" stop-color="var(--colour-primary)" />
          <stop offset="1" stop-color="var(--colour-primary-dark)" />
        </linearGradient>
      </defs>
      <g transform="rotate(-8 16 12)">
        <path
          fill-rule="evenodd"
          clip-rule="evenodd"
          d="M7,5 H25 A3,3 0 0 1 28,8 V16 A3,3 0 0 1 25,19 H7 A3,3 0 0 1 4,16 V8 A3,3 0 0 1 7,5 Z
             M4,12 A3,3 0 1,0 10,12 A3,3 0 1,0 4,12 Z
             M25,12 A3,3 0 1,0 31,12 A3,3 0 1,0 25,12 Z"
          [attr.fill]="'url(#' + gradientId + ')'"
        />
        <line
          x1="16"
          y1="8"
          x2="16"
          y2="16"
          stroke="#fff"
          stroke-width="1.5"
          stroke-dasharray="1.6 1.8"
          stroke-linecap="round"
          opacity="0.85"
        />
      </g>
    </svg>
  `,
  styles: `
    :host {
      display: inline-flex;
      flex-shrink: 0;
    }

    svg {
      display: block;
      width: 100%;
      height: 100%;
    }
  `,
})
export class BrandLogo {
  protected readonly gradientId = `brandLogoGradient-${++brandLogoInstance}`;
}
