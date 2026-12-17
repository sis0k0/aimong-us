import { Injectable, signal } from '@angular/core';

export type SoundName =
  | 'join'
  | 'chat'
  | 'activity'
  | 'gallery'
  | 'meeting'
  | 'vote'
  | 'tick'
  | 'sent'
  | 'ejected'
  | 'nobodyEjected'
  | 'aiCaught'
  | 'aiSurvived'
  | 'scan'
  | 'decode'
  | 'stamp'
  | 'traitor';

const MUTE_KEY = 'aimong-us:muted';

/** Small synthesized sound effects (Web Audio API, no audio files). */
@Injectable({ providedIn: 'root' })
export class SoundService {
  readonly muted = signal(readMuted());

  private ctx: AudioContext | null = null;

  constructor() {
    // Browsers only allow audio after a user gesture; unlock on the first one.
    const unlock = () => this.context()?.resume().catch(() => {});
    addEventListener('pointerdown', unlock, { once: true });
    addEventListener('keydown', unlock, { once: true });
  }

  toggleMute() {
    this.muted.update((m) => !m);
    try {
      localStorage.setItem(MUTE_KEY, this.muted() ? '1' : '0');
    } catch {
      // Storage can be unavailable (private mode); muting still works for this visit.
    }
  }

  play(name: SoundName) {
    if (this.muted()) return;
    const ctx = this.context();
    if (!ctx || ctx.state !== 'running') return;
    const t = ctx.currentTime + 0.01;

    switch (name) {
      case 'join':
        this.tone(660, t, 0.12, 'sine', 0.25);
        this.tone(880, t + 0.1, 0.18, 'sine', 0.25);
        break;
      case 'chat':
        this.tone(900, t, 0.06, 'sine', 0.18, 1200);
        break;
      case 'activity':
        [523, 659, 784].forEach((f, i) => this.tone(f, t + i * 0.09, 0.14, 'triangle', 0.25));
        break;
      case 'gallery':
        this.tone(784, t, 0.35, 'sine', 0.18);
        this.tone(1175, t + 0.08, 0.4, 'sine', 0.12);
        break;
      case 'meeting':
        for (let i = 0; i < 3; i++) {
          this.tone(620, t + i * 0.3, 0.15, 'square', 0.12);
          this.tone(820, t + i * 0.3 + 0.15, 0.15, 'square', 0.12);
        }
        break;
      case 'vote':
        this.tone(330, t, 0.12, 'triangle', 0.3);
        this.tone(330, t + 0.18, 0.12, 'triangle', 0.3);
        break;
      case 'tick':
        this.tone(1000, t, 0.03, 'square', 0.08);
        break;
      case 'sent':
        this.tone(740, t, 0.07, 'sine', 0.22);
        this.tone(1110, t + 0.06, 0.1, 'sine', 0.22);
        break;
      case 'ejected':
        this.tone(800, t, 0.9, 'sawtooth', 0.12, 120);
        break;
      case 'nobodyEjected':
        this.tone(440, t, 0.15, 'triangle', 0.25);
        this.tone(440, t + 0.22, 0.2, 'triangle', 0.25);
        break;
      case 'aiCaught':
        [523, 659, 784, 1047].forEach((f, i) => this.tone(f, t + i * 0.12, i === 3 ? 0.5 : 0.14, 'triangle', 0.28));
        break;
      case 'scan':
        // A rising sweep with a faint shimmer on top.
        this.tone(180, t, 1.8, 'sawtooth', 0.05, 900);
        this.tone(1400, t + 0.2, 1.4, 'sine', 0.04, 2200);
        break;
      case 'decode':
        this.tone(1300 + Math.random() * 500, t, 0.035, 'square', 0.05);
        break;
      case 'stamp':
        // A thud, then a bright little fanfare.
        this.tone(140, t, 0.18, 'square', 0.25, 60);
        [659, 880, 1175].forEach((f, i) => this.tone(f, t + 0.12 + i * 0.07, 0.16, 'triangle', 0.2));
        break;
      case 'traitor':
        // Low, uneasy and slightly detuned.
        this.tone(110, t, 1.1, 'sawtooth', 0.1, 82);
        this.tone(116, t, 1.1, 'sawtooth', 0.08, 87);
        break;
      case 'aiSurvived':
        [392, 370, 349, 294].forEach((f, i) => this.tone(f, t + i * 0.3, i === 3 ? 0.7 : 0.28, 'triangle', 0.25, i === 3 ? 260 : undefined));
        break;
    }
  }

  private context(): AudioContext | null {
    if (this.ctx) return this.ctx;
    try {
      this.ctx = new AudioContext();
    } catch {
      this.ctx = null; // No Web Audio support; stay silent.
    }
    return this.ctx;
  }

  /** One note with a quick attack and exponential fade, optionally sliding to another pitch. */
  private tone(freq: number, start: number, duration: number, type: OscillatorType, volume: number, slideTo?: number) {
    const ctx = this.ctx!;
    const osc = ctx.createOscillator();
    const gain = ctx.createGain();
    osc.type = type;
    osc.frequency.setValueAtTime(freq, start);
    if (slideTo) osc.frequency.exponentialRampToValueAtTime(slideTo, start + duration);
    gain.gain.setValueAtTime(0.0001, start);
    gain.gain.exponentialRampToValueAtTime(volume, start + 0.01);
    gain.gain.exponentialRampToValueAtTime(0.0001, start + duration);
    osc.connect(gain).connect(ctx.destination);
    osc.start(start);
    osc.stop(start + duration + 0.02);
  }
}

function readMuted() {
  try {
    return localStorage.getItem(MUTE_KEY) === '1';
  } catch {
    return false;
  }
}
