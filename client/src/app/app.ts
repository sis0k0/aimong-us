import { Component, signal } from '@angular/core';
import { RouterOutlet } from '@angular/router';
import { Lobby } from './lobby/lobby';

@Component({
  imports: [RouterOutlet, Lobby],
  selector: 'app-root',
  styleUrl: './app.css',
  templateUrl: './app.html',
})
export class App {
  protected readonly title = signal('client');
}
