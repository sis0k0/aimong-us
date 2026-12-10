import { Injectable, signal } from '@angular/core';
import * as signalR from '@microsoft/signalr';
import { environment } from '../../environments/environment';
import { ChatMessage, JoinResult, RoomState } from './contracts';

const HUB_URL = environment.hubUrl;

@Injectable({ providedIn: 'root' })
export class GameService {
  readonly room = signal<RoomState | null>(null);
  readonly playerId = signal<string | null>(null);
  readonly chat = signal<ChatMessage[]>([]);
  readonly error = signal<string | null>(null);

  private readonly connection = new signalR.HubConnectionBuilder()
    .withUrl(HUB_URL)
    .build();

  constructor() {
    this.connection.on('RoomUpdated', (state: RoomState) => this.room.set(state));
    this.connection.on('ChatMessage', (message: ChatMessage) => this.chat.update((c) => [...c, message]));
    this.connection.onclose(() => {
      this.room.set(null);
      this.playerId.set(null);
      this.chat.set([]);
      this.error.set('Lost connection to the server. Join the room again.');
    });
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

  sendChat(text: string) {
    return this.call(() => this.connection.invoke('SendChat', text));
  }

  private async join(invoke: () => Promise<JoinResult>) {
    const result = await this.call(async () => {
      await this.ensureConnected();
      this.chat.set([]);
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
