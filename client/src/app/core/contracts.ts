// Keep in sync with server/Contracts/Messages.cs.

/** What players do in a round's Activity phase. */
export type ActivityKind = 'Draw' | 'Write' | 'Quiz';

/** One pen stroke. Points are flattened [x0, y0, x1, y1, ...] on a 1000 x 750 canvas, origin top-left. */
export interface Stroke {
  color: string;
  width: number;
  points: number[];
}

export interface Drawing {
  strokes: Stroke[];
}

export type GamePhase = 'Lobby' | 'Briefing' | 'Activity' | 'Gallery' | 'Meeting' | 'Vote' | 'Reveal' | 'GameOver';

/** A human's secret role. The traitor is on the AIs' side. */
export type PlayerRole = 'Crew' | 'Traitor';

export interface Player {
  id: string;
  /** Null in the Lobby: colors are dealt to everyone, AIs included, when the game starts. */
  color: string | null;
  /** Only true in the Lobby and at Game Over; the host is always human. */
  isHost: boolean;
  isGhost: boolean;
  /** True once the player has acted in the current phase: answered in Activity, voted in Vote. */
  hasSubmitted: boolean;
}

/** An answer shown in the Gallery. Look up the player's color by playerId. */
export interface Entry {
  id: string;
  playerId: string;
  /** The answer; empty for drawings. */
  text: string;
  /** Draw rounds only. */
  drawing: Drawing | null;
  /** Quiz rounds only: whether the answer was right. Null otherwise. */
  isCorrect: boolean | null;
}

export interface RoomState {
  code: string;
  phase: GamePhase;
  round: number;
  phaseEndsAt: string | null;
  /** Server clock when this state was sent; used to correct for client clock skew. */
  serverNow: string;
  players: Player[];
  /** How many AIs this game has (public, like an impostor count); 0 in the Lobby. */
  aiCount: number;
  /** AIs not yet ejected. */
  aisRemaining: number;
  /** Whether one human is secretly on the AIs' side. Public, like aiCount; false in the Lobby. */
  hasTraitor: boolean;
  /** Current round's activity; null in the Lobby. */
  kind: ActivityKind | null;
  /** Current round's prompt; null in the Lobby. */
  prompt: string | null;
  /** Quiz rounds only, once the Gallery opens. */
  quizAnswer: string | null;
  /** Empty until the Gallery opens. */
  entries: Entry[];
  /** The last vote's outcome; set in Reveal and GameOver. */
  reveal: Reveal | null;
  /** Set only in GameOver. */
  gameOver: GameOver | null;
}

export interface VoteCount {
  id: string;
  votes: number;
}

/** Outcome of a round's vote. ejectedPlayerId is null when nobody was ejected (tie or skips won). */
export interface Reveal {
  ejectedPlayerId: string | null;
  ejectedWasAi: boolean;
  /** Votes per player id, most first. */
  suspectVotes: VoteCount[];
  skips: number;
  /** Votes per entry id, most first. */
  bestEntryVotes: VoteCount[];
}

/** Real names and the AI's identity. Only ever sent once the game has ended. */
export interface UnmaskedPlayer {
  id: string;
  color: string;
  realName: string;
  isAi: boolean;
  isTraitor: boolean;
  score: number;
}

export interface GameOver {
  /** How many AIs were ejected. The crew wins when this equals aiCount. */
  aisCaught: number;
  aiCount: number;
  /** Sorted by score, highest first. */
  players: UnmaskedPlayer[];
}

export interface ScoreLine {
  reason: string;
  points: number;
}

/** Sent privately to each player at Reveal. Scores stay hidden from others until Game Over. */
export interface MyScore {
  total: number;
  thisRound: ScoreLine[];
}

export interface ChatMessage {
  playerId: string;
  /** Null for Lobby messages, which are anonymous. */
  color: string | null;
  text: string;
  sentAt: string;
}

/** Sent privately to each human when the game starts (the Briefing). */
export interface MyRole {
  role: PlayerRole;
  /** The AIs' colors. Only filled in for the traitor; empty for the crew. */
  aiColors: string[];
  /** The activity of each round, in order. */
  roundPlan: ActivityKind[];
}

export interface JoinResult {
  roomCode: string;
  playerId: string;
}
