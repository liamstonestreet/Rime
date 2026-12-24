import {createEffect, createSignal, onCleanup, Show} from 'solid-js';
import {useProviders} from '../../lib/providers-context';
import {riceWidgets} from '../../lib/rice-widgets';
import {selectPlayerSession, type PlayerSource} from '../../lib/player-sessions';
import {SourceIcon} from './media';

/** What is playing, beside the notch's clock. The control center it grows into has the player itself. */
export default function NotchMedia() {
  const {media} = useProviders();
  const [source, setSource] = createSignal<PlayerSource>();
  let leaving: ReturnType<typeof setTimeout> | undefined;
  createEffect(() => {
    const output = media(), shown = riceWidgets();
    const playing = (['spotify', 'helium'] as const).find(key => shown[key] && selectPlayerSession(output, key)?.isPlaying);
    clearTimeout(leaving);
    // Players report a moment of nothing between tracks; wait it out so the notch doesn't twitch.
    if (playing) setSource(playing); else if (source()) leaving = setTimeout(() => setSource(undefined), 3000);
  });
  onCleanup(() => clearTimeout(leaving));
  return <Show when={source()} keyed>{key => <>
    <span class="notch-media notch-badge" data-source={key} aria-hidden="true"><SourceIcon source={key} /></span>
    <span class="notch-media notch-levels" classList={{"is-playing": !!selectPlayerSession(media(), key)?.isPlaying}} data-source={key} aria-hidden="true"><span class="player-playing-mark"><span /><span /><span /></span></span>
  </>}</Show>;
}
