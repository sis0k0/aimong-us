import { Injectable, effect, inject } from '@angular/core';
import { GamePhase } from './contracts';
import { GameService } from './game.service';
import { SoundService } from './sound.service';

const PHASE_SOUNDS: Partial<Record<GamePhase, 'activity' | 'gallery' | 'meeting' | 'vote'>> = {
  Activity: 'activity',
  Gallery: 'gallery',
  Meeting: 'meeting',
  Vote: 'vote',
};
const TICKING_PHASES: GamePhase[] = ['Activity', 'Meeting', 'Vote'];

/** Watches game state and plays the matching sound effects. Created once by the root component. */
@Injectable({ providedIn: 'root' })
export class GameSounds {
  private readonly game = inject(GameService);
  private readonly sound = inject(SoundService);

  private phaseKey = '';
  private playerCount = 0;
  private chatCount = 0;
  private lastTick: number | null = null;
  private submitted = false;

  constructor() {
    effect(() => {
      const room = this.game.room();
      if (!room) {
        this.phaseKey = '';
        return;
      }

      // Phase changes.
      const key = `${room.round}:${room.phase}`;
      if (key !== this.phaseKey) {
        const first = this.phaseKey === '';
        this.phaseKey = key;
        this.submitted = false;
        if (!first) this.onPhase(room.phase);
      }

      // Someone joined the lobby.
      if (room.phase === 'Lobby' && room.players.length > this.playerCount && this.playerCount > 0) this.sound.play('join');
      this.playerCount = room.players.length;

      // Your own answer or vote went through.
      const mine = this.game.me()?.hasSubmitted ?? false;
      if (mine && !this.submitted) this.sound.play('sent');
      this.submitted = mine;
    });

    effect(() => {
      const chat = this.game.chat();
      const newOnes = chat.slice(this.chatCount);
      this.chatCount = chat.length;
      if (newOnes.some((m) => m.playerId !== this.game.playerId())) this.sound.play('chat');
    });

    effect(() => {
      const secs = this.game.secondsLeft();
      const phase = this.game.room()?.phase;
      if (secs !== null && secs > 0 && secs <= 5 && phase && TICKING_PHASES.includes(phase) && secs !== this.lastTick) {
        this.sound.play('tick');
      }
      this.lastTick = secs;
    });
  }

  private onPhase(phase: GamePhase) {
    const room = this.game.room()!;
    if (phase === 'Reveal') {
      this.sound.play(room.reveal?.ejectedPlayerId ? 'ejected' : 'nobodyEjected');
    } else if (phase === 'GameOver') {
      this.sound.play(room.gameOver && room.gameOver.aisCaught === room.gameOver.aiCount ? 'aiCaught' : 'aiSurvived');
    } else if (PHASE_SOUNDS[phase]) {
      this.sound.play(PHASE_SOUNDS[phase]!);
    }
  }
}
