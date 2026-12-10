// Keep in sync with server/Contracts/Messages.cs.

export type GamePhase = 'Lobby' | 'Activity' | 'Gallery' | 'Meeting' | 'Vote' | 'Reveal' | 'GameOver';

export interface Player {
  id: string;
  color: string;
  isHost: boolean;
  isGhost: boolean;
  /** True once the player has answered during the current Activity. */
  hasSubmitted: boolean;
}

/** An answer shown in the Gallery. Look up the player's color by playerId. */
export interface Entry {
  id: string;
  playerId: string;
  text: string;
}

export interface RoomState {
  code: string;
  phase: GamePhase;
  round: number;
  phaseEndsAt: string | null;
  /** Server clock when this state was sent; used to correct for client clock skew. */
  serverNow: string;
  players: Player[];
  /** Current round's prompt; null in the Lobby. */
  prompt: string | null;
  /** Empty until the Gallery opens. */
  entries: Entry[];
}

export interface ChatMessage {
  playerId: string;
  color: string;
  text: string;
  sentAt: string;
}

export interface JoinResult {
  roomCode: string;
  playerId: string;
}
