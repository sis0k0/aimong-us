import { Component, computed, inject } from '@angular/core';
import { CREW_COLORS } from '../core/crew-colors';
import { GameService } from '../core/game.service';
import { DrawingView } from './drawing-view';

@Component({
  selector: 'app-reveal',
  imports: [DrawingView],
  templateUrl: './reveal.html',
  styleUrl: './round.css',
})
export class Reveal {
  protected readonly game = inject(GameService);
  protected readonly colors = CREW_COLORS;

  protected readonly reveal = computed(() => this.game.room()?.reveal ?? null);

  protected readonly ejectedColor = computed(() => {
    const id = this.reveal()?.ejectedPlayerId;
    return id ? this.colorOf(id) : null;
  });

  /** Entries that got the most best-entry votes (several if tied). */
  protected readonly bestEntries = computed(() => {
    const room = this.game.room();
    const votes = this.reveal()?.bestEntryVotes ?? [];
    if (!room || votes.length === 0) return [];
    const top = votes[0].votes;
    const ids = new Set(votes.filter((v) => v.votes === top).map((v) => v.id));
    return room.entries.filter((e) => ids.has(e.id)).map((e) => ({ ...e, votes: top }));
  });

  protected colorOf(playerId: string) {
    return this.game.room()?.players.find((p) => p.id === playerId)?.color ?? null;
  }
}
