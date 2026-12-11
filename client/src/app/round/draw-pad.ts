import { Component, ElementRef, effect, model, signal, viewChild } from '@angular/core';
import { Stroke } from '../core/contracts';
import { CANVAS_H, CANVAS_W, MIN_POINT_GAP, PALETTE, PEN_SIZES } from '../core/drawing';

/** A finger- and mouse-friendly drawing canvas. Two-way bind the strokes with [(strokes)]. */
@Component({
  selector: 'app-draw-pad',
  templateUrl: './draw-pad.html',
  styleUrl: './drawing.css',
})
export class DrawPad {
  readonly strokes = model<Stroke[]>([]);

  protected readonly palette = PALETTE;
  protected readonly sizes = PEN_SIZES;
  protected readonly width = CANVAS_W;
  protected readonly height = CANVAS_H;
  protected readonly color = signal(PALETTE[0]);
  protected readonly size = signal<number>(PEN_SIZES.thin);

  private readonly canvas = viewChild.required<ElementRef<HTMLCanvasElement>>('canvas');
  private current: Stroke | null = null;

  constructor() {
    effect(() => this.render(this.strokes()));
  }

  protected down(event: PointerEvent) {
    event.preventDefault();
    (event.target as HTMLElement).setPointerCapture(event.pointerId);
    const [x, y] = this.toCanvas(event);
    this.current = { color: this.color(), width: this.size(), points: [x, y] };
    this.render(this.strokes());
  }

  protected move(event: PointerEvent) {
    if (!this.current) return;
    const [x, y] = this.toCanvas(event);
    const p = this.current.points;
    if (Math.hypot(x - p[p.length - 2], y - p[p.length - 1]) < MIN_POINT_GAP) return;
    p.push(x, y);
    this.render(this.strokes());
  }

  protected up() {
    if (!this.current) return;
    const done = this.current;
    this.current = null;
    this.strokes.update((s) => [...s, done]);
  }

  protected undo() {
    this.strokes.update((s) => s.slice(0, -1));
  }

  protected clear() {
    this.strokes.set([]);
  }

  private toCanvas(event: PointerEvent): [number, number] {
    const rect = this.canvas().nativeElement.getBoundingClientRect();
    const x = ((event.clientX - rect.left) / rect.width) * CANVAS_W;
    const y = ((event.clientY - rect.top) / rect.height) * CANVAS_H;
    return [Math.round(Math.min(Math.max(x, 0), CANVAS_W)), Math.round(Math.min(Math.max(y, 0), CANVAS_H))];
  }

  private render(strokes: Stroke[]) {
    const ctx = this.canvas().nativeElement.getContext('2d');
    if (!ctx) return;
    ctx.fillStyle = '#ffffff';
    ctx.fillRect(0, 0, CANVAS_W, CANVAS_H);
    ctx.lineCap = 'round';
    ctx.lineJoin = 'round';
    for (const s of this.current ? [...strokes, this.current] : strokes) {
      const p = s.points;
      ctx.strokeStyle = ctx.fillStyle = s.color;
      ctx.lineWidth = s.width;
      if (p.length === 2) {
        ctx.beginPath();
        ctx.arc(p[0], p[1], s.width / 2, 0, Math.PI * 2);
        ctx.fill();
        continue;
      }
      ctx.beginPath();
      ctx.moveTo(p[0], p[1]);
      for (let i = 2; i < p.length; i += 2) ctx.lineTo(p[i], p[i + 1]);
      ctx.stroke();
    }
  }
}
