import {currentWidget} from 'zebar';
import { createSignal, onCleanup, onMount } from 'solid-js';
import { sendSpotlight, watchSpotlight } from '../../lib/spotlight-bridge';
import {barKey} from '../../lib/screen';
export default function Spotlight() {
  const [error, setError] = createSignal('');
  const [query, setQuery] = createSignal('');
  let pane!: HTMLDivElement;
  let input!: HTMLInputElement;
  const focusSearch=()=>{input.focus();void currentWidget().tauriWindow.setFocus().then(()=>{input.focus();send("update");}).catch(()=>input.focus());};
  let timer: ReturnType<typeof setTimeout> | undefined;
  let requestId = 0;
  const receive = (response: any) => {
    // Something ran and Spotlight closed: empty the field, and ignore the late reply to Enter that still carries it.
    if(response.clear&&response.source===barKey()){requestId++;clearTimeout(timer);setQuery('');input.blur();}
    else if(response.completion&&response.source===barKey()&&typeof response.query==='string'){
      setQuery(response.query);input.focus();input.setSelectionRange(response.query.length,response.query.length);
    }else if(response.ok===false)setError('Search request failed');
    else if(response.id===requestId&&['launch','complete'].includes(response.action)&&typeof response.query==='string'){
      setQuery(response.query);input.setSelectionRange(response.query.length,response.query.length);
    }
  };
  const send = (action: string) => {
    clearTimeout(timer);
    const rect = pane.getBoundingClientRect();
    const request = { id:++requestId,source:barKey(),action,query:query(),x:rect.left,y:rect.bottom,width:rect.width,scale:window.devicePixelRatio };
    sendSpotlight(request);
  };
  // The control center is opening: close the dropdown / floating Spotlight so they don't overlap.
  const closeForCenter = () => { if (document.activeElement === input) input.blur(); send('hide'); };
  onMount(() => { onCleanup(watchSpotlight({ message: receive, state: ok => setError(ok ? '' : 'Search helper is reconnecting…') })); window.addEventListener('rime:center-open', closeForCenter); });
  onCleanup(() => window.removeEventListener('rime:center-open', closeForCenter));
  onCleanup(() => clearTimeout(timer));
  return <div ref={pane} class="rime-search-button" onPointerDown={e=>{if(!(e.target as HTMLElement).closest("button"))focusSearch();}} title={error() || 'Search apps, files and windows · / for commands'} onDblClick={event => event.stopPropagation()}>
    <button type="button" aria-label="Open floating Spotlight" title="Floating Spotlight"
      style={{ background: 'transparent', border: 'none', padding: '0', color: 'inherit', cursor: 'pointer' }} onClick={() => send('floating')}>
      <svg width="17" height="17" viewBox="0 0 24 24" fill="none" aria-hidden="true">
        <circle cx="10.5" cy="10.5" r="6.5" stroke="currentColor" stroke-width="1.6" />
        <path d="m16 16 4.5 4.5" stroke="currentColor" stroke-width="1.6" stroke-linecap="round" />
      </svg>
    </button>
    <input ref={input} aria-label="Search apps" placeholder="Search anything…" value={query()} maxlength={600}
      onFocus={() => send('update')} onBlur={() => send('hide-dropdown')}
      onInput={event => { setQuery(event.currentTarget.value); clearTimeout(timer); timer = setTimeout(() => send('update'), 20); }}
      onKeyDown={event => {
        event.stopPropagation();
        if (event.key === 'Enter' || event.key === 'ArrowDown' || event.key === 'ArrowUp' || event.key==='Tab') {
          event.preventDefault();if(event.repeat&&event.key==='Enter')return;send(event.key==='Tab'?'complete':event.key==='Enter'?(event.ctrlKey?'web':'launch'):event.key==='ArrowDown'?'down':'up');
        }
        if(event.ctrlKey&&event.key.toLowerCase()==='c'&&event.currentTarget.selectionStart===event.currentTarget.selectionEnd){event.preventDefault();send('copy');}
        if (event.key === 'Escape') { setQuery(''); send('hide-dropdown'); event.currentTarget.blur(); }
      }} />
  </div>;
}
