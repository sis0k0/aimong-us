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
/** Pause after the stamp before the first step appears. */
const AFTER_STAMP = 22;
/** Time each step gets on its own before the next one appears (~1.6s), so there's one thing to read at a time. */
const STEP_GAP = 40;

const SCAN_QUIPS = [
  'Checking for a pulse…',
  'Counting fingers…',
  'Sniffing for silicon…',
  'Asking it to click all the traffic lights…',
  'Measuring typo levels…',
];

const ROUND_ICONS: Record<ActivityKind, string> = { Draw: '🎨', Write: '✍️', Quiz: '🧠' };

/** One short thing to take in. Steps appear one at a time. */
interface Step {
  icon: string;
  text: string;
  /** A smaller second line. */
  sub?: string;
  tone?: 'alarm' | 'accent';
  /** Crew colors to show as visors after the text. */
  visors?: string[];
  /** Shown as icon chips. */
  rounds?: ActivityKind[];
}

/**
 * The start-of-game briefing, shown as a modal that takes over the screen: a scanner sweeps your
 * visor, your role is stamped on, then a few short steps (the AIs, the rounds, the goal) appear one
 * at a time.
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

  protected readonly steps = computed<Step[]>(() => {
    const role = this.game.myRole();
    const room = this.game.room();
    if (!role || !room) return [];

    const ais = room.aiCount;
    const rounds: Step = { icon: '🔁', text: `${role.roundPlan.length} rounds`, rounds: role.roundPlan, sub: 'Each one: answer, chat, vote' };
    if (role.role === 'Traitor') {
      return [
        { icon: '🤖', text: ais === 1 ? 'Your AI:' : 'Your AIs:', visors: role.aiColors, tone: 'alarm' },
        rounds,
        { icon: '🎯', text: 'Keep them alive. Frame the humans.', sub: '+100 every time a human gets voted out', tone: 'alarm' },
      ];
    }
    return [
      { icon: '🤖', text: ais === 1 ? '1 AI is hiding among you' : `${ais} AIs are hiding among you`, tone: 'alarm' },
      ...(room.hasTraitor ? [{ icon: '🕵️', text: '1 human is secretly helping them', tone: 'alarm' } as Step] : []),
      rounds,
      { icon: '🎯', text: ais === 1 ? 'Find the AI and vote it out' : 'Find the AIs and vote them out', tone: 'accent' },
    ];
  });

  /** How many steps are showing so far. */
  private readonly shownCount = computed(() => {
    const stamp = this.stampAt();
    if (stamp === null) return 0;
    const elapsed = this.frame() - stamp - AFTER_STAMP;
    return elapsed < 0 ? 0 : Math.min(this.steps().length, Math.floor(elapsed / STEP_GAP) + 1);
  });

  protected readonly shown = computed(() => this.steps().slice(0, this.shownCount()));
  /** The Ready button appears a beat after the last step. */
  protected readonly done = computed(() => {
    const stamp = this.stampAt();
    const total = this.steps().length;
    return stamp !== null && total > 0 && this.frame() - stamp - AFTER_STAMP >= (total - 1) * STEP_GAP + 20;
  });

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
      if (frame >= SCAN_FRAMES && this.steps().length > 0) {
        this.stampAt.set(frame);
        this.sound.play(this.isTraitor() ? 'traitor' : 'stamp');
      }
      return;
    }
    // A blip as each step appears.
    const index = (frame - stamp - AFTER_STAMP) / STEP_GAP;
    if (Number.isInteger(index) && this.steps()[index]) this.sound.play('decode');
  }
}
