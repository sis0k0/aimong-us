import { Injectable, signal } from '@angular/core';

export type Mode = 'dark' | 'light';

export interface ThemeOption {
  id: string;
  name: string;
  /** CSS background for the picker swatch. */
  swatch: string;
}

/** Every theme has a dark and a light version in styles.css (`:root[data-theme=…]`). The first one is the default. */
export const THEMES: readonly ThemeOption[] = [
  { id: 'spaceship', name: 'Spaceship', swatch: 'linear-gradient(135deg, #282f5c 50%, #e5484d 50%)' },
  {
    id: 'rainbow',
    name: 'Rainbow',
    swatch: 'conic-gradient(#e5484d, #f76b15, #ffc53d, #30a46c, #3e63dd, #6e56cf, #8e4ec6, #e5484d)',
  },
  { id: 'mongodb', name: 'MongoDB', swatch: 'linear-gradient(135deg, #001e2b 50%, #00ed64 50%)' },
  { id: 'red', name: 'Red', swatch: 'oklch(0.62 0.2 25)' },
  { id: 'orange', name: 'Orange', swatch: 'oklch(0.7 0.18 55)' },
  { id: 'yellow', name: 'Yellow', swatch: 'oklch(0.85 0.16 95)' },
  { id: 'green', name: 'Green', swatch: 'oklch(0.65 0.17 150)' },
  { id: 'blue', name: 'Blue', swatch: 'oklch(0.6 0.17 250)' },
  { id: 'indigo', name: 'Indigo', swatch: 'oklch(0.5 0.18 280)' },
  { id: 'violet', name: 'Violet', swatch: 'oklch(0.6 0.2 315)' },
];

/** Keep these keys in sync with the inline script in index.html. */
const MODE_KEY = 'aimong-us:mode';
const THEME_KEY = 'aimong-us:theme';

/**
 * Dark/light mode and the color theme, set as `data-mode` and `data-theme` on <html>.
 * Mode follows the device setting until the player picks one; both choices are remembered per browser.
 * index.html applies the saved values before the app loads, so there's no flash.
 */
@Injectable({ providedIn: 'root' })
export class ThemeService {
  private readonly root = document.documentElement;

  readonly mode = signal<Mode>(this.root.dataset['mode'] === 'light' ? 'light' : 'dark');
  readonly theme = signal(THEMES.find((t) => t.id === this.root.dataset['theme'])?.id ?? THEMES[0].id);

  constructor() {
    // Follow device changes only while the player hasn't chosen a mode.
    matchMedia?.('(prefers-color-scheme: light)').addEventListener?.('change', (e) => {
      if (read(MODE_KEY) !== 'light' && read(MODE_KEY) !== 'dark') this.applyMode(e.matches ? 'light' : 'dark');
    });
  }

  toggleMode() {
    const next: Mode = this.mode() === 'dark' ? 'light' : 'dark';
    this.applyMode(next);
    save(MODE_KEY, next);
  }

  setTheme(id: string) {
    if (!THEMES.some((t) => t.id === id)) return;
    this.theme.set(id);
    this.root.dataset['theme'] = id;
    save(THEME_KEY, id);
  }

  private applyMode(mode: Mode) {
    this.mode.set(mode);
    this.root.dataset['mode'] = mode;
  }
}

function read(key: string): string | null {
  try {
    return localStorage.getItem(key);
  } catch {
    return null;
  }
}

function save(key: string, value: string) {
  try {
    localStorage.setItem(key, value);
  } catch {
    // Storage can be unavailable (private mode); the change still applies for this visit.
  }
}
