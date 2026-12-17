import { Component, computed, inject, signal } from '@angular/core';
import { CREW_COLORS } from '../core/crew-colors';
import { GameService } from '../core/game.service';
import { SoundService } from '../core/sound.service';
import { ThemePicker } from '../core/theme-picker';
import { ThemeService } from '../core/theme.service';
import { Activity } from '../round/activity';
import { Briefing } from '../round/briefing';
import { Gallery } from '../round/gallery';
import { GameOver } from '../round/game-over';
import { Reveal } from '../round/reveal';
import { Vote } from '../round/vote';

@Component({
  selector: 'app-lobby',
  imports: [Briefing, Activity, Gallery, Vote, Reveal, GameOver, ThemePicker],
  templateUrl: './lobby.html',
  styleUrl: './lobby.css',
})
export class Lobby {
  protected readonly game = inject(GameService);
  protected readonly colors = CREW_COLORS;
  protected readonly sound = inject(SoundService);
  protected readonly theme = inject(ThemeService);

  protected readonly name = signal('');
  /** Room code from a shared join link (?code=ABCD), if any. */
  protected readonly invitedTo = signal(codeFromUrl());
  protected readonly code = signal(this.invitedTo() ?? '');
  protected readonly draft = signal('');

  protected readonly me = this.game.me;

  /** Mirrors the server rule so the input can be disabled; the server still enforces it. */
  protected readonly chatOpen = computed(() => {
    const phase = this.game.room()?.phase;
    return phase === 'Lobby' || phase === 'Meeting';
  });

  protected readonly canJoin = computed(() => this.name().trim().length > 0 && this.code().trim().length === 4);

  protected create() {
    return this.game.createRoom(this.name().trim());
  }

  protected join() {
    clearCodeFromUrl();
    return this.game.joinRoom(this.code().trim().toUpperCase(), this.name().trim());
  }

  /** Leaves the invite form for the normal create-or-join form. */
  protected notInvited() {
    clearCodeFromUrl();
    this.invitedTo.set(null);
    this.code.set('');
  }

  protected readonly copied = signal(false);
  private copiedTimer?: ReturnType<typeof setTimeout>;

  /** Copies a join link that opens the game with this room code filled in. */
  protected async copyLink(code: string) {
    try {
      await navigator.clipboard.writeText(`${location.origin}${location.pathname}?code=${code}`);
      this.copied.set(true);
      clearTimeout(this.copiedTimer);
      this.copiedTimer = setTimeout(() => this.copied.set(false), 1500);
    } catch {
      // Clipboard can be blocked (e.g. insecure context); the code is still on screen to read out.
    }
  }

  protected start() {
    return this.game.startGame();
  }

  protected async send(event: Event) {
    event.preventDefault();
    const text = this.draft().trim();
    if (!text || !this.chatOpen()) return;
    this.draft.set('');
    await this.game.sendChat(text);
  }

  protected value(event: Event) {
    return (event.target as HTMLInputElement).value;
  }
}

function codeFromUrl(): string | null {
  const code = new URLSearchParams(location.search).get('code')?.trim().toUpperCase() ?? '';
  return /^[A-Z]{4}$/.test(code) ? code : null;
}

/** Drops ?code= so a refresh or a copied address bar doesn't carry a stale invite. */
function clearCodeFromUrl() {
  if (location.search) history.replaceState(null, '', location.pathname);
}
