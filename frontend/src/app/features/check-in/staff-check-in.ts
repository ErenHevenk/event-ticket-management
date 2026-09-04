import { DatePipe } from '@angular/common';
import {
  AfterViewInit,
  Component,
  ElementRef,
  NgZone,
  OnDestroy,
  inject,
  signal,
  viewChild,
} from '@angular/core';
import { FormsModule } from '@angular/forms';
import { Html5Qrcode } from 'html5-qrcode';
import { TranslationService } from '../../core/i18n/translation.service';
import { CheckInApiService, CheckInProblem } from './check-in-api.service';
import { CHECK_IN_ERROR_CODES, CheckInResult } from './check-in.models';

type FlashKind = 'success' | 'error';

interface Flash {
  kind: FlashKind;
  titleKey: string;
  detail: string;
}

@Component({
  selector: 'app-staff-check-in',
  imports: [FormsModule],
  providers: [DatePipe],
  styleUrl: './staff-check-in.scss',
  templateUrl: './staff-check-in.html',
})
export class StaffCheckIn implements AfterViewInit, OnDestroy {
  private readonly api = inject(CheckInApiService);
  private readonly zone = inject(NgZone);
  private readonly dates = inject(DatePipe);
  protected readonly i18n = inject(TranslationService);

  private readonly readerHost = viewChild<ElementRef<HTMLElement>>('readerHost');

  private scanner: Html5Qrcode | null = null;
  private busy = false;

  readonly cameraBlocked = signal(false);
  readonly cameraMessage = signal('');
  readonly scanning = signal(false);
  readonly submitting = signal(false);
  readonly flash = signal<Flash | null>(null);
  readonly lastAdmission = signal<CheckInResult | null>(null);
  readonly manualCode = signal('');

  async ngAfterViewInit(): Promise<void> {
    await this.startCamera();
  }

  ngOnDestroy(): void {
    void this.stopCamera();
  }

  submitManual(): void {
    const code = this.manualCode().trim();
    if (!code || this.submitting()) {
      return;
    }

    void this.admit(code);
  }

  retryCamera(): void {
    void this.startCamera();
  }

  lastInParams(admission: CheckInResult): Record<string, string> {
    return {
      name: admission.participantName,
      time: this.dates.transform(admission.checkedInDate, 'HH:mm:ss') ?? '',
    };
  }

  private async startCamera(): Promise<void> {
    const host = this.readerHost()?.nativeElement;
    if (!host) {
      return;
    }

    this.cameraBlocked.set(false);
    this.cameraMessage.set('');

    try {
      this.scanner ??= new Html5Qrcode(host.id);
      await this.scanner.start(
        { facingMode: 'environment' },
        { fps: 8, qrbox: { width: 240, height: 240 } },
        (decoded) => this.zone.run(() => void this.onDecoded(decoded)),
        () => undefined,
      );
      this.scanning.set(true);
    } catch (error) {
      this.scanning.set(false);
      this.cameraBlocked.set(true);
      this.cameraMessage.set(describeCameraError(error));
    }
  }

  private async stopCamera(): Promise<void> {
    const scanner = this.scanner;
    this.scanner = null;
    this.scanning.set(false);
    if (!scanner?.isScanning) {
      return;
    }

    try {
      await scanner.stop();
    } catch {
      // Already gone; destroying the view is enough.
    }
  }

  private async onDecoded(code: string): Promise<void> {
    if (this.busy) {
      return;
    }

    await this.admit(code);
  }

  private async admit(code: string): Promise<void> {
    if (this.busy) {
      return;
    }

    this.busy = true;
    this.submitting.set(true);

    this.api.admit(code).subscribe({
      next: (result) => {
        this.lastAdmission.set(result);
        this.manualCode.set('');
        this.flash.set({
          kind: 'success',
          titleKey: 'checkIn.completed',
          detail: `${result.participantName} · ${result.ticketNumber}`,
        });
        playTone(880, 0.12);
        this.release();
      },
      error: (problem: CheckInProblem) => {
        this.flash.set({
          kind: 'error',
          titleKey: titleKeyFor(problem),
          detail: problem.detail,
        });
        playTone(problem.status === 404 ? 220 : 180, 0.22);
        this.release();
      },
    });
  }

  private release(): void {
    window.setTimeout(() => {
      this.busy = false;
      this.submitting.set(false);
    }, 1200);
  }
}

function titleKeyFor(problem: CheckInProblem): string {
  switch (problem.errorCode) {
    case CHECK_IN_ERROR_CODES.ticketAlreadyCheckedIn:
      return 'checkIn.error.alreadyCheckedIn';
    case CHECK_IN_ERROR_CODES.ticketCancelled:
      return 'checkIn.error.cancelled';
    case CHECK_IN_ERROR_CODES.eventNotAdmitting:
      return 'checkIn.error.eventClosed';
    default:
      return problem.status === 404 ? 'checkIn.error.unknownTicket' : 'checkIn.error.notAdmitted';
  }
}

function describeCameraError(error: unknown): string {
  const text = error instanceof Error ? error.message : String(error);
  const lowered = text.toLowerCase();
  if (lowered.includes('permission') || lowered.includes('notallowed') || lowered.includes('denied')) {
    return 'checkIn.camera.denied';
  }

  if (lowered.includes('notfound') || lowered.includes('requested device not found')) {
    return 'checkIn.camera.missing';
  }

  return 'checkIn.camera.failed';
}

function playTone(frequency: number, seconds: number): void {
  const AudioContextCtor =
    window.AudioContext ??
    (window as unknown as { webkitAudioContext?: typeof AudioContext }).webkitAudioContext;
  if (!AudioContextCtor) {
    return;
  }

  try {
    const ctx = new AudioContextCtor();
    const oscillator = ctx.createOscillator();
    const gain = ctx.createGain();
    oscillator.type = 'sine';
    oscillator.frequency.value = frequency;
    gain.gain.value = 0.08;
    oscillator.connect(gain);
    gain.connect(ctx.destination);
    oscillator.start();
    oscillator.stop(ctx.currentTime + seconds);
    window.setTimeout(() => void ctx.close(), (seconds + 0.05) * 1000);
  } catch {
    // Audio is feedback, not a requirement.
  }
}
