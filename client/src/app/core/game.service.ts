import { Injectable, computed, signal } from '@angular/core';
import * as signalR from '@microsoft/signalr';
import { environment } from '../../environments/environment';
import { ChatMessage, Drawing, JoinResult, MyRole, MyScore, RoomState } from './contracts';

const HUB_URL = environment.hubUrl;
/** How long a typing indicator stays up after the last typing event. */
const TYPING_SHOWN_MS = 3000;
/** Minimum gap between our own typing events. */
const TYPING_SEND_GAP_MS = 2000;

@Injectable({ providedIn: 'root' })
export class GameService {
  readonly room = signal<RoomState | null>(null);
  readonly playerId = signal<string | null>(null);
  readonly chat = signal<ChatMessage[]>([]);
  readonly error = signal<string | null>(null);
  /** Your own score, updated at each Reveal. Nobody else's score is known until Game Over. */
  readonly myScore = signal<MyScore | null>(null);
  /** Your secret role for this game. Null until the game starts. */
  readonly myRole = signal<MyRole | null>(null);

  /** Whole seconds left in the current phase, or null if the phase has no timer. */
  readonly secondsLeft = computed(() => {
    const endsAt = this.room()?.phaseEndsAt;
    if (!endsAt) return null;
    const serverNow = this.now() + this.clockOffset;
    return Math.max(0, Math.ceil((Date.parse(endsAt) - serverNow) / 1000));
  });

  /** The current player, or null if not in a room. */
  readonly me = computed(() => this.room()?.players.find((p) => p.id === this.playerId()) ?? null);

  /** Colors of other players typing in chat right now ("A crewmate" in the Lobby, before colors are dealt). */
  readonly typingColors = computed(() => {
    const now = this.now();
    const players = this.room()?.players ?? [];
    return Object.entries(this.typingUntil())
      .filter(([, until]) => until > now)
      .map(([id]) => {
        const player = players.find((p) => p.id === id);
        return player ? (player.color ?? 'A crewmate') : null;
      })
      .filter((c): c is string => !!c);
  });

  private readonly now = signal(Date.now());
  /** playerId -> local time until which they count as typing. */
  private readonly typingUntil = signal<Record<string, number>>({});
  private lastTypingSent = 0;
  /** Server time minus local time, measured on each RoomUpdated. */
  private clockOffset = 0;

  private readonly connection = new signalR.HubConnectionBuilder()
    .withUrl(HUB_URL)
    .build();

  constructor() {
    this.connection.on('RoomUpdated', (state: RoomState) => {
      this.clockOffset = Date.parse(state.serverNow) - Date.now();
      this.room.set(state);
    });
    this.connection.on('ChatMessage', (message: ChatMessage) => {
      this.chat.update((c) => [...c, message]);
      this.typingUntil.update(({ [message.playerId]: _, ...rest }) => rest);
    });
    this.connection.on('ScoreUpdated', (score: MyScore) => this.myScore.set(score));
    this.connection.on('RoleAssigned', (role: MyRole) => this.myRole.set(role));
    this.connection.on('PlayerTyping', (playerId: string) =>
      this.typingUntil.update((t) => ({ ...t, [playerId]: Date.now() + TYPING_SHOWN_MS })),
    );
    this.connection.onclose(() => {
      this.room.set(null);
      this.playerId.set(null);
      this.chat.set([]);
      this.myScore.set(null);
      this.myRole.set(null);
      this.error.set('Lost connection to the server. Join the room again.');
    });
    // Drives the countdown. Cheap enough to leave running for the app's lifetime.
    setInterval(() => this.now.set(Date.now()), 250);
  }

  createRoom(displayName: string) {
    return this.join(() => this.connection.invoke<JoinResult>('CreateRoom', displayName));
  }

  joinRoom(roomCode: string, displayName: string) {
    return this.join(() => this.connection.invoke<JoinResult>('JoinRoom', roomCode, displayName));
  }

  startGame() {
    return this.call(() => this.connection.invoke('StartGame'));
  }

  submitEntry(text: string) {
    return this.call(() => this.connection.invoke('SubmitEntry', text));
  }

  submitDrawing(drawing: Drawing) {
    return this.call(() => this.connection.invoke('SubmitDrawing', drawing));
  }

  /**
   * Autosaves the canvas without submitting it. If time runs out, the server enters the latest
   * draft for this player. Failures are ignored: it's a background save, not a player action.
   */
  saveDrawingDraft(drawing: Drawing) {
    if (this.connection.state !== signalR.HubConnectionState.Connected) return;
    this.connection.invoke('SaveDrawingDraft', drawing).catch(() => {});
  }

  /** suspectId null means skip (and is required for ghosts). */
  /** Done reading the Briefing. */
  ready() {
    return this.call(() => this.connection.invoke('Ready'));
  }

  castVote(suspectId: string | null, bestEntryId: string | null) {
    return this.call(() => this.connection.invoke('CastVote', suspectId, bestEntryId));
  }

  /** Call on every keystroke in chat; sends at most one event every couple of seconds. */
  typing() {
    const now = Date.now();
    if (now - this.lastTypingSent < TYPING_SEND_GAP_MS) return;
    this.lastTypingSent = now;
    this.connection.invoke('Typing').catch(() => {});
  }

  sendChat(text: string) {
    this.lastTypingSent = 0;
    return this.call(() => this.connection.invoke('SendChat', text));
  }

  private async join(invoke: () => Promise<JoinResult>) {
    const result = await this.call(async () => {
      await this.ensureConnected();
      this.chat.set([]);
      this.myScore.set(null);
      this.myRole.set(null);
      return invoke();
    });
    if (result) this.playerId.set(result.playerId);
  }

  private async ensureConnected() {
    if (this.connection.state === signalR.HubConnectionState.Disconnected) {
      await this.connection.start();
    }
  }

  private async call<T>(action: () => Promise<T>): Promise<T | null> {
    this.error.set(null);
    try {
      return await action();
    } catch (e) {
      const message = e instanceof Error ? e.message : String(e);
      // Server rule errors arrive as "...HubException: <message>".
      this.error.set(message.includes('HubException:') ? message.split('HubException:').pop()!.trim() : message);
      return null;
    }
  }
}
