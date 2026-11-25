import { requestWorkspaceRules, workspaceRules } from '../../lib/rice-widgets';
import appRulesIcon from '../../assets/icons/app-rules.svg?url';

// Turns the app assignment rules from workspaces.json on or off. The control center writes GlazeWM's
// config; this button only asks for it over the bar's bridge connection.
export default function WorkspaceRules() {
  const enabled = () => workspaceRules().enabled;
  const busy = () => workspaceRules().busy ?? false;
  const error = () => workspaceRules().error ? `Could not update app rules: ${workspaceRules().error} Click to retry.` : '';
  return <button type="button" aria-label="Automatic workspace assignments" aria-pressed={enabled() ?? false}
    disabled={busy()} onDblClick={event => event.stopPropagation()}
    onClick={() => requestWorkspaceRules(enabled() === undefined ? 'status' : enabled() ? 'off' : 'on')}
    title={error() || `App rules: ${enabled() === undefined ? 'checking' : enabled() ? 'ON' : 'OFF'} · Applies when an app has no other open window, including on other workspaces; tray-only apps can be placed`}
    style={{'--rules-idle-color': error() ? 'var(--nord-11)' : enabled() ? 'var(--nord-8)' : 'var(--muted)', opacity: busy() ? '.5' : '1'}}
    class="workspace-rules-button h-8 w-8 rounded-full flex items-center justify-center cursor-pointer">
    <span aria-hidden="true" style={{width:'20px',height:'20px',display:'block','background-color':'currentColor','mask-image':`url("${appRulesIcon}")`,'mask-size':'contain','mask-repeat':'no-repeat','mask-position':'center'}} />
  </button>;
}
