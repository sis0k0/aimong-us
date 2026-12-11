import { Component, computed, inject, signal } from '@angular/core';
import { CREW_COLORS } from '../core/crew-colors';
import { GameService } from '../core/game.service';
import { DrawingView } from './drawing-view';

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

  protected readonly suspects = computed(
    () => this.game.room()?.players.filter((p) => !p.isGhost && p.id !== this.game.playerId()) ?? [],
  );

  protected readonly entries = computed(
    () => this.game.room()?.entries.filter((e) => e.playerId !== this.game.playerId()) ?? [],
  );

  protected readonly canSubmit = computed(() =>
    this.isGhost() ? this.bestEntry() !== null : this.suspect() !== null,
  );

  protected colorOf(playerId: string) {
    return this.game.room()?.players.find((p) => p.id === playerId)?.color ?? null;
  }

  protected submit() {
    const suspect = this.suspect();
    return this.game.castVote(this.isGhost() || suspect === 'skip' ? null : suspect, this.bestEntry());
  }
}
