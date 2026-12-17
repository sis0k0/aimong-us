# AImong Us

A web-based social deduction game: players complete creative activities, discuss in a live "emergency meeting", and vote to find the AI hiding among them.

## Structure

- `server/` ASP.NET Core (.NET 10) + SignalR game server. Holds all game state and drives phase timers; will run the AI player.
- `client/` Angular app (standalone components, signals). Talks to the server only through `core/game.service.ts`.
- `CLAUDE.md` game rules, architecture, conventions, deployment and the build plan for AI coding agents.
- `server/Dockerfile`, `firebase.json`, `.firebaserc` deployment config.

## What works so far

- Create or join a room with a 4-letter code, or share a join link (Copy link next to the code) that opens the game with the code filled in. The lobby is anonymous (no colors, unlabelled chat) because the AI only joins when the game starts; then everyone, AI included, is dealt a random crew color. Real names stay hidden.
- Host assignment and handover; the host starts the game (2+ players).
- Chat in the Lobby and during the Meeting only (the input is disabled in other phases).
- Server-timed rounds: Activity → Gallery → Meeting → Vote → Reveal, repeated for `MaxRounds`, then Game Over. The client shows a countdown.
- Round types rotate Draw, Write, Quiz. Draw: a canvas with colors, thin/thick pen, undo and clear (works with a finger); whatever is on the canvas when time runs out is entered even if the player never pressed Submit; the Gallery shows everyone's drawings. Write: a creative prompt. Quiz (a trivia question, checked leniently against accepted answers; +25 for a correct answer). The quiz helps catch an AI that's suspiciously right, or wrong, every time.
- Text activity: everyone answers the same prompt (editable until time's up). The phase ends early once everyone has answered. The Gallery shows all answers by color in shuffled order.
- Voting: one card per player showing their entry (drawing or answer), with Sus and Best buttons. Living players vote for who they think is the AI (or skip); everyone, including ghosts, can pick a best entry. Votes can be changed until time's up, and the phase ends early once everyone has voted.
- Reveal: the most-voted player is ejected and becomes a ghost. A tie, or skips matching the top count, ejects nobody. Shows vote counts and the best entry.
- Scoring: after each vote, each player privately sees their own points and running total. Everyone's scores stay hidden until Game Over, so nobody can work out who voted for the AI.
- Game over: when the AI is ejected or rounds run out. Real names, the traitor and a final leaderboard are revealed.
- Traitor: with 4 or more humans, one of them is secretly on the AIs' side. They know who the AIs are, try to get real players voted out (+100 each time), and win if an AI survives. Ejecting them just says "not an AI".
- Briefing: when the game starts, a pop-up scanner sweeps your visor, stamps on your role, then shows the AIs, the rounds and your goal one at a time. Round 1 starts once everyone presses "I'm ready".
- Sound effects for joins, phase changes, the last 5 seconds of a timer, sent answers and votes, chat messages, the reveal and the end of the game. Synthesized in the browser (no audio files); a mute button in the corner is remembered per browser.
- Color themes, each with a dark and a light version: Spaceship (default), Rainbow, MongoDB, Synthwave, Sunset, Ocean, Candy, Terminal, Spooky, Festive, Coffee, and one for each rainbow color. Pick one with the 🎨 button. Dark/light follows the device setting until you pick one with the sun/moon button. Both choices are remembered per browser.
- Animations: phases and entries pop in, the crew floats in the lobby, the timer pulses in the last 10 seconds, the reveal builds suspense, confetti when the crew catches every AI and a glitch when an AI survives. All off when the device asks for reduced motion.
- AI players: one per game, or two when 3 or more humans play (`Game:SecondAiFromHumans`). Everyone is told how many AIs there are; the crew wins by ejecting all of them. Each AI has its own color and a made-up name. It answers prompts, chats in the Meeting (with a typing indicator, like humans) and votes, using Gemini on Vertex AI. It copies the humans' writing style and acts at human-looking moments.

Not built yet: persistence, test bots, rejoining. See "Next steps" in `CLAUDE.md`.

## Prerequisites

- .NET 10 SDK
- Node.js 24 (the version is pinned in `.nvmrc`; run `nvm use` in the repo root). The current Angular CLI doesn't support Node 23.
- Google Cloud CLI (`gcloud`), for the AI player to use Gemini locally. Optional: without it, the AI uses canned answers.

No global Angular CLI is needed; `npm start` uses the project's own copy.

## Run it

### Server

1. **Google Cloud sign-in (once per machine)**, so the AI player can use Gemini. Use an account that has access to the `aimong-us-hack` project. Skip this if you're happy with canned AI answers (see below).

   ```bash
   gcloud auth application-default login
   gcloud auth application-default set-quota-project aimong-us-hack
   ```

   The second command bills and rate-limits your local LLM calls to `aimong-us-hack`. Without it, they go to whatever project your local credentials were last set up with; if Vertex AI isn't enabled there, the AI silently falls back to canned answers.

2. **Start the server**, from the repo root:

   ```bash
   cd server
   dotnet run
   ```

   It listens on http://localhost:5080 (health check: http://localhost:5080/health). Local runs use short phase timers (see [Phase timers](#phase-timers)).

3. **Check the AI is using Gemini.** Play a round: if the server logs `Vertex AI is unavailable` or `LLM call failed`, the AI is on canned answers. Re-run step 1, or check that your account can use Vertex AI in `aimong-us-hack`.

To run without any LLM calls (for example, smoke tests, or to avoid billed calls), turn it off:

```bash
Llm__Enabled=false dotnet run
```

### Client

In a second terminal:

```bash
nvm use
cd client
npm install   # first time only
npm start
```

Open http://localhost:4200 in two browser windows, create a room in one and join it from the other.

## Phase timers

Phase lengths and the number of rounds live under `Game` in `server/appsettings.json`:

| Setting | Default | Development |
| --- | --- | --- |
| `MaxRounds` | 3 | 3 |
| `ActivitySeconds` | 75 | 20 |
| `DrawSeconds` | 105 | 40 |
| `GallerySeconds` | 15 | 5 |
| `MeetingSeconds` | 50 | 25 |
| `VoteSeconds` | 30 | 20 |
| `RevealSeconds` | 8 | 5 |

`dotnet run` uses the Development environment, so `appsettings.Development.json` applies the short timers locally. To override one for a single run, use an environment variable with a double underscore:

```bash
Game__MeetingSeconds=30 dotnet run
```

## AI player and Google Cloud

The AI calls Gemini through Vertex AI using Application Default Credentials, so there's no API key. Settings live under `Llm` in `server/appsettings.json` (`ProjectId`, `Location`, `Model`, `Enabled`).

- **Locally**, to use the real LLM: sign in with Application Default Credentials and set the quota project, as described in [Run it](#server).
- **Without Google credentials**, or with `Llm__Enabled=false`, the AI still plays using canned answers, so the game never stalls.
- **On Cloud Run**, the service account needs the Vertex AI User role (`roles/aiplatform.user`).

## Deployment

The game is live at https://aimong-us-hack.web.app (server on Cloud Run, client on Firebase Hosting). The client's production hub URL is in `client/src/environments/environment.ts`; `npm start` uses `environment.development.ts` (localhost). Redeploy commands are in `CLAUDE.md` under "Deployment".

## Tests

```bash
cd client
npm test
```
