// GUI zoom is independent of Windows DPI. Keep bounds in sync with AppearanceSettings.
export function normalizeGuiScale(value?: number): number {
 return typeof value === 'number' && Number.isFinite(value) ? Math.max(75,Math.min(125,Math.round(value/5)*5)) : 100;
}
export function barGuiScale(): number {
 return parseFloat(getComputedStyle(document.documentElement).getPropertyValue('--gui-scale')) || 1;
}
