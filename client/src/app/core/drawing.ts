// Keep in sync with DrawingLimits in server/Contracts/Messages.cs.
export const CANVAS_W = 1000;
export const CANVAS_H = 750;

/** Pen colors; white doubles as an eraser on the white paper. */
export const PALETTE = ['#1d1d1f', '#e5484d', '#3e63dd', '#30a46c', '#ffc53d', '#f76b15', '#8e4ec6', '#ffffff'];

export const PEN_SIZES = { thin: 6, thick: 18 } as const;

/** Skip points closer than this (canvas units) to keep drawings small. */
export const MIN_POINT_GAP = 3;
