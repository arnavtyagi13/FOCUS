import test from 'node:test';
import assert from 'node:assert/strict';
import {createLectureSession,playbackState,remainingSeconds} from '../extension/lecture.js';
import {createLectureController} from '../extension/lecture-controller.js';
import {shouldBlock,buildRules} from '../extension/core.js';

const tab={id:7,windowId:3,url:'https://www.youtube.com/watch?v=abcdefghijk',title:'Chemistry lecture',active:true};
const window={state:'maximized',focused:true,left:0,top:0,width:1200,height:800};
function harness({failStart=false,failRules=false}={}){
  const db={},calls=[],windows=[];let session=null,installed=[];const currentWindow={...window};
  const api={scripting:{executeScript:async()=>[{frameId:0,result:{area:100000}}]},runtime:{getURL:path=>`chrome-extension://test/${path}`},declarativeNetRequest:{getDynamicRules:async()=>installed},storage:{local:{get:async key=>({[key]:db[key]}),set:async data=>{Object.assign(db,structuredClone(data));if(data.session)session=data.session;},remove:async key=>{delete db[key];if(key==='session')session=null;}}},
    tabs:{get:async()=>tab,update:async(...args)=>calls.push(['tab',...args]),remove:async id=>calls.push(['remove',id])},windows:{get:async()=>({...currentWindow}),update:async(id,data)=>{windows.push({id,...data});Object.assign(currentWindow,data);}},alarms:{create:async()=>{}}};
  const native=async(command,data)=>{
    calls.push([command,data]);
    if(command==='prepareLecture')return {browserHandle:'1234',browserPid:44,browserStarted:'777'};
    if(command==='startLecture'){if(failStart)throw new Error('Guard unavailable');return {session:data.session};}
    if(command==='status')return {active:!!session&&!session.stopped,session,guardResponsive:true};
    if(command==='requestExit')return {exitAt:Date.now()+30000};
    if(command==='cancelExit')return {session:{...session,exitAt:null}};
    return {session:{...session,playback:data.playback}};
  };
  const controller=createLectureController({api,native,current:async()=>session,rules:async value=>{calls.push(['rules',value]);if(value&&failRules)throw new Error('Rules unavailable');installed=buildRules(value,'chrome-extension://test/blocked.html');},notifyTabs:async()=>{}});
  const sender={tab:{id:tab.id},url:tab.url,frameId:0};
  return {controller,db,calls,windows,sender,get session(){return session;}};
}
test('lecture time is a fixed wall-clock deadline independent of every playback state',()=>{
  const session=createLectureSession({minutes:20,level:'hard'},tab,window,1000);
  for(const playback of ['playing','paused','buffering','ended']){session.playback=playback;assert.equal(session.endsAt,1201000);assert.equal(remainingSeconds(session,61000),1140);}
  assert.equal(remainingSeconds(session,1202000),0);
  assert.equal(playbackState({paused:true,ended:false}),'paused');
  assert.equal(playbackState({paused:false,ended:false,readyState:2}),'buffering');
  assert.equal(playbackState({paused:false,ended:false,readyState:4}),'playing');
  assert.equal(playbackState({paused:false,ended:true,readyState:4}),'ended');
});
test('lecture rules exclude every unrelated website but retain the selected watch URL',()=>{
  const session=createLectureSession({minutes:20,level:'easy'},tab,window);
  assert.equal(shouldBlock('https://web.whatsapp.com/',session),true);
  assert.equal(shouldBlock('https://example.com/',session),true);
  assert.equal(shouldBlock('https://youtube.com/watch?v=zyxwvutsrqp',session),true);
  assert.equal(shouldBlock(tab.url,session),false);
  const rules=buildRules(session,'chrome-extension://test/blocked.html');
  assert.ok(rules.some(r=>r.condition.regexFilter==='^https?://'));
  assert.ok(rules.some(r=>r.action.type==='allow'&&new RegExp(r.condition.regexFilter).test(tab.url)));
});
test('starts from the browser-authoritative tab and stores recovery state without preferences',async()=>{
  const h=harness();const result=await h.controller.start({minutes:20,level:'hard'},h.sender);
  assert.equal(result.session.lockedTabId,tab.id);assert.equal(result.session.lectureTitle,tab.title);
  assert.deepEqual(Object.keys(h.db).sort(),['bridgeId','session']);
  assert.equal(h.windows[0].state,'fullscreen');assert.ok(h.calls.some(c=>c[0]==='startLecture'));
});
test('failed native startup restores the original window and leaves no session',async()=>{
  const h=harness({failStart:true});await assert.rejects(h.controller.start({minutes:20,level:'easy'},h.sender),/Guard unavailable/);
  assert.equal(h.db.session,undefined);assert.equal(h.windows.at(-1).state,'maximized');
});
test('failed browser rules cancel a started guard and roll back fullscreen',async()=>{
  const h=harness({failRules:true});await assert.rejects(h.controller.start({minutes:20,level:'easy'},h.sender),/Rules unavailable/);
  assert.ok(h.calls.some(c=>c[0]==='cancelLecture'));assert.equal(h.db.session,undefined);assert.equal(h.windows.at(-1).state,'maximized');
});
test('playback and exit messages are bound to the selected owner tab',async()=>{
  const h=harness();const {session}=await h.controller.start({minutes:20,level:'hard'},h.sender);
  await assert.rejects(h.controller.playback(session,{...h.sender,tab:{id:99}},'playing'),/selected lecture/);
  await assert.rejects(h.controller.playback(session,h.sender,'unknown'),/Invalid playback/);
  const result=await h.controller.playback(session,h.sender,'buffering');assert.equal(result.session.endsAt,session.endsAt);
  await h.controller.exit(session,h.sender,'');assert.ok(h.calls.some(c=>c[0]==='requestExit'));
});
test('closing the selected tab cancels the guard and restores browser state',async()=>{
  const h=harness();await h.controller.start({minutes:20,level:'extreme'},h.sender);await h.controller.removed(tab.id);
  assert.ok(h.calls.some(c=>c[0]==='cancelLecture'));assert.equal(h.db.session,undefined);assert.equal(h.windows.at(-1).state,'maximized');
});

test('cancelling lecture exit preserves the session and requires its owner',async()=>{
  const h=harness();const {session}=await h.controller.start({minutes:20,level:'hard'},h.sender);
  const requested=await h.controller.exit(session,h.sender,'');
  await assert.rejects(h.controller.control(requested.session,{...h.sender,tab:{id:99}},'cancelExit'),/selected lecture/);
  const result=await h.controller.control(requested.session,h.sender,'cancelExit');
  assert.equal(result.session.exitAt,null);assert.equal(result.session.endsAt,session.endsAt);
  assert.equal(result.session.id,session.id);assert.ok(h.calls.some(c=>c[0]==='cancelExit'));
  assert.equal(h.calls.filter(c=>c[0]==='rules').length,1);
});

test('new tabs are rejected, existing-window focus is restored, and old queued events are preserved',async()=>{
 const h=harness();const {session}=await h.controller.start({minutes:20,level:'hard'},h.sender);
 await h.controller.created({id:90},session.startedAt-1);assert.equal(h.calls.filter(c=>c[0]==='remove').length,0);
 await h.controller.created({id:91},session.startedAt+1);assert.deepEqual(h.calls.filter(c=>c[0]==='remove'),[['remove',91]]);
 await h.controller.created({id:session.lockedTabId},session.startedAt+2);assert.equal(h.calls.filter(c=>c[0]==='remove').length,1);
 await h.controller.windowFocused(99);assert.equal(h.windows.at(-1).id,session.lockedWindowId);
 h.db.bridgeId='another-profile';await h.controller.created({id:92},session.startedAt+3);assert.equal(h.calls.filter(c=>c[0]==='remove').length,1);
});
