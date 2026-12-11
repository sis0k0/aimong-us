import { Component, computed, effect, inject, signal, untracked } from '@angular/core';
import { Stroke } from '../core/contracts';
import { GameService } from '../core/game.service';
import { DrawPad } from './draw-pad';

@Component({
  selector: 'app-activity',
  imports: [DrawPad],
  templateUrl: './activity.html',
  styleUrl: './round.css',
})
export class Activity {
  protected readonly game = inject(GameService);
  protected readonly maxLength = 200;

  protected readonly draft = signal('');
  protected readonly strokes = signal<Stroke[]>([]);

  protected readonly kind = computed(() => this.game.room()?.kind ?? 'Write');

  protected readonly submitted = computed(
    () => this.game.room()?.players.find((p) => p.id === this.game.playerId())?.hasSubmitted ?? false,
  );

  protected readonly waitingOn = computed(() => this.game.room()?.players.filter((p) => !p.hasSubmitted).length ?? 0);

  constructor() {
    // Autosave the canvas after every stroke, undo or clear, so the drawing still counts if time
    // runs out before the player presses Submit.
    effect(() => {
      const strokes = this.strokes();
      if (this.kind() !== 'Draw') return;
      untracked(() => this.game.saveDrawingDraft({ strokes }));
    });
  }

  protected async submit(event: Event) {
    event.preventDefault();
    const text = this.draft().trim();
    if (text) await this.game.submitEntry(text);
  }

  protected submitDrawing() {
    const strokes = this.strokes();
    if (strokes.length > 0) return this.game.submitDrawing({ strokes });
    return undefined;
  }

  protected value(event: Event) {
    return (event.target as HTMLTextAreaElement).value;
  }
}
