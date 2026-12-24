import { createSignal } from 'solid-js';
import { bridgeTokens } from './install-config.generated';
import { readTimers, type RunningTimer } from './countdown';
// Local search helper (RimeSpotlight.exe). The token is generated per install by install.ps1.
const spotlightUrl = "ws://127.0.0.1:6137/" + bridgeTokens.spotlight;

export const [timers, setTimers] = createSignal<RunningTimer[]>([]);
type Listener = { message?: (response: any) => void; state?: (connected: boolean) => void };
const listeners = new Set<Listener>();
let socket: WebSocket | undefined, reconnect: ReturnType<typeof setTimeout> | undefined, queued: string | undefined, retryDelay = 500;

// The search field and the countdown share one connection per bar.
function connect() {
  clearTimeout(reconnect);
  if (!listeners.size || socket?.readyState === WebSocket.OPEN || socket?.readyState === WebSocket.CONNECTING) return;
  const connection = socket = new WebSocket(spotlightUrl);
  connection.onopen = () => {
    if (socket !== connection) return;
    retryDelay = 500; listeners.forEach(l => l.state?.(true));
    connection.send('{"action":"timers"}');
    if (queued) { connection.send(queued); queued = undefined; }
  };
  connection.onmessage = event => {
    if (socket !== connection) return;
    try {
      const response = JSON.parse(event.data);
      if (Array.isArray(response.timers)) setTimers(readTimers(response.timers));
      else listeners.forEach(l => l.message?.(response));
    } catch { }
  };
  connection.onerror = () => { if (socket === connection) listeners.forEach(l => l.state?.(false)); };
  connection.onclose = () => {
    if (socket !== connection || !listeners.size) return;
    reconnect = setTimeout(connect, retryDelay);
    retryDelay = Math.min(30000, retryDelay * 2);
  };
}
export function watchSpotlight(listener: Listener) {
  listeners.add(listener); connect();
  return () => {
    listeners.delete(listener);
    if (!listeners.size) { clearTimeout(reconnect); const old = socket; socket = undefined; old?.close(); }
  };
}
export function sendSpotlight(request: object) {
  const text = JSON.stringify(request);
  if (socket?.readyState === WebSocket.OPEN) socket.send(text);
  else { queued = text; connect(); }
}
