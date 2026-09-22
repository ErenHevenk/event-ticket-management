import { ChangeDetectionStrategy, Component, DestroyRef, computed, inject, signal } from '@angular/core';
import { RouterLink } from '@angular/router';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { AuthService } from '../../core/auth/auth.service';
import { TranslationService } from '../../core/i18n/translation.service';
import { formatTry } from '../../core/i18n/format-try';
import { ReportsApiService } from '../reports/reports-api.service';
import { OrganizerReport } from '../reports/reports.models';

/**
 * Where sign-in sends an Organizer. A thin landing page over pieces that already exist -
 * ReportsApiService for the totals, /organizer/events and /organizer/reports for the detail -
 * plus the one thing that did not exist yet: telling a freshly self-registered organizer that
 * their account is still waiting on an Admin (see ApproveOrganizerCommandHandler).
 */
@Component({
  selector: 'app-organizer-dashboard',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [RouterLink],
  templateUrl: './organizer-dashboard.html',
  styleUrl: './organizer-dashboard.scss',
})
export class OrganizerDashboard {
  private readonly api = inject(ReportsApiService);
  private readonly destroyRef = inject(DestroyRef);
  protected readonly auth = inject(AuthService);
  protected readonly i18n = inject(TranslationService);

  protected readonly isApproved = computed(() => this.auth.currentUser()?.isApproved ?? true);

  protected readonly report = signal<OrganizerReport | null>(null);
  protected readonly loading = signal(false);
  protected readonly failed = signal(false);

  constructor() {
    // A pending organizer has never had an event published, so their totals are always zero
    // and the banner above already explains why - fetching them would only be a wasted call.
    if (!this.isApproved()) {
      return;
    }

    this.loading.set(true);

    this.api
      .report()
      .pipe(takeUntilDestroyed(this.destroyRef))
      .subscribe({
        next: (report) => {
          this.report.set(report);
          this.loading.set(false);
        },
        error: () => {
          this.failed.set(true);
          this.loading.set(false);
        },
      });
  }

  protected money(amount: number): string {
    return formatTry(amount, this.i18n.language());
  }
}
