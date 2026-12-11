import { Component, inject } from '@angular/core';
import { THEMES, ThemeService } from './theme.service';

/** 🎨 button that opens a swatch list of color themes. Uses the native popover (closes on Escape or outside click). */
@Component({
  selector: 'app-theme-picker',
  template: `
    <button
      type="button"
      class="toggle"
      popovertarget="theme-picker"
      aria-label="Choose a color theme"
      title="Choose a color theme"
    >
      🎨
    </button>
    <div id="theme-picker" class="picker panel" popover>
      <p class="heading">Theme</p>
      <div class="swatches" role="radiogroup" aria-label="Color theme">
        @for (t of themes; track t.id) {
          <button
            type="button"
            class="swatch"
            role="radio"
            [attr.aria-checked]="t.id === service.theme()"
            (click)="service.setTheme(t.id)"
          >
            <span class="dot" [style.background]="t.swatch"></span>
            {{ t.name }}
          </button>
        }
      </div>
    </div>
  `,
  styles: `
    .picker {
      position: fixed;
      inset: 5.5rem max(1rem, calc(50vw - 17rem)) auto auto;
      margin: 0;
      width: min(18rem, calc(100vw - 2rem));
      max-height: calc(100dvh - 7rem);
      overflow-y: auto;
      color: var(--text);
      box-shadow: 0 12px 32px rgb(0 0 0 / 0.3);
    }
    /* .panel sets display: grid, which would override the browser hiding a closed popover. */
    .picker:not(:popover-open) { display: none; }
    .picker:popover-open { animation: picker-open 0.15s ease-out; }
    @keyframes picker-open { from { opacity: 0; transform: translateY(-6px) scale(0.98); } }
    .heading { margin: 0; font-family: var(--display-font); font-size: 1.1rem; }
    .swatches { display: grid; grid-template-columns: 1fr 1fr; gap: 0.4rem; }
    .swatch {
      display: flex;
      align-items: center;
      gap: 0.5rem;
      padding: 0.45rem 0.6rem;
      background: var(--hull);
      border: 2px solid transparent;
      font-weight: 500;
      text-align: left;
    }
    .swatch[aria-checked='true'] { border-color: var(--accent); font-weight: 700; }
    .dot {
      flex: none;
      width: 1.1rem;
      height: 1.1rem;
      border-radius: 50%;
      box-shadow: inset 0 0 0 1px color-mix(in srgb, var(--text) 25%, transparent);
    }
  `,
})
export class ThemePicker {
  protected readonly service = inject(ThemeService);
  protected readonly themes = THEMES;
}
