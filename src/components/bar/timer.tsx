import { createEffect, createSignal, onCleanup, Show } from 'solid-js';
import { clockText, nextTick, secondsLeft } from '../../lib/countdown';
import { sendSpotlight, timers } from '../../lib/spotlight-bridge';

/** The /timer that ends first, beside the clock. Nothing shows, and nothing ticks, while no timer is running. */
export default function Timer() {
  const [now, setNow] = createSignal(Date.now());
  // Spotlight removes a timer when it rings. Never leave an old one behind if Spotlight isn't running.
  const running = () => timers().filter(t => t.due > now() - 2000);
  const next = () => running()[0];
  createEffect(() => {
    timers(); setNow(Date.now());
    let tick: ReturnType<typeof setTimeout>;
    const step = () => { const time = Date.now(); setNow(time); const first = next(); if (first) tick = setTimeout(step, nextTick(first.due, time)); };
    if (timers().length) step();
    onCleanup(() => clearTimeout(tick));
  });
  const describe = () => running().map(t => (t.text || 'Timer') + ', ends ' + new Date(t.due).toLocaleTimeString(undefined, { hour: 'numeric', minute: '2-digit' })).join('\n') + '\nClick to see or cancel';
  return <Show when={next()}>
    <button type="button" class="rime-clock-button rime-timer-button h-8 flex items-center gap-2 rounded-full px-3" aria-label="Running timers" title={describe()}
      onClick={e => { e.stopPropagation(); sendSpotlight({ action: 'floating', query: '/timer', scale: window.devicePixelRatio }); }}
      onDblClick={e => e.stopPropagation()}>
      <i class="ti ti-hourglass text-base" aria-hidden="true"></i>
      <span class="text-sm font-medium">{clockText(secondsLeft(next()!.due, now()))}</span>
      <Show when={running().length > 1}><span class="rime-timer-more">+{running().length - 1}</span></Show>
    </button>
  </Show>;
}
