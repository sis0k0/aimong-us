# AImong Us: guide for AI coding agents

AImong Us is a web-based multiplayer social deduction game built for a hackathon. Players complete short creative activities, discuss in a live chat, and vote to find the AI secretly posing as a player. The team does not write code by hand: agents write it, humans review and steer. Keep changes small, explain them, and leave the app runnable after every step.

## Game rules

- Every player gets a random crew color per game (Red, Blue, Lime...). Real names stay hidden from other players until the game ends.
- The Lobby is anonymous: only humans are there (AIs join at `Start`), so anything identifying shown in the Lobby would mark someone as human. Colors are dealt to everyone, AIs included, in `GameRoom.Start`; before that `PlayerDto.Color` and Lobby `ChatMessageDto.Color` are null. `PlayerDto.IsHost` is only true in Lobby and GameOver, since the host is always human.
- Each round runs: `Activity` (everyone answers the same prompt on a timer) → `Gallery` (all entries shown) → `Meeting` (timed live chat to accuse and defend) → `Vote` (vote for the AI and for the best entry) → `Reveal` (most-voted player is ejected, points awarded). Repeat until the AI is ejected or rounds run out, then `GameOver`.
- Ejected humans become ghosts: they still vote for best entry, not for the AI.
- Scoring: humans score for voting for the AI (bonus for first to name it in chat); everyone scores per best-entry vote; the AI scores per human who votes for someone else and per round survived; a wrongly ejected human gets a small bonus.
- Activity types: draw, write (rhyme, caption), personal questions, group-aware prompts, hot seat.
- One AI per game, or two when there are `Game:SecondAiFromHumans` (default 3) or more humans. The AI count is public (`RoomStateDto.AiCount`, `AisRemaining`). The crew wins when every AI is ejected; an ejected AI goes silent and stops counting toward "everyone has acted". At most `MaxPlayers - MaxAis` (8) humans.
- Traitor: with `Game:TraitorFromHumans` (default 4) or more humans, one random human is secretly on the AIs' side (`Player.IsTraitor`). Only they learn the AIs' colors; the AIs know who they are (`AiView.TraitorId`/`TraitorColor`), never vote for them and are told not to accuse them. Whether a traitor exists is public (`RoomStateDto.HasTraitor`); who it is stays secret until `GameOverDto` (`UnmaskedPlayerDto.IsTraitor`). Ejecting the traitor reads "not an AI", like any human. The traitor wins with the AIs and scores only +100 per honest human ejected (plus the shared best-entry points); their votes and chat don't earn crew points or count as "fooled" for the AIs.
- Briefing: `GamePhase.Briefing` sits between Lobby and round 1 (`BriefingSeconds`, ends early once everyone calls `Ready()`; AIs press Ready after a human-like delay). At `StartGame` the hub sends each human a private `RoleAssigned(MyRoleDto)` with their role, the AI colors (traitor only) and the round plan. Client: `round/briefing` is a modal `<dialog>` (showModal, Escape blocked) that stays up until the phase ends: scanner sweep with joke status lines, a role stamp (confetti for crew, red flash and glitch for the traitor), then a few short steps (AIs, rounds, goal) appear one at a time, ~1.6s apart, then Ready and a row of everyone's visors lighting up as they get ready. Respects reduced motion.

## AI player

- Runs on the server as a background service and acts through the same game methods as a human, so clients can't tell it apart.
- Never submits instantly: random human-like delays and a typing indicator.
- Mimics the humans' style from their earlier entries and messages (lowercase, typos, short; never slang like "ngl" or "bro").
- Replies to about 1 in 3 chat messages, mostly when mentioned or accused.
- Drawings: ask the LLM for simple stroke paths as JSON, add jitter, render like hand drawing.
- LLM calls only happen on the server. Never send API keys to the client. Keep keys in user secrets or environment variables.

## Architecture

- `server/`: ASP.NET Core (.NET 10) + SignalR. Hub at `/hubs/game`, runs on http://localhost:5080.
  - `Contracts/Messages.cs`: DTOs, `GamePhase` enum and `IGameClient` (server-to-client events).
  - `Game/RoomManager.cs`: singleton holding all rooms in memory and connection → room mapping.
  - `Game/GameRoom.cs`: one room's state and rules. All mutations go through methods that lock `_gate`.
  - `Hubs/GameHub.cs`: client-to-server methods. Thin: validate input, call `GameRoom`, broadcast.
- `client/`: Angular (standalone components, signals, built-in control flow) on http://localhost:4200.
  - `core/contracts.ts`: TypeScript mirror of the server contracts.
  - `core/game.service.ts`: the only place that talks to SignalR; exposes state as signals.
- Database (planned): MongoDB Atlas via the official C# driver, behind a repository. Live state stays in memory; write to MongoDB at each phase change. Collections: `games` (players + embedded rounds with entries, votes, ejected), `prompts`, `players` (lifetime stats), `aiStats`.

## Conventions

- Contracts change in both `server/Contracts/Messages.cs` and `client/src/app/core/contracts.ts` in the same change.
- Enums go over the wire as strings, properties as camelCase.
- `PlayerDto` must never expose real names, `IsAi`, roles, or anything only humans have (host, Lobby colors) to clients. The only exceptions: `RevealDto.EjectedWasAi` (for the ejected player) and `GameOverDto`, sent only in `GameOver`.
- Rule violations throw `GameRuleException` in game code; the hub turns them into `HubException` so the message reaches the player.
- The server is the source of truth for phases and timers. Clients only render state and send actions.
- Commit after every working step.

## Deployment

GCP/Firebase project `aimong-us-hack`. Live at https://aimong-us-hack.web.app.

- Server: Cloud Run service `aimong-us-server` in `europe-west1` (https://aimong-us-server-770277822103.europe-west1.run.app). Max 1 instance with session affinity, because rooms live in memory. Allowed client origins come from `ClientOrigins__N` env vars. Redeploy from `server/`:
  `gcloud run deploy aimong-us-server --source . --project aimong-us-hack --region europe-west1`
- LLM: Gemini on Vertex AI via Application Default Credentials (no API key). The Cloud Run service account needs `roles/aiplatform.user`.
- Client: Firebase Hosting. The production hub URL is in `client/src/environments/environment.ts`; `ng serve` uses `environment.development.ts` (localhost). Redeploy from the repo root:
  `(cd client && npx ng build) && npx firebase-tools deploy --only hosting`

## Status

Done:
- Rooms: create and join by 4-letter code, random crew colors, host assignment and handover, lobby chat, host starts the game.
- Phase state machine: `PhaseTicker` (hosted service, 250ms) calls `GameRoom.Tick`, which advances Activity → Gallery → Meeting → Vote → Reveal and loops rounds until `MaxRounds`, then `GameOver`. `RoomStateDto.ServerNow` lets clients correct countdowns for clock skew.
- Chat: `GameRoom.AuthorizeChat` allows it only in Lobby and Meeting; the client disables the input otherwise. Ghosts can chat.
- Voting: `CastVote(suspectId, bestEntryId)`; null suspect = skip, ghosts must pass null. Ballots are editable and the phase ends early once everyone has voted. `TallyVotes` runs when Vote ends: a unique leader with more votes than skips is ejected (becomes a ghost); a tie or skip win ejects nobody. Ejecting the AI sets `AiEjected` and goes to `GameOver` after Reveal. `PlayerDto.HasSubmitted` means "acted this phase" (answered or voted).
- AI player: `GameRoom.Start` adds one or two AIs (`IsAi`, fake `ai:` connection id, random color and name). `Ai/AiPlayerService` steps one `AiBrain` per AI every 300ms using `GameRoom.GetAiViews()` (AIs not yet ejected) (only what a client could see, plus its own identity). It acts through `Game/GameActions`, the same code the hub uses, so its broadcasts look identical to a human's. Behaviour: answers at 35-80% of the Activity timer (or 2-6s after all humans have answered); replies to ~1 in 3 chat messages, divided by the number of AIs still in play (85% when its color is mentioned) with read and typing delays and `PlayerTyping` events; votes with the crowd (the most-mentioned human) at 30-75% of the Vote timer. `Ai/AiWriter` builds the Gemini prompts from recent human entries and chat and post-processes output (lowercase/periods to match the humans, occasional typo). If the LLM is off or failing, it falls back to `Prompts.Fallbacks` and canned chat lines.
- Scoring (`Game/Scoring.cs`, values as constants): +100 voted for the AI; +50 first human to name the AI's color in that round's chat; +25 per best-entry vote received (anyone); AI gets +25 per human suspect vote on someone else and +50 per round not ejected; +30 to a wrongly ejected human. Calculated in `TallyVotes` and added to `Player.Score`. Nobody sees any points during the game, not even their own: a private "+100 voted for the AI" or "+50 first to name the AI" would tell a player who the AI is. Totals appear only in `GameOverDto` (sorted).
- Sound effects: `core/sound.service.ts` synthesizes every sound with Web Audio (no files; keep them original, not copies of another game's sounds) and unlocks audio on the first click or key press. `core/game-sounds.ts` watches game signals and decides when to play them; it's created by the root `App`. Mute is kept in localStorage as a per-browser preference.
- Themes: two attributes on `<html>`: `data-mode` (dark/light) and `data-theme` (ids in `THEMES`). Colors are tokens on `:root` in `client/src/styles.css`; each theme overrides them for both modes (single-color themes only set `--hue` and share an oklch formula). An inline script in `index.html` sets both before Angular loads (no flash); `core/theme.service.ts` (`THEMES` list) and `core/theme-picker.ts` (native popover) change them and save to localStorage. To add a theme: add it to `THEMES`, the list in `index.html`, and a dark + light block in `styles.css`. Use the tokens, never hard-coded colors: `--accent`/`--accent-fill` for the main button, `--alarm` for the AI/errors, `--title`/`--title-fill` for the logo. Optional tokens for fonts (`--body-font`, `--title-font`, `--title-scale`...) and a page `--backdrop` (patterns, glows) default to off. Drawings stay on white paper in every theme.
- Animations: CSS only (no `@angular/animations`). Keyframes are global in `styles.css` (Angular renames keyframes defined in component CSS, so shared ones must stay global). Elements animate when added, so tracked `@for` items animate only when new; stagger with `[style.--i]="$index"`. The Reveal sequence (`stage-2`..`stage-4` in `round.css`) takes about 2.4s and must fit inside `RevealSeconds`. A global `prefers-reduced-motion` rule turns everything off; keep new motion compatible with it.
- Typing indicator: clients call `Typing()` (throttled to every 2s) while typing in chat, and the server sends `PlayerTyping` to everyone else. Humans need it too, so it doesn't give the AI away.
- `GameRoom.IsEmpty` ignores the AI. At most `MaxPlayers - 1` humans can join, leaving a slot for the AI.
- Drawing: Draw rounds use `SubmitDrawing(DrawingDto)`. Strokes are flattened int points on a 1000x750 canvas; `GameActions.Sanitize` clamps coordinates, limits size (`DrawingLimits`) and maps colors to the shared palette (`client/src/app/core/drawing.ts` must match). SignalR's max receive size is 256 KB to fit drawings. Unsubmitted drawings still count: the client calls `SaveDrawingDraft` after every stroke, undo or clear (no broadcast, doesn't count as acting, so it never ends the phase early); `Round.DrawingDrafts` holds the latest canvas per player, and `GameRoom.CommitDrawingDrafts` turns them into entries when the Activity ends. Submitting clears the draft, a later draft replaces the submitted drawing, and an empty draft never wipes a submitted one. Client: `round/draw-pad` (canvas, pointer events) and `round/drawing-view` (SVG) in Gallery, Vote and Reveal. The AI's `AiDoodler` asks Gemini for JSON strokes (JSON mode, 4000-token budget), then resamples and wobbles them to look finger-drawn; it falls back to built-in doodles (smiley, sun, house, stick figure, flower).
- Round types: `ActivityKind` (Draw, Write) alternates via `GameRoom.RoundOrder`. Prompts are typed lists in `Game/Prompts.cs` (`WritePrompt` with AI fallbacks). A Quiz round type was removed because it didn't play well; it's in git history before the "Remove quiz rounds" commit.
- AI chat strategy: each AI frames one living human per round (`AiWriter.PickScapegoat`, stable per AI and round, never the traitor). The chat prompt tells it to point at something specific in that player's answer, back up anyone already accusing them, and turn accusations against itself onto them. Canned fallback lines frame the scapegoat too.
- Text activity: `SubmitEntry` (editable until time's up; phase ends early once everyone has answered), Draw rounds get `DrawSeconds` (105s; 40s in development) instead of `ActivitySeconds`. Prompts from `Game/Prompts.cs`, rounds and entries kept in `GameRoom._rounds` for the whole game. Entries are hidden until Gallery, then shown shuffled.

## Dev notes

- Node 24 (`.nvmrc`). The current Angular CLI doesn't support Node 23. Use `npx ng ...`; there is no global CLI.
- `appsettings.Development.json` shortens phase timers; settings live under `Game` (`GameOptions`).
- Shared styles (theme variables, `.panel`, buttons, inputs, `.visor`, `.tag`) are in `client/src/styles.css`. Component CSS holds only that component's layout.
- Smoke tests should set `Llm__Enabled=false` so they don't make billed Vertex AI calls with the developer's gcloud credentials.
- When smoke-testing, run a separate server on port 5081 and stop it by PID. Port 5080 may be the human's own running server.
- Keep `README.md` up to date in the same commit as setup or feature changes.

## Next steps (in order)

1. Test-bot mode: fake human players for testing with one browser.
1. MongoDB persistence at phase changes.
1. Rejoin after a dropped connection (players are currently removed on disconnect).
