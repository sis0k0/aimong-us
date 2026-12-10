# AImong Us

A web-based social deduction game: players complete creative activities, discuss in a live "emergency meeting", and vote to find the AI hiding among them.

## Structure

- `server/` ASP.NET Core + SignalR game server (holds all game state, will run the AI player)
- `client/` Angular app (created in step 2 below)
- `client-starter/` lobby and SignalR service files to copy into the Angular app
- `CLAUDE.md` project spec and conventions for AI coding agents

## Prerequisites

- .NET 10 SDK
- Node.js LTS and the Angular CLI (`npm i -g @angular/cli`)

## 1. Run the server

```bash
cd server
dotnet run
```

The server listens on http://localhost:5080. Check http://localhost:5080/health.

## 2. Create the Angular client (one time)

From the repo root:

```bash
ng new client --style=css --ssr=false --skip-git
cd client
npm install @microsoft/signalr
```

Then copy the starter files in and remove the starter folder:

```bash
cp -r ../client-starter/src/app/* src/app/
rm -rf ../client-starter
```

Finally, show the lobby: in `src/app/app.ts` add `Lobby` (from `./lobby/lobby`) to the component's `imports`, and replace the contents of `src/app/app.html` with `<app-lobby />`.

(Or ask your coding agent to do step 2; the instructions are in CLAUDE.md.)

## 3. Run the client

```bash
cd client
ng serve
```

Open http://localhost:4200 in two browser windows, create a room in one and join it from the other.
