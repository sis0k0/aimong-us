import { Injectable, signal } from '@angular/core';

export type Theme = 'dark' | 'light';

/** Keep in sync with the inline script in index.html. */
const THEME_KEY = 'aimong-us:theme';

/**
 * Light or dark theme. Follows the device setting until the player picks one, then remembers the choice.
 * index.html applies the initial theme before the app loads.
 */
@Injectable({ providedIn: 'root' })
export class ThemeService {
  readonly theme = signal<Theme>(document.documentElement.dataset['theme'] === 'light' ? 'light' : 'dark');

  constructor() {
    // Follow device changes only while the player hasn't chosen a theme.
    matchMedia?.('(prefers-color-scheme: light)').addEventListener?.('change', (e) => {
      if (!readSaved()) this.apply(e.matches ? 'light' : 'dark');
    });
  }

  toggle() {
    const next: Theme = this.theme() === 'dark' ? 'light' : 'dark';
    this.apply(next);
    try {
      localStorage.setItem(THEME_KEY, next);
    } catch {
      // Storage can be unavailable (private mode); the theme still changes for this visit.
    }
  }

  private apply(theme: Theme) {
    this.theme.set(theme);
    document.documentElement.dataset['theme'] = theme;
  }
}

function readSaved(): Theme | null {
  try {
    const saved = localStorage.getItem(THEME_KEY);
    return saved === 'light' || saved === 'dark' ? saved : null;
  } catch {
    return null;
  }
}
