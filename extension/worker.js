import {createSession, isActive, shouldBlock, requestExit, canFinishExit, buildRules, videoId} from './core.js';
import {createLectureController} from './lecture-controller.js';
import {createDiscovery} from './discovery.js';
import {createAllowlistController} from './allowlist-controller.js';
import {allows} from './allowlist.js';
import {platformFor} from './platforms.js';
import {createNativeBridge} from './native-bridge.js';
let queue = Promise.resolve();
const serial = fn => {const result = queue.then(fn); queue = result.catch(() => {}); return result;};
let heartbeat = new Map();
let inventoryTimer=null;
const bridge=createNativeBridge({
  runtime:chrome.runtime,
  alarms:chrome.alarms,
  onUpdate:(update,firstSnapshot)=>{
    // Foreground recovery cannot wait behind renderer health probes.
    void allowlist.restoreFocus(update.active?update.session:null).catch(console.warn);
    return serial(async()=>{
    await syncDesktop(update);
    await allowlist.sync(await read());
    if(firstSnapshot)await allowlist.inventory();
    await allowlist.receive(update.request);
    await discovery.receive(update.request);
    });
  }
});
const native=bridge.request;
let lastLectureEndReason = null;
let closedLectureId = null;
let emergencyRemaining=2;
async function syncDesktop(update) {
  const local = await read(), remote = update.session;
  if(Number.isInteger(update.emergencyRemaining))emergencyRemaining=update.emergencyRemaining;
  if(local?.id===remote?.id&&Number(remote?.revision||0)<Number(local?.revision||0))return;
  if(['lecture','allowlist'].includes(remote?.source)&&remote.id===closedLectureId&&update.active)return;
  if(['desktop','lecture','allowlist'].includes(remote?.source) && update.active) {
    const next = {...remote,native:true};
    if(local?.id !== next.id) {
      if(local)await saveSummary(local,'replaced');
      await rules(next);
      if(!next.timerPausedAt)await chrome.alarms.create('sessionEnd',{when:next.endsAt});
      heartbeat.clear();
    }
    await chrome.storage.local.set({session:next});
    if(next.timerPausedAt)await chrome.alarms.clear('sessionEnd');else if(local?.endsAt!==next.endsAt)await chrome.alarms.create('sessionEnd',{when:next.endsAt});
    if(local?.id !== next.id||local?.timerPausedAt!==next.timerPausedAt||local?.panelVisible!==next.panelVisible||local?.panelReveal!==next.panelReveal||local?.playback!==next.playback)await notifyTabs(next);
  } else if(['desktop','lecture','allowlist'].includes(local?.source) || (local?.native && remote?.id === local.id && !update.active)) {
    if(['lecture','allowlist'].includes(local?.source)){lastLectureEndReason=remote?.finishReason||'early';closedLectureId=local.id;}
    await rules(null);
    await saveSummary(remote?.id === local.id ? {...local,...remote} : local,remote?.reason || (local.endsAt<=Date.now()?'timer':'early'));
    await chrome.storage.local.remove('session');
    await chrome.alarms.clear('sessionEnd');
    if(local?.source==='lecture')await lecture.restore(local);
    heartbeat.clear();await notifyTabs(null);
  }
}
function inventoryChanged(){
  clearTimeout(inventoryTimer);
  inventoryTimer=setTimeout(()=>serial(()=>allowlist.inventory(false)).catch(console.error),350);
}
async function read() {return (await chrome.storage.local.get('session')).session || null;}
async function rules(session) {
  const old = await chrome.declarativeNetRequest.getDynamicRules();
  await chrome.declarativeNetRequest.updateDynamicRules({removeRuleIds: old.map(r => r.id), addRules: buildRules(session, chrome.runtime.getURL('blocked.html'))});
}
async function saveSummary(s, reason) {
  if(['lecture','allowlist'].includes(s.source))return; // Only live recovery state is retained for lecture focus.
  const {history = []} = await chrome.storage.local.get('history');
  if (!history.some(h => h.id === s.id)) {
    await chrome.storage.local.set({history: [{...s, finishedAt: Math.min(Date.now(), s.endsAt), reason}, ...history].slice(0, 30)});
  }
}
async function notifyTabs(s) {
  const tabs = await chrome.tabs.query({});
  await Promise.allSettled(tabs.map(async tab => {
    if(s?.source==='allowlist'){void chrome.tabs.sendMessage(tab.id,{type:'allowlistChanged',session:s,allowed:allows(s.allowedResources,tab.url)}).catch(()=>{});return;}
    if (!s?.lectureLock && shouldBlock(tab.url, s)) await chrome.tabs.update(tab.id, {url: chrome.runtime.getURL('blocked.html')});
    else {void chrome.tabs.sendMessage(tab.id,{type:'allowlistChanged',session:null}).catch(()=>{});if (platformFor(tab.url)) void chrome.tabs.sendMessage(tab.id, {type: 'sessionChanged'}).catch(()=>{});}
  }));
}
async function finish(s, reason) {
  if(s.source==='lecture')lastLectureEndReason=reason;
  if (s.native) {
    const result = await native('finish', {id: s.id});
    s.appSeconds = result.appSeconds || {};
  }
  if(s.source==='lecture')closedLectureId=s.id;
  // Remove browser rules before declaring a session ended. Failures remain recoverable on retry.
  await rules(null);
  await saveSummary(s, reason);
  await chrome.storage.local.remove('session');
  if(s.source==='lecture')await lecture.restore(s);
  await chrome.alarms.clear('sessionEnd');
  heartbeat.clear();
  await notifyTabs(null);
  return null;
}
async function current() {
  let s = await read();
  if(['lecture','allowlist'].includes(s?.source)&&!isActive(s)) {
    // The native session is authoritative. A stale browser deadline must not
    // remove restrictions while an acknowledged pause or resume is still active.
    let state;
    try {state=await native('status');}
    catch(error){
      if(s.source==='allowlist'){await rules(null);await chrome.storage.local.remove('session');await notifyTabs(null);}else await lecture.cancel(s,'helper-unavailable');lastLectureEndReason='helper-unavailable';
      return null;
    }
    await syncDesktop(state);
    return await read();
  }
  if (s && !isActive(s)) {
    try {return await finish(s, 'timer');}
    catch (e) {
      // An unavailable Windows helper must never strand expired website rules.
      await rules(null);
      await saveSummary({...s, trackingIssue: e.message}, 'timer');
      await chrome.storage.local.remove('session');
      if(s.source==='lecture')await lecture.restore(s);
      await notifyTabs(null);
      return null;
    }
  }
  return s;
}
async function handle(message, sender) {
  const content = !sender.url?.startsWith(chrome.runtime.getURL(''));
  if (sender.id !== chrome.runtime.id) throw new Error('Untrusted sender.');
  if (content && !['contentState','lectureTick','startLecture','lecturePlayback','lectureExit','lectureCancelExit','lecturePause','lectureResume','lectureVisibility','lectureEmergency','lectureHealth','allowlistState'].includes(message.type)) throw new Error('This action is only available from Focus.');
  if (content && ['startLecture','lectureExit','lectureCancelExit','lecturePause','lectureResume','lectureVisibility','lectureEmergency'].includes(message.type) && (sender.frameId!==0 || !platformFor(sender.url))) throw new Error('Use the controls on a supported lecture.');
  let s = await current();
  switch (message.type) {
    case 'allowlistState':return {session:s?.source==='allowlist'?s:null,allowed:s?.source==='allowlist'&&allows(s.allowedResources,sender.tab?.url||sender.url)};
    case 'state': {
      let helper = null;
      if (s?.native) {
        try {
          helper=await native('status');
          if(helper.session?.id===s.id && Number(helper.session.revision||0)>Number(s.revision||0)){
            await syncDesktop(helper);
            s=await read();
          }else if(helper.id===s.id){
            s.appSeconds=helper.appSeconds||{};
            await chrome.storage.local.set({session:s});
          }
        }
        catch (e) {helper = {error: e.message};}
      }
      const {history = []} = await chrome.storage.local.get('history');
      return {session: s, history, draft:{}, helper};
    }
    case 'helper': return await native('status');
    case 'chooseApps': return await native('chooseApps', {kind: message.kind === 'study' ? 'study' : 'blocked'});
    case 'start': {
      if (s) throw new Error('A session is already running.');
      const next = createSession(message.input);
      if (next.studyApps.length || next.blockedApps.length) {
        await native('start', {session: next}); next.native = true;
      }
      try {
        await chrome.storage.local.set({session: next});
        await rules(next);
        await chrome.alarms.create('sessionEnd', {when: next.endsAt});
      } catch (e) {
        if (next.native) await native('rollback', {id: next.id}).catch(() => {});
        await rules(null).catch(() => {});
        await chrome.storage.local.remove('session');
        throw e;
      }
      heartbeat.clear(); await notifyTabs(next); return {session: next};
    }
    case 'requestExit': {
      if (!s) throw new Error('The session has already ended.');
      s = requestExit(s);
      if (s.native) {const result = await native('requestExit', {id:s.id}); s.exitAt = result.exitAt;}
      await chrome.storage.local.set({session:s}); return {session:s};
    }
    case 'cancelExit': {
      if(!s)throw new Error('The session has already ended.');
      if(s.native){const result=await native('cancelExit',{id:s.id});s={...s,...result.session,exitAt:result.exitAt};}
      else s={...s,exitAt:null};
      await chrome.storage.local.set({session:s});await notifyTabs(s);return {session:s};
    }
    case 'finishExit': {
      if (s && !canFinishExit(s)) throw new Error('The exit delay has not finished.');
      if (s) await finish(s, 'early'); return {};
    }
    case 'task': {
      const {history = []} = await chrome.storage.local.get('history');
      const item = history.find(h => h.id === message.id);
      if (!item || !item.tasks[message.index]) throw new Error('Task not found. Tasks become available after the session ends.');
      item.tasks[message.index].done = Boolean(message.done);
      await chrome.storage.local.set({history}); return {};
    }
    case 'startLecture': lastLectureEndReason=null;return await lecture.start(message.input,sender);
    case 'lecturePlayback': {
      const result=await lecture.playback(s,sender,message.playback);
      await chrome.storage.local.set({session:result.session});return result;
    }
    case 'lectureExit': return await lecture.exit(s,sender,message.confirmation);
    case 'lectureCancelExit':return await lecture.control(s,sender,'cancelExit');
    case 'lectureHealth':{const health=await lecture.health(s,sender);if(!health.ok)lastLectureEndReason='restriction-failed';return {health};}
    case 'lecturePause':return await lecture.control(s,sender,'pauseLecture');
    case 'lectureResume':return await lecture.control(s,sender,'resumeLecture');
    case 'lectureVisibility':return await lecture.control(s,sender,'panelVisibility',{visible:!!message.visible});
    case 'lectureEmergency':lastLectureEndReason='voluntary-emergency';return await lecture.control(s,sender,'voluntaryEmergency');
    case 'contentState': {
      const owner=s?.source==='lecture'&&await lecture.owns(s)&&sender.tab?.id===s.lockedTabId;
      return {session:s,blocked:sender.frameId===0&&shouldBlock(sender.url,s),endedReason:lastLectureEndReason,ownsLecture:owner&&sender.frameId===0,playsLecture:owner&&sender.frameId===(s.lockedFrameId||0),inLectureTab:owner,emergencyRemaining};
    }
    case 'lectureTick': {
      if (!s || sender.frameId !== 0 || shouldBlock(sender.url,s)) return {};
      // videoId is statically imported; service workers disallow dynamic import.
      const id = videoId(sender.url);
      if (!id || !s.lectures.includes(id)) return {};
      const now = Date.now(), prev = heartbeat.get(s.id);
      // Watching a lecture does not require moving the mouse every minute.
      const tab = await chrome.tabs.get(sender.tab.id);
      const win = await chrome.windows.get(tab.windowId);
      if (!tab.active || !win.focused) {heartbeat.delete(s.id); return {};}
      const delta = prev && prev.tab === tab.id && prev.video === id ? Math.min(20, Math.max(0,(now-prev.at)/1000)) : 0;
      s.lectureSeconds[id] = (s.lectureSeconds[id] || 0) + delta;
      if(message.playing)heartbeat.set(s.id,{tab:tab.id,video:id,at:now});else heartbeat.delete(s.id);
      if(s.source==='desktop'&&delta>0)await native('lectureTick',{id:s.id,video:id,seconds:delta});
      await chrome.storage.local.set({session:s}); return {};
    }
    default: throw new Error('Unknown action.');
  }
}
const lecture=createLectureController({api:chrome,native,current,rules,notifyTabs,onEnded:id=>{closedLectureId=id;}});
const allowlist=createAllowlistController({api:chrome,native,clientId:lecture.clientId,current,rules});
const discovery=createDiscovery({api:chrome,native,clientId:lecture.clientId,start:lecture.start,current});
chrome.runtime.onMessage.addListener((message, sender, reply) => {
  serial(() => handle(message, sender)).then(data => reply({ok:true,...data}), error => reply({ok:false,error:error.message}));
  return true;
});
async function restore() {
  bridge.connect();
  const saved=await read();
  if(saved?.source==='allowlist'){
    try{await syncDesktop(await native('status'));}
    catch(error){await rules(null);await chrome.storage.local.remove('session');await notifyTabs(null);throw error;}
  }
  const s = await current(); await rules(s);
  if (s) {if(s.native)await native('status').catch(console.error);if(!s.timerPausedAt)await chrome.alarms.create('sessionEnd',{when:s.endsAt}); await notifyTabs(s);}
}
chrome.runtime.onInstalled.addListener(() => serial(restore).catch(console.error));
chrome.runtime.onStartup.addListener(() => serial(restore).catch(console.error));
chrome.alarms.onAlarm.addListener(alarm => {if(alarm.name === 'sessionEnd') serial(current).catch(console.error);if(alarm.name==='desktopReconnect')bridge.connect();if(alarm.name==='allowlistPreparation')serial(allowlist.clearPending).catch(console.error);});
chrome.action.onClicked.addListener(() => native('openDesktop').catch(() => chrome.runtime.openOptionsPage()));
chrome.tabs.onActivated.addListener(info => {inventoryChanged();heartbeat.clear();serial(async()=>{if(!await allowlist.checkTab(info.tabId))await lecture.activated(info);}).catch(console.error);});
chrome.tabs.onCreated?.addListener(tab=>{inventoryChanged();const at=Date.now();serial(async()=>{if(!await allowlist.checkTab(tab.id,tab.pendingUrl||tab.url,true))await lecture.created(tab,at);}).catch(console.error);});
chrome.tabs.onUpdated?.addListener((tabId,change)=>{if(change.url||change.title||change.status==='complete')inventoryChanged();if(change.url)serial(()=>allowlist.checkTab(tabId,change.url)).catch(console.error);});
chrome.tabs.onRemoved.addListener((tabId,info)=>{inventoryChanged();serial(async()=>{await allowlist.removed(info);await lecture.removed(tabId);}).catch(console.error);});
chrome.windows.onFocusChanged.addListener(windowId => {heartbeat.clear();serial(async()=>{if(!await allowlist.windowFocused(windowId))await lecture.windowFocused(windowId);}).catch(console.error);});
chrome.commands?.onCommand.addListener(command=>{if(command==='toggle-focus-panel')serial(async()=>{const s=await current();if(s?.source==='allowlist')await native('showPanel',{id:s.id});else if(s?.source==='lecture'&&await lecture.owns(s))await syncDesktop(await native('showPanel',{id:s.id}));else{const tabs=await chrome.tabs.query({active:true,lastFocusedWindow:true});if(tabs[0])await chrome.tabs.sendMessage(tabs[0].id,{type:'toggleLecturePanel'});}}).catch(console.error);});
async function checkNavigation(details) {
  if (details.frameId !== 0 || details.tabId < 0) return;
  const s = await current();
  if(s?.source==='allowlist'){await allowlist.checkTab(details.tabId,details.url);return;}
  if (shouldBlock(details.url,s)) await chrome.tabs.update(details.tabId,{url:s?.lectureLock&&details.tabId===s.lockedTabId&&await lecture.owns(s)?s.lockedPageUrl||`https://www.youtube.com/watch?v=${s.lectures[0]}`:chrome.runtime.getURL('blocked.html')});
}
for (const event of [chrome.webNavigation.onCommitted, chrome.webNavigation.onHistoryStateUpdated, chrome.webNavigation.onReferenceFragmentUpdated]) {
  event.addListener(details => serial(() => checkNavigation(details)).catch(console.error));
}
// A native port receives state changes without a localhost server or URL polling.
bridge.connect();
