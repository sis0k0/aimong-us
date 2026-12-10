// Keep in sync with server/Contracts/Messages.cs.

export type GamePhase = 'Lobby' | 'Activity' | 'Gallery' | 'Meeting' | 'Vote' | 'Reveal' | 'GameOver';

export interface Player {
  id: string;
  color: string;
  isHost: boolean;
  isGhost: boolean;
}

export interface RoomState {
  code: string;
  phase: GamePhase;
  round: number;
  phaseEndsAt: string | null;
  /** Server clock when this state was sent; used to correct for client clock skew. */
  serverNow: string;
  players: Player[];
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
