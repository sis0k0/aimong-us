import { Component, computed, inject } from '@angular/core';
import { CREW_COLORS } from '../core/crew-colors';
import { GameService } from '../core/game.service';

@Component({
  selector: 'app-game-over',
  templateUrl: './game-over.html',
  styleUrl: './round.css',
})
export class GameOver {
  protected readonly game = inject(GameService);
  protected readonly colors = CREW_COLORS;

  protected readonly result = computed(() => this.game.room()?.gameOver ?? null);
  protected readonly traitor = computed(() => this.result()?.players.find((p) => p.isTraitor) ?? null);

  /** Made once, so later room updates don't reshuffle pieces mid-fall. */
  protected readonly confetti = makeConfetti(80);
}

const CONFETTI_COLORS = ['#e5484d', '#f76b15', '#ffc53d', '#30a46c', '#3e63dd', '#8e4ec6', '#ff8fd0', '#ffffff'];

function makeConfetti(count: number) {
  const r = (min: number, max: number) => min + Math.random() * (max - min);
  return Array.from({ length: count }, () => ({
    x: r(0, 100),
    color: CONFETTI_COLORS[Math.floor(Math.random() * CONFETTI_COLORS.length)],
    w: r(6, 10),
    h: r(10, 16),
    delay: r(0, 0.9),
    duration: r(2.4, 4),
    drift: r(-90, 90),
    spin: r(360, 1080) * (Math.random() < 0.5 ? -1 : 1),
  }));
}
