import { Component, computed, inject, signal } from '@angular/core';
import { GameService } from '../core/game.service';

@Component({
  selector: 'app-activity',
  templateUrl: './activity.html',
  styleUrl: './round.css',
})
export class Activity {
  protected readonly game = inject(GameService);
  protected readonly maxLength = 200;

  protected readonly draft = signal('');

  protected readonly isQuiz = computed(() => this.game.room()?.kind === 'Quiz');
  protected readonly kindLabel = computed(() => (this.isQuiz() ? 'Quiz' : 'Write'));

  protected readonly submitted = computed(
    () => this.game.room()?.players.find((p) => p.id === this.game.playerId())?.hasSubmitted ?? false,
  );

  protected readonly waitingOn = computed(() => this.game.room()?.players.filter((p) => !p.hasSubmitted).length ?? 0);

  protected async submit(event: Event) {
    event.preventDefault();
    const text = this.draft().trim();
    if (text) await this.game.submitEntry(text);
  }

  protected value(event: Event) {
    return (event.target as HTMLTextAreaElement).value;
  }
}
