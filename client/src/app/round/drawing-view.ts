import { Component, input } from '@angular/core';
import { Drawing, Stroke } from '../core/contracts';
import { CANVAS_H, CANVAS_W } from '../core/drawing';

/** Renders a submitted drawing as crisp, scalable SVG. */
@Component({
  selector: 'app-drawing-view',
  template: `
    <svg class="paper" [attr.viewBox]="'0 0 ' + width + ' ' + height" role="img" [attr.aria-label]="label()">
      <rect [attr.width]="width" [attr.height]="height" fill="#ffffff" />
      @for (s of drawing().strokes; track $index) {
        <polyline
          [attr.points]="points(s)"
          [attr.stroke]="s.color"
          [attr.stroke-width]="s.width"
          fill="none"
          stroke-linecap="round"
          stroke-linejoin="round"
        />
      }
    </svg>
  `,
  styleUrl: './drawing.css',
})
export class DrawingView {
  readonly drawing = input.required<Drawing>();
  readonly label = input('A drawing');

  protected readonly width = CANVAS_W;
  protected readonly height = CANVAS_H;

  protected points(s: Stroke) {
    const p = s.points;
    const pairs: string[] = [];
    for (let i = 0; i < p.length; i += 2) pairs.push(`${p[i]},${p[i + 1]}`);
    // A single tap is a zero-length line; round caps render it as a dot.
    return pairs.length === 1 ? `${pairs[0]} ${pairs[0]}` : pairs.join(' ');
  }
}
