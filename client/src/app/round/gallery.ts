import { Component, inject } from '@angular/core';
import { CREW_COLORS } from '../core/crew-colors';
import { GameService } from '../core/game.service';

@Component({
  selector: 'app-gallery',
  templateUrl: './gallery.html',
  styleUrl: './round.css',
})
export class Gallery {
  protected readonly game = inject(GameService);
  protected readonly colors = CREW_COLORS;

  protected colorOf(playerId: string) {
    return this.game.room()?.players.find((p) => p.id === playerId)?.color ?? null;
  }
}
