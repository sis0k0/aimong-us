import { Component, inject } from '@angular/core';
import { GameSounds } from './core/game-sounds';
import { Lobby } from './lobby/lobby';

@Component({
  imports: [Lobby],
  selector: 'app-root',
  styleUrl: './app.css',
  templateUrl: './app.html',
})
export class App {
  // Created here so sound effects follow the game for the app's whole lifetime.
  private readonly sounds = inject(GameSounds);
}
