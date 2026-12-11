import { Component, computed, inject, signal } from '@angular/core';
import { Entry, Player } from '../core/contracts';
import { CREW_COLORS } from '../core/crew-colors';
import { GameService } from '../core/game.service';
import { DrawingView } from './drawing-view';

interface VoteCard {
  key: string;
  /** Null if the player didn't answer this round. */
  entry: Entry | null;
  /** Null if the entry's author left the game. */
  player: Player | null;
}

@Component({
  selector: 'app-vote',
  imports: [DrawingView],
  templateUrl: './vote.html',
  styleUrl: './round.css',
})
export class Vote {
  protected readonly game = inject(GameService);
  protected readonly colors = CREW_COLORS;

  /** Player id, 'skip', or null for not chosen yet. */
  protected readonly suspect = signal<string | null>(null);
  protected readonly bestEntry = signal<string | null>(null);

  protected readonly isGhost = computed(() => this.game.me()?.isGhost ?? false);
  protected readonly voted = computed(() => this.game.me()?.hasSubmitted ?? false);

  /**
   * One card per other player, showing their entry next to the Sus and Best buttons. Entries come
   * first in Gallery order, then living players who didn't answer (they can still be voted sus),
   * and entries from players who left (Best only).
   */
  protected readonly cards = computed<VoteCard[]>(() => {
    const room = this.game.room();
    if (!room) return [];
    const others = room.players.filter((p) => p.id !== this.game.playerId());
    const withEntry: VoteCard[] = room.entries
      .filter((e) => e.playerId !== this.game.playerId())
      .map((e) => ({ key: e.id, entry: e, player: others.find((p) => p.id === e.playerId) ?? null }));
    const withoutEntry: VoteCard[] = this.isGhost()
      ? []
      : others
          .filter((p) => !p.isGhost && !room.entries.some((e) => e.playerId === p.id))
          .map((p) => ({ key: p.id, entry: null, player: p }));
    return [...withEntry, ...withoutEntry];
  });

  protected readonly canSubmit = computed(() =>
    this.isGhost() ? this.bestEntry() !== null : this.suspect() !== null,
  );

  protected submit() {
    const suspect = this.suspect();
    return this.game.castVote(this.isGhost() || suspect === 'skip' ? null : suspect, this.bestEntry());
  }
}
