import { Component, DestroyRef, computed, inject, signal } from '@angular/core';
import { CREW_COLORS } from '../core/crew-colors';
import { GameService } from '../core/game.service';
import { SoundService } from '../core/sound.service';

/** One animation frame. Everything below is counted in frames. */
const FRAME_MS = 40;
/** How long the scan line sweeps before the role is decoded (~2.2s). */
const SCAN_FRAMES = 55;
/** Gap between terminal lines starting to decode (~0.5s). */
const LINE_GAP = 12;
/** Characters resolved per frame while a line decodes. */
const CHARS_PER_FRAME = 0.8;
const GLYPHS = '█▓▒░#%&@$*!?<>/=+';

interface Line {
  label: string;
  value: string;
  tone?: 'alarm' | 'accent';
  /** Crew colors to show as visors once the line has decoded. */
  visors?: string[];
  glitch?: boolean;
}

/**
 * The start-of-game briefing: a scanner sweeps your visor, then your role, the rounds and the goal
 * decode line by line like a terminal. Traitors also see who the AIs are.
 */
@Component({
  selector: 'app-briefing',
  templateUrl: './briefing.html',
  styleUrl: './briefing.css',
})
export class Briefing {
  protected readonly game = inject(GameService);
  protected readonly colors = CREW_COLORS;
  private readonly sound = inject(SoundService);

  private readonly reducedMotion = matchMedia('(prefers-reduced-motion: reduce)').matches;
  private readonly frame = signal(0);
  /** Frame at which the scan finished; null while still scanning (or waiting for the role to arrive). */
  private readonly scanEnd = signal<number | null>(null);

  protected readonly me = this.game.me;
  protected readonly isTraitor = computed(() => this.game.myRole()?.role === 'Traitor');
  protected readonly scanning = computed(() => this.scanEnd() === null);
  /** Holds just short of 100% until the server has sent this player's role. */
  protected readonly percent = computed(() =>
    this.scanning() ? Math.min(97, Math.floor((this.frame() / SCAN_FRAMES) * 100)) : 100,
  );

  private readonly lines = computed<Line[]>(() => {
    const role = this.game.myRole();
    const color = this.me()?.color;
    const room = this.game.room();
    if (!role || !color || !room) return [];

    const ais = room.aiCount;
    if (role.role === 'Traitor') {
      const aiNames = role.aiColors.map((c) => c.toUpperCase()).join(' + ');
      return [
        { label: 'IDENTITY', value: color.toUpperCase(), visors: [color] },
        { label: 'ROLE', value: 'TRAITOR', tone: 'alarm', glitch: true },
        { label: ais === 1 ? 'YOUR AI' : 'YOUR AIS', value: aiNames, tone: 'alarm', visors: role.aiColors },
        { label: 'ROUNDS', value: role.roundPlan.map((k) => k.toUpperCase()).join(' / ') },
        { label: 'EACH ROUND', value: 'ANSWER > GALLERY > MEETING > VOTE' },
        { label: 'OBJECTIVE', value: `KEEP ${aiNames} ALIVE. FRAME THE HUMANS.`, tone: 'alarm' },
      ];
    }
    return [
      { label: 'IDENTITY', value: color.toUpperCase(), visors: [color] },
      { label: 'ROLE', value: 'CREW', tone: 'accent' },
      { label: 'AI UNITS', value: `${ais} HIDDEN AMONG YOU`, tone: 'alarm' },
      ...(room.hasTraitor ? [{ label: 'WARNING', value: '1 HUMAN IS SECRETLY HELPING THEM', tone: 'alarm' } as Line] : []),
      { label: 'ROUNDS', value: role.roundPlan.map((k) => k.toUpperCase()).join(' / ') },
      { label: 'EACH ROUND', value: 'ANSWER > GALLERY > MEETING > VOTE' },
      { label: 'OBJECTIVE', value: ais === 1 ? 'FIND THE AI AND VOTE IT OUT' : 'FIND BOTH AIS AND VOTE THEM OUT', tone: 'accent' },
    ];
  });

  /** The lines that have started decoding, with their text scrambled until resolved. */
  protected readonly shown = computed(() => {
    const end = this.scanEnd();
    if (end === null) return [];
    const frame = this.frame();
    return this.lines()
      .map((line, i) => {
        const start = end + i * LINE_GAP;
        if (frame < start) return null;
        const resolved = Math.floor((frame - start) * CHARS_PER_FRAME);
        return { ...line, text: scramble(line.value, resolved), done: resolved >= line.value.length };
      })
      .filter((l) => l !== null);
  });

  protected readonly done = computed(() => {
    const shown = this.shown();
    return shown.length > 0 && shown.length === this.lines().length && shown.every((l) => l.done);
  });

  /** Full text of the briefing for screen readers, which would otherwise hear the scrambled glyphs. */
  protected readonly summary = computed(() =>
    this.done() ? this.lines().map((l) => `${l.label.toLowerCase()}: ${l.value.toLowerCase()}.`).join(' ') : '',
  );

  protected readonly tip = computed(() =>
    this.isTraitor()
      ? "Nobody knows you're the traitor. Blend in, never vote out your AI, and push suspicion onto real players: +100 every time a human gets ejected."
      : 'Each round: answer the prompt, study everyone\'s entries, argue in the meeting, then vote for who you think is the AI.',
  );

  protected readonly ready = computed(() => this.me()?.hasSubmitted ?? false);
  protected readonly waitingOn = computed(() => this.game.room()?.players.filter((p) => !p.hasSubmitted).length ?? 0);

  constructor() {
    if (this.reducedMotion) {
      // No animation: show the whole briefing as soon as the role is known.
      this.scanEnd.set(0);
      this.frame.set(100_000);
      return;
    }

    this.sound.play('scan');
    const timer = setInterval(() => this.tick(), FRAME_MS);
    inject(DestroyRef).onDestroy(() => clearInterval(timer));
  }

  private tick() {
    if (this.done()) return;
    const frame = this.frame() + 1;
    this.frame.set(frame);

    const end = this.scanEnd();
    if (end === null) {
      if (frame >= SCAN_FRAMES && this.lines().length > 0) this.scanEnd.set(frame);
      return;
    }
    // A blip as each line starts decoding, and something ominous for the traitor's role line.
    const startedIndex = (frame - end) / LINE_GAP;
    const line = Number.isInteger(startedIndex) ? this.lines()[startedIndex] : undefined;
    if (line) this.sound.play(line.label === 'ROLE' && this.isTraitor() ? 'traitor' : 'decode');
  }
}

/** The first `resolved` characters of the text, then random glyphs (spaces stay spaces). */
function scramble(text: string, resolved: number) {
  if (resolved >= text.length) return text;
  let out = text.slice(0, resolved);
  for (let i = resolved; i < text.length; i++) {
    out += text[i] === ' ' ? ' ' : GLYPHS[Math.floor(Math.random() * GLYPHS.length)];
  }
  return out;
}
