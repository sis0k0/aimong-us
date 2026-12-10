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
  protected readonly hasAi = computed(() => this.result()?.players.some((p) => p.isAi) ?? false);
}
