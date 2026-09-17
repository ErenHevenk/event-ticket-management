
import { Component, OnDestroy, effect, inject, input, signal } from '@angular/core';
import { formatTry } from '../../core/i18n/format-try';
import { TranslationService } from '../../core/i18n/translation.service';
import { EventHubService, HUB_EVENTS } from '../../core/realtime/event-hub.service';
import {
  CheckInRecorded,
  DistributionChart,
  EventDashboardMetrics,
  EventDashboardRevenue,
  RecentCheckIn,
} from '../check-in/check-in.models';
import { DashboardApiService } from './dashboard-api.service';
import { DistributionCharts } from './distribution-charts/distribution-charts';
import { ExportAttendeesButton } from './export-attendees-button/export-attendees-button';
import { LocalisedDatePipe } from '../../core/i18n/localised-date.pipe';

@Component({
  selector: 'app-live-dashboard',
  imports: [LocalisedDatePipe, ExportAttendeesButton, DistributionCharts],
  styleUrl: './live-dashboard.scss',
  templateUrl: './live-dashboard.html',
})
export class LiveDashboard implements OnDestroy {
  readonly eventId = input.required<string>();

  private readonly api = inject(DashboardApiService);
  private readonly hub = inject(EventHubService);
  protected readonly i18n = inject(TranslationService);

  readonly connected = this.hub.connected;
  readonly loading = signal(true);
  readonly failed = signal<string | null>(null);
  readonly metrics = signal<EventDashboardMetrics | null>(null);
  readonly charts = signal<DistributionChart[]>([]);
  readonly revenue = signal<EventDashboardRevenue | null>(null);

  private unsubscribers: Array<() => void> = [];

  constructor() {
    effect((onCleanup) => {
      const eventId = this.eventId();
      this.attach(eventId);
      onCleanup(() => this.detach(eventId));
    });
  }

  ngOnDestroy(): void {
    this.detach(this.eventId());
  }

  retry(): void {
    this.loading.set(true);
    this.failed.set(null);
    this.api.load(this.eventId()).subscribe({
      next: (metrics) => {
        this.metrics.set(metrics);
        this.loading.set(false);
      },
      error: (detail: string) => {
        this.failed.set(detail);
        this.loading.set(false);
      },
    });
    this.loadCharts(this.eventId());
    this.loadRevenue(this.eventId());
  }

  private attach(eventId: string): void {
    this.loading.set(true);
    this.failed.set(null);
    this.metrics.set(null);
    this.charts.set([]);
    this.revenue.set(null);

    this.api.load(eventId).subscribe({
      next: (metrics) => {
        this.metrics.set(metrics);
        this.loading.set(false);
      },
      error: (detail: string) => {
        this.failed.set(detail);
        this.loading.set(false);
      },
    });
    this.loadCharts(eventId);
    this.loadRevenue(eventId);

    void this.hub.joinEvent(eventId);

    this.unsubscribers.push(
      this.hub.on<EventDashboardMetrics>(HUB_EVENTS.dashboardUpdated, (payload) => {
        if (payload.eventId === eventId) {
          this.metrics.set(payload);
        }
      }),
      this.hub.on<CheckInRecorded>(HUB_EVENTS.checkInRecorded, (payload) => {
        if (payload.eventId !== eventId) {
          return;
        }

        this.metrics.update((current) => {
          if (!current) {
            return current;
          }

          const row: RecentCheckIn = {
            checkInId: payload.checkInId,
            participantName: payload.participantName,
            ticketNumber: payload.ticketNumber,
            checkedInDate: payload.checkedInDate,
          };

          const recentCheckIns = [
            row,
            ...current.recentCheckIns.filter((item) => item.checkInId !== row.checkInId),
          ].slice(0, 20);

          return { ...current, recentCheckIns };
        });
      }),
    );
  }

  private detach(eventId: string): void {
    for (const unsubscribe of this.unsubscribers) {
      unsubscribe();
    }
    this.unsubscribers = [];
    void this.hub.leaveEvent(eventId);
  }

  /**
   * A failed distributions load must not take the door counters with it — Situation 101
   * with an empty area is the same as an event that asked for nothing.
   */
  private loadCharts(eventId: string): void {
    this.api.loadDistributions(eventId).subscribe({
      next: (payload) => this.charts.set(payload.charts),
      error: () => this.charts.set([]),
    });
  }

  /**
   * Same isolation as the pies: a failed revenue load must not take the door counters
   * with it. Hide the two extra cards rather than pretending the event is free.
   */
  private loadRevenue(eventId: string): void {
    this.api.loadRevenue(eventId).subscribe({
      next: (payload) => this.revenue.set(payload),
      error: () => this.revenue.set(null),
    });
  }

  protected money(amount: number): string {
    return formatTry(amount, this.i18n.language());
  }
}
