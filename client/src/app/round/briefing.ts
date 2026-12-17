import { Component, DestroyRef, ElementRef, afterNextRender, computed, inject, signal, viewChild } from '@angular/core';
import { ActivityKind } from '../core/contracts';
import { CREW_COLORS } from '../core/crew-colors';
import { GameService } from '../core/game.service';
import { SoundService } from '../core/sound.service';

/** One animation frame. Everything below is counted in frames. */
const FRAME_MS = 40;
/** How long the scanner sweeps before the role stamp lands (~2.8s). */
const SCAN_FRAMES = 70;
/** How long each joke scan message stays up. */
const QUIP_FRAMES = 14;
/** Pause after the stamp before the details start decoding. */
const AFTER_STAMP = 20;
/** Gap between detail lines starting. */
const LINE_GAP = 11;
/** Characters resolved per frame while a line decodes. */
const CHARS_PER_FRAME = 0.9;
const GLYPHS = '█▓▒░#%&@$*!?<>/=+';

const SCAN_QUIPS = [
  'Checking for a pulse…',
  'Counting fingers…',
  'Sniffing for silicon…',
  'Asking it to click all the traffic lights…',
  'Measuring typo levels…',
];

const ROUND_ICONS: Record<ActivityKind, string> = { Draw: '🎨', Write: '✍️', Quiz: '🧠' };

interface Line {
  label: string;
  /** Decoded text; empty for the rounds line, which shows chips instead. */
  value: string;
  tone?: 'alarm' | 'accent';
  /** Crew colors to show as visors once the line has decoded. */
  visors?: string[];
  rounds?: ActivityKind[];
}

/**
 * The start-of-game briefing, shown as a modal that takes over the screen: a scanner sweeps your
 * visor, your role is stamped on, then the AIs (traitor only), rounds and goal decode line by line.
 * Stays open until the phase ends, showing who's ready.
 */
@Component({
  selector: 'app-briefing',
  templateUrl: './briefing.html',
  styleUrl: './briefing.css',
})
export class Briefing {
  protected readonly game = inject(GameService);
  protected readonly colors = CREW_COLORS;
  protected readonly roundIcons = ROUND_ICONS;
  private readonly sound = inject(SoundService);
  private readonly dialog = viewChild.required<ElementRef<HTMLDialogElement>>('dialog');

  private readonly reducedMotion = matchMedia('(prefers-reduced-motion: reduce)').matches;
  private readonly frame = signal(0);
  /** Frame at which the stamp landed; null while still scanning (or waiting for the role to arrive). */
  private readonly stampAt = signal<number | null>(null);

  protected readonly me = this.game.me;
  protected readonly isTraitor = computed(() => this.game.myRole()?.role === 'Traitor');
  protected readonly scanning = computed(() => this.stampAt() === null);
  /** Holds just short of 100% until the server has sent this player's role. */
  protected readonly percent = computed(() =>
    this.scanning() ? Math.min(97, Math.floor((this.frame() / SCAN_FRAMES) * 100)) : 100,
  );
  protected readonly quip = computed(() => SCAN_QUIPS[Math.floor(this.frame() / QUIP_FRAMES) % SCAN_QUIPS.length]);

  /** Confetti for the crew's stamp, made once. */
  protected readonly confetti = Array.from({ length: 28 }, (_, i) => ({
    angle: (i / 28) * 360 + Math.random() * 12,
    distance: 90 + Math.random() * 110,
    color: ['#e5484d', '#ffc53d', '#30a46c', '#3e63dd', '#8e4ec6', '#ff8fd0'][i % 6],
    delay: Math.random() * 0.12,
  }));

  private readonly lines = computed<Line[]>(() => {
    const role = this.game.myRole();
    const color = this.me()?.color;
    const room = this.game.room();
    if (!role || !color || !room) return [];

    const ais = room.aiCount;
    const identity: Line = { label: 'IDENTITY', value: color.toUpperCase(), visors: [color] };
    const rounds: Line = { label: 'ROUNDS', value: '', rounds: role.roundPlan };
    const eachRound: Line = { label: 'EACH ROUND', value: 'ANSWER > GALLERY > MEETING > VOTE' };

    if (role.role === 'Traitor') {
      const aiNames = role.aiColors.map((c) => c.toUpperCase()).join(' + ');
      return [
        identity,
        { label: ais === 1 ? 'YOUR AI' : 'YOUR AIS', value: aiNames, tone: 'alarm', visors: role.aiColors },
        rounds,
        eachRound,
        { label: 'OBJECTIVE', value: `KEEP ${aiNames} ALIVE. FRAME THE HUMANS.`, tone: 'alarm' },
      ];
    }
    return [
      identity,
      { label: 'AI UNITS', value: `${ais} HIDDEN AMONG YOU`, tone: 'alarm' },
      ...(room.hasTraitor ? [{ label: 'WARNING', value: '1 HUMAN IS SECRETLY HELPING THEM', tone: 'alarm' } as Line] : []),
      rounds,
      eachRound,
      { label: 'OBJECTIVE', value: ais === 1 ? 'FIND THE AI AND VOTE IT OUT' : 'FIND BOTH AIS AND VOTE THEM OUT', tone: 'accent' },
    ];
  });

  /** The lines that have started, with text scrambled until resolved. */
  protected readonly shown = computed(() => {
    const stamp = this.stampAt();
    if (stamp === null) return [];
    const frame = this.frame();
    return this.lines()
      .map((line, i) => {
        const start = stamp + AFTER_STAMP + i * LINE_GAP;
        if (frame < start) return null;
        const resolved = Math.floor((frame - start) * CHARS_PER_FRAME);
        // The rounds line has no text to decode; give its chips a moment to pop in.
        const done = line.rounds ? frame - start >= 8 : resolved >= line.value.length;
        return { ...line, text: scramble(line.value, resolved), done };
      })
      .filter((l) => l !== null);
  });

  protected readonly done = computed(() => {
    const shown = this.shown();
    return shown.length > 0 && shown.length === this.lines().length && shown.every((l) => l.done);
  });

  /** Full text of the briefing for screen readers, which would otherwise hear the scrambled glyphs. */
  protected readonly summary = computed(() =>
    this.done()
      ? [
          `You're ${this.isTraitor() ? 'the traitor' : 'crew'}.`,
          ...this.lines().map((l) => `${l.label.toLowerCase()}: ${(l.rounds?.join(', ') ?? l.value).toLowerCase()}.`),
        ].join(' ')
      : '',
  );

  protected readonly tip = computed(() =>
    this.isTraitor()
      ? "Nobody knows you're the traitor. Blend in, never vote out your AI, and push suspicion onto real players: +100 every time a human gets ejected."
      : "Each round: answer the prompt, study everyone's entries, argue in the meeting, then vote for who you think is the AI.",
  );

  protected readonly ready = computed(() => this.me()?.hasSubmitted ?? false);
  protected readonly squad = computed(() => this.game.room()?.players ?? []);
  protected readonly readyCount = computed(() => this.squad().filter((p) => p.hasSubmitted).length);

  constructor() {
    afterNextRender(() => this.dialog().nativeElement.showModal());

    if (this.reducedMotion) {
      // No animation: show the whole briefing as soon as the role is known.
      this.stampAt.set(0);
      this.frame.set(100_000);
      return;
    }

    this.sound.play('scan');
    const timer = setInterval(() => this.tick(), FRAME_MS);
    inject(DestroyRef).onDestroy(() => clearInterval(timer));
  }

  /** Escape shouldn't close the briefing; it closes by itself when round 1 starts. */
  protected cancel(event: Event) {
    event.preventDefault();
  }

  private tick() {
    if (this.done()) return;
    const frame = this.frame() + 1;
    this.frame.set(frame);

    const stamp = this.stampAt();
    if (stamp === null) {
      if (frame >= SCAN_FRAMES && this.lines().length > 0) {
        this.stampAt.set(frame);
        this.sound.play(this.isTraitor() ? 'traitor' : 'stamp');
      }
      return;
    }
    // A blip as each detail line starts.
    const index = (frame - stamp - AFTER_STAMP) / LINE_GAP;
    if (Number.isInteger(index) && this.lines()[index]) this.sound.play('decode');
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
