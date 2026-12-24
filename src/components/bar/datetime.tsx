import {currentWidget} from 'zebar';
import { packCommand } from '../../lib/pack';
import { centerAnchor } from '../../lib/bar-surface';
import { barMedia } from '../../lib/appearance';
import NotchMedia from './notch-media';
import Timer from './timer';
import { watchSpotlight } from '../../lib/spotlight-bridge';
import { cn } from "../../lib/utils";
import { createSignal, onCleanup, onMount, Show } from "solid-js";
import { useProviders } from '../../lib/providers-context';
import { centerHover, endCenterHover, sendCenter, focusMode } from '../../lib/rice-widgets';
import { barKey, refreshBarOrigin, toScreen } from '../../lib/screen';

function Datetime(props: { noIcon?: boolean }) {
  const { glazewm } = useProviders();
  const [now, setNow] = createSignal(new Date());

  onMount(() => {
    let timer: ReturnType<typeof setTimeout>;
    const tick = () => {
      setNow(new Date());
      timer = setTimeout(tick, 60000 - Date.now() % 60000 + 20);
    };
    timer = setTimeout(tick, 60000 - Date.now() % 60000 + 20);
    onCleanup(() => clearTimeout(timer));
  });

  // Registers the clock's physical screen rect with the control center, keyed by this bar window.
  async function openCenter(button: HTMLButtonElement) {
    await refreshBarOrigin();
    const r=centerAnchor(button), d=window.devicePixelRatio;
    const a=toScreen(r.x,r.y), b=toScreen(r.x+r.width,Math.floor(window.innerHeight*window.devicePixelRatio)/window.devicePixelRatio);
    anchor=barKey();
    const rect=`${anchor} ${Math.round((a.x+b.x)/2)} ${b.y} ${d} ${a.x} ${a.y} ${b.x} ${b.y}`;
    // Over the open bridge this costs a message; launching the helper (which also starts Control Center
    // when it isn't running) is only the fallback.
    if(!sendCenter('center-register:'+rect))void glazewm()?.runCommand(`shell-exec ${packCommand('RimeControlCenter.exe')} --register ${rect}`);
  }

  async function hoverCenter(){
    if(!buttonRef?.matches(':hover'))return;
    await refreshBarOrigin();
    if(!buttonRef?.matches(':hover'))return;
    const r=centerAnchor(buttonRef),a=toScreen(r.x,r.y),b=toScreen(r.x+r.width,Math.floor(window.innerHeight*window.devicePixelRatio)/window.devicePixelRatio);
    anchor=barKey();
    centerHover([anchor,Math.round((a.x+b.x)/2),b.y,window.devicePixelRatio,a.x,a.y,b.x,b.y].join(' '));
  }
  let buttonRef: HTMLButtonElement | undefined, anchor = '';
  let hoverRetries: ReturnType<typeof setTimeout>[] = [];
  function stopHover(){hoverRetries.forEach(clearTimeout);hoverRetries=[];endCenterHover();}
  function startHover(){
    stopHover();
    window.dispatchEvent(new Event('rime:center-open'));
    void hoverCenter();
    // Retry a missed entry while the helper starts/reconnects; no permanent polling.
    hoverRetries=[300,1000,2500].map(delay=>setTimeout(()=>void hoverCenter(),delay));
  }
  onMount(() => onCleanup(watchSpotlight({})));
  onMount(() => {
    const register = () => { if (buttonRef) { void openCenter(buttonRef); if(buttonRef.matches(':hover'))void hoverCenter(); } };
    const warmup = setInterval(() => { if (glazewm()) { register(); clearInterval(warmup); } }, 250);
    // Zebar may still be sizing/docking the window at first registration; register again once settled.
    const settle = setTimeout(register, 2000);
    window.addEventListener('resize', register);
    window.addEventListener('rime:notch', register);
    let disposed=false,unlisten:(()=>void)|undefined;const native=currentWidget().tauriWindow;if(typeof native.onMoved==='function')void native.onMoved(register).then(stop=>{if(disposed)stop();else unlisten=stop;}).catch(()=>{});
    const sizeObserver=new ResizeObserver(register);if(buttonRef){sizeObserver.observe(buttonRef);/* a countdown beside it moves the clock */if(buttonRef.parentElement)sizeObserver.observe(buttonRef.parentElement);}
    onCleanup(() => { disposed=true;stopHover();unlisten?.(); clearInterval(warmup); clearTimeout(settle); window.removeEventListener('resize', register); window.removeEventListener('rime:notch', register); sizeObserver.disconnect(); });
  });
  function formattedDateTime() {
    const date = now();
    const weekday = date.toLocaleDateString(undefined, { weekday: 'short' });
    const time = date.toLocaleTimeString(undefined, { hour: 'numeric', minute: '2-digit' });
    return `${weekday} ${date.getDate()} \u00b7 ${time}`;
  }

  return <>
    <Timer />
    <button ref={buttonRef} type="button" aria-label="Control center"
      onPointerEnter={startHover}
      onPointerLeave={stopHover}
      title={now().toLocaleDateString(undefined, { weekday: 'long', year: 'numeric', month: 'long', day: 'numeric' }) + ' \u00b7 Click to pin Control Center'}
      onClick={async e => { e.stopPropagation(); if (!anchor && buttonRef) await openCenter(buttonRef); if (anchor) sendCenter((focusMode().session?'focus-open:':'center-pin:') + anchor); }}
      onDblClick={e=>e.stopPropagation()}
      class={cn(
        "rime-clock-button h-8 flex items-center transition-all duration-300 justify-center overflow-hidden gap-2 rounded-full px-3 relative"
      )}
    >
      <Show when={focusMode().session}><span class="rime-focus-countdown" title={focusMode().goal || 'Focus timer'}>{focusMode().phase==='break'?'Break':'Focus'} {focusMode().waiting?'ready':focusMode().paused?'paused':Math.floor(focusMode().remainingSeconds/60)+':'+(focusMode().remainingSeconds%60).toString().padStart(2,'0')}</span></Show>
      {!props.noIcon && <i class="ti ti-clock text-lg"></i>}
      <div class="text-sm font-medium">
        {formattedDateTime()}
      </div>
      <Show when={barMedia()==='center'}><NotchMedia /></Show>
    </button>
  </>;
}

export default Datetime;
