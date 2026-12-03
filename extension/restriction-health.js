import {buildRules} from './core.js';
import {withDeadline} from './async-limit.js';
import {probePlayer} from './platforms.js';

function canonical(value) {
  if (Array.isArray(value)) return value.map(canonical).sort((a,b)=>JSON.stringify(a).localeCompare(JSON.stringify(b)));
  if (value && typeof value === 'object') return Object.fromEntries(Object.keys(value).sort().map(key=>[key,canonical(value[key])]));
  return value;
}

/** Reads installed restrictions and native liveness; never infers health from media. */
export async function inspectRestrictions(api, native, session, timeoutMs=4000) {
  const checkedAt=Date.now();
  const [status,rules,tab,window,frames]=await withDeadline(Promise.all([
    native('status'), api.declarativeNetRequest.getDynamicRules(),
    api.tabs.get(session.lockedTabId), api.windows.get(session.lockedWindowId),
    api.scripting.executeScript({target:{tabId:session.lockedTabId,frameIds:[session.lockedFrameId||0]},func:probePlayer}),
  ]),timeoutMs,'Restriction check timed out.');
  const expected=buildRules(session,api.runtime.getURL('blocked.html'));
  const checks={
    player:frames.some(frame=>frame.frameId===(session.lockedFrameId||0)&&!!frame.result),
    guard:status.active===true && status.session?.id===session.id && status.guardResponsive===true,
    rules:JSON.stringify(canonical(rules))===JSON.stringify(canonical(expected)),
    tab:tab.id===session.lockedTabId && tab.windowId===session.lockedWindowId && tab.active===true,
    fullscreen:window.state==='fullscreen',
  };
  const ok=Object.values(checks).every(Boolean);
  const error=ok?null:!checks.guard?'The Windows guard is not responding. Safety recovery remains available.':!checks.player?'The lecture player is no longer visible at a usable size.':!checks.rules?'Browser restrictions no longer match this session.':'The lecture tab or fullscreen window could not be maintained.';
  return {ok,checkedAt,checks,error};
}
