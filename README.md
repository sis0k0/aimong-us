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

## Run the server

```bash
cd server
dotnet run
```

The server listens on http://localhost:5080. Check http://localhost:5080/health.

## Run the client

```bash
npm i -g @angular/cli
cd client
ng serve
```

Open http://localhost:4200 in two browser windows, create a room in one and join it from the other.
