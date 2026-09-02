import { DestroyRef, Injectable, inject, signal } from '@angular/core';
import {
  HubConnection,
  HubConnectionBuilder,
  HubConnectionState,
  LogLevel,
} from '@microsoft/signalr';
import { environment } from '../../../environments/environment';
import { AuthService } from '../auth/auth.service';

/** Server-to-client method names. They match the constants on EventHub. */
export const HUB_EVENTS = {
  dashboardUpdated: 'DashboardUpdated',
  checkInRecorded: 'CheckInRecorded',
} as const;

/**
 * One SignalR connection for the whole application, with per-event subscription on top.
 *
 * A dashboard subscribes to the event it is showing rather than to everything, so a busy
 * conference does not push its counters at somebody watching a different one.
 */
@Injectable({ providedIn: 'root' })
export class EventHubService {
  private readonly auth = inject(AuthService);
  private readonly destroyRef = inject(DestroyRef);

  private connection: HubConnection | null = null;
  private starting: Promise<void> | null = null;
  private readonly joinedEvents = new Set<string>();

  /** Whether the live feed is currently attached, for showing a connection indicator. */
  readonly connected = signal(false);

  constructor() {
    this.destroyRef.onDestroy(() => void this.stop());
  }

  async joinEvent(eventId: string): Promise<void> {
    this.joinedEvents.add(eventId);
    const connection = await this.ensureStarted();
    await connection.invoke('JoinEventGroup', eventId);
  }

  async leaveEvent(eventId: string): Promise<void> {
    this.joinedEvents.delete(eventId);
    if (this.connection?.state === HubConnectionState.Connected) {
      await this.connection.invoke('LeaveEventGroup', eventId);
    }
  }

  /** Registers a handler and returns the function that removes it again. */
  on<T>(methodName: string, handler: (payload: T) => void): () => void {
    void this.ensureStarted().then((connection) => connection.on(methodName, handler));
    return () => this.connection?.off(methodName, handler);
  }

  async stop(): Promise<void> {
    await this.connection?.stop();
    this.connection = null;
    this.starting = null;
    this.connected.set(false);
  }

  private ensureStarted(): Promise<HubConnection> {
    if (this.connection?.state === HubConnectionState.Connected) {
      return Promise.resolve(this.connection);
    }

    // Several components can ask at once while the handshake is still in flight; they all
    // wait on the same promise instead of opening competing connections.
    this.starting ??= this.start();

    return this.starting.then(() => this.connection!);
  }

  private async start(): Promise<void> {
    const connection = new HubConnectionBuilder()
      .withUrl(environment.hubUrl, {
        // A browser cannot set an Authorization header on a WebSocket handshake, so the
        // token goes in the query string. The API accepts it there for hub paths only.
        accessTokenFactory: () => this.auth.accessToken() ?? '',
      })
      .withAutomaticReconnect()
      .configureLogging(environment.production ? LogLevel.Warning : LogLevel.Information)
      .build();

    connection.onreconnected(async () => {
      this.connected.set(true);
      // Automatic reconnect does not restore groups. Re-join whatever the dashboard
      // was watching, otherwise the live cards freeze until a full page reload.
      for (const eventId of this.joinedEvents) {
        try {
          await connection.invoke('JoinEventGroup', eventId);
        } catch {
          // The next reconnect, or the next GET, will catch up.
        }
      }
    });
    connection.onreconnecting(() => this.connected.set(false));
    connection.onclose(() => this.connected.set(false));

    this.connection = connection;

    await connection.start();
    this.connected.set(true);
  }
}
