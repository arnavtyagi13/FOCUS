import {createLectureSession, PLAYBACK_STATES} from './lecture.js';
import {canFinishExit} from './core.js';
import {withDeadline} from './async-limit.js';
import {inspectRestrictions} from './restriction-health.js';
import {platformFor,matchesLecture,probePlayer,selectPlayer} from './platforms.js';

/** Browser orchestration; Windows enforcement stays behind the authenticated native bridge. */
export function createLectureController({api, native, current, rules, notifyTabs,onEnded=()=>{}}) {
  async function waitForWindowState(id,state) {
    for(let attempt=0;attempt<60;attempt++){
      if((await api.windows.get(id)).state===state)return;
      await new Promise(resolve=>setTimeout(resolve,50));
    }
    throw new Error('The browser window did not finish changing state. Focus was cancelled.');
  }
  async function clientId() {
    const data = await api.storage.local.get('bridgeId');
    if (data.bridgeId) return data.bridgeId;
    const id = crypto.randomUUID();
    await api.storage.local.set({bridgeId:id}); // installation identity, never study preferences
    return id;
  }
  async function owns(session) { return session?.source === 'lecture' && session.ownerClientId === await clientId(); }
  async function restore(session) {
    if (!await owns(session)) return;
    try {
      const previous = session.previousWindow;
      const update = {state: previous.state || 'normal'};
      if (update.state === 'normal') for (const key of ['left','top','width','height']) {
        if (Number.isInteger(previous[key])) update[key] = previous[key];
      }
      try {await api.windows.update(session.lockedWindowId, update);}
      catch {await api.windows.update(session.lockedWindowId,{state:update.state});}
      await waitForWindowState(session.lockedWindowId,update.state);
    } catch { /* A closed browser window needs no restoration. */ }
  }
  async function start(input, sender) {
    if (await current()) throw new Error('A focus session is already running.');
    const tab = await api.tabs.get(sender.tab.id);
    if (sender.frameId !== 0 || !platformFor(tab.url) || tab.url !== sender.url) throw new Error('Start from the current supported lecture.');
    const window = await api.windows.get(tab.windowId);
    if (!tab.active || (!window.focused&&!sender.fromDesktop)) throw new Error('Click Start from the active lecture window.');
    let candidate=null;
    if(api.scripting){const frames=await withDeadline(api.scripting.executeScript({target:{tabId:tab.id,allFrames:true},func:probePlayer}),2000,'The player did not respond.');candidate=selectPlayer(frames,platformFor(tab.url));if(!candidate)throw new Error('A usable lecture player was not detected.');candidate={frameId:candidate.frameId,...candidate.result};}
    const session = createLectureSession(input,tab,window,Date.now(),candidate);
    session.ownerClientId = await clientId();
    const capture = await native('prepareLecture');
    for (const key of ['browserHandle','browserPid','browserStarted','browserWasTopmost']) session[key] = capture[key];
    let started = false;
    try {
      await api.windows.update(tab.windowId,{state:'fullscreen',focused:true});
      await waitForWindowState(tab.windowId,'fullscreen');
      if(sender.expiresAt&&Date.now()>sender.expiresAt)throw new Error('Lecture detection took too long. Return to Focus and try again.');
      const result = await native('startLecture',{session}); started = true;
      const next = {...session,...result.session,native:true};
      if(api.scripting){
        const frames=api.webNavigation?.getAllFrames?await api.webNavigation.getAllFrames({tabId:tab.id}):[];
        const ids=new Set([0,next.lockedFrameId||0]);let frame=frames.find(f=>f.frameId===next.lockedFrameId);
        while(frame&&frame.parentFrameId>=0){ids.add(frame.parentFrameId);frame=frames.find(f=>f.frameId===frame.parentFrameId);}
        await api.scripting.executeScript({target:{tabId:tab.id,frameIds:[...ids]},files:['youtube.js']});
      }
      await api.storage.local.set({session:next});
      await rules(next);
      const check=await inspectRestrictions(api,native,next);
      if(!check.ok)throw new Error('Restriction checks failed. Focus was cancelled safely.');
      if(sender.expiresAt&&Date.now()>sender.expiresAt)throw new Error('Startup took too long. Focus was cancelled safely.');
      await api.alarms.create('sessionEnd',{when:next.endsAt});
      await notifyTabs(next);
      return {session:next};
    } catch (error) {
      onEnded(session.id);
      const cleanup=[];
      if (started) await native('cancelLecture',{id:session.id}).catch(e=>cleanup.push(e.message));
      await rules(null).catch(e=>cleanup.push(e.message));
      await api.storage.local.remove('session');
      await restore(session);
      if(cleanup.length)error.message+=" Cleanup needs attention: "+cleanup.join("; ");
      throw error;
    }
  }
  async function fromOwner(session,sender,media=false) {
    if (!await owns(session)||sender.tab?.id!==session.lockedTabId||sender.frameId!==(media?(session.lockedFrameId||0):0)||(!media&&!matchesLecture(sender.url,session)))throw new Error('Use the controls on your selected lecture.');
  }
  async function playback(session,sender,state) {
    await fromOwner(session,sender,true);
    if (!PLAYBACK_STATES.includes(state)) throw new Error('Invalid playback state.');
    const result = await native('lectureState',{id:session.id,playback:state});
    return {session:{...session,...result.session},emergencyRemaining:result.emergencyRemaining};
  }
  async function exit(session,sender,confirmation) {
    await fromOwner(session,sender);
    const command = canFinishExit(session) ? 'finish' : 'requestExit';
    const result = await native(command,{id:session.id,confirmation});
    if (command === 'finish') {
      onEnded(session.id);
      await rules(null); await api.storage.local.remove('session'); await restore(session); await notifyTabs(null);
      return {session:null};
    }
    const next = {...session,...result.session,exitAt:result.exitAt};
    await api.storage.local.set({session:next}); return {session:next};
  }
  async function control(session,sender,command,extra={}){
    await fromOwner(session,sender);
    const result=await native(command,{id:session.id,...extra});
    const next={...session,...result.session};await api.storage.local.set({session:next});
    if(command==='voluntaryEmergency'){onEnded(session.id);await rules(null);await api.storage.local.remove('session');await restore(session);await notifyTabs(null);return {session:null,emergencyRemaining:result.emergencyRemaining};}
    if(next.timerPausedAt)await api.alarms.clear('sessionEnd');else await api.alarms.create('sessionEnd',{when:next.endsAt});
    return {session:next,emergencyRemaining:result.emergencyRemaining};
  }
  async function cancel(session,reason) {
    if (!await owns(session)) return;
    onEnded(session.id);
    let warning=null;
    try {await native('cancelLecture',{id:session.id,reason});}
    catch(error){warning='Windows did not confirm recovery. Hold Ctrl + Alt + Shift + F12 for 8 seconds if input remains restricted. '+error.message;console.warn(warning);}
    await rules(null); await api.storage.local.remove('session'); await restore(session); await notifyTabs(null);
    return warning;
  }
  async function activated(info) {
    const session = await current();
    if (!await owns(session) || info.tabId === session.lockedTabId) return;
    await api.tabs.update(session.lockedTabId,{active:true});
    await api.windows.update(session.lockedWindowId,{focused:true,state:'fullscreen'});
  }
  async function created(tab,createdAt=Date.now()) {
    const session=await current();
    if(!await owns(session)||tab.id===session.lockedTabId||createdAt<session.startedAt)return;
    // Only tabs created during this session are closed. Existing tabs retain their work.
    await api.tabs.update(session.lockedTabId,{active:true});
    await api.windows.update(session.lockedWindowId,{focused:true,state:'fullscreen'});
    await api.tabs.remove(tab.id).catch(()=>{});
  }
  async function windowFocused(windowId) {
    if(!Number.isInteger(windowId)||windowId<0)return;
    const session=await current();
    if(!await owns(session)||windowId===session.lockedWindowId)return;
    await api.tabs.update(session.lockedTabId,{active:true});
    await api.windows.update(session.lockedWindowId,{focused:true,state:'fullscreen'});
  }
  async function health(session,sender) {
    await fromOwner(session,sender);
    let result;
    try {result=await inspectRestrictions(api,native,session);}
    catch(error){result={ok:false,checkedAt:Date.now(),error:error.message};}
    if(!result.ok){const warning=await cancel(session,'restriction-failed');if(warning)result.error=[result.error,warning].filter(Boolean).join(' ');}
    return result;
  }
  async function removed(tabId) {
    const session = await current();
    if (session?.source === 'lecture' && session.lockedTabId === tabId) await cancel(session,'tab-closed');
  }
  return {start,playback,exit,cancel,restore,owns,activated,removed,control,clientId,created,windowFocused,health};
}
