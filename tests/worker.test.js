import test from 'node:test';
import assert from 'node:assert/strict';
const listeners={},db={},nativeCalls=[],updates=[];
let activeRules=[],nativeFailure=false,nativeStatus=null;
const event=name=>({addListener:fn=>{listeners[name]=fn;}});
const nativePort={onMessage:event('nativeUpdate'),onDisconnect:event('nativeDisconnect'),postMessage:message=>{if(message.command!=='watch')queueMicrotask(async()=>{try{const response=await chrome.runtime.sendNativeMessage('fixture',message);listeners.nativeUpdate({...response,rpcId:message.rpcId});}catch(error){chrome.runtime.lastError={message:error.message};listeners.nativeDisconnect();delete chrome.runtime.lastError;}});}};
globalThis.chrome={
  runtime:{id:'test',getURL:path=>`chrome-extension://test/${path}`,connectNative:()=>nativePort,sendNativeMessage:async(host,msg)=>{nativeCalls.push(msg);if(nativeFailure)throw new Error('Helper missing');return msg.command==='status'?(nativeStatus||{ok:true,active:false,session:db.session?{...db.session,stopped:true}:null}):{ok:true,appSeconds:{}};},onMessage:event('message'),onInstalled:event('installed'),onStartup:event('startup')},
  storage:{local:{get:async keys=>Object.fromEntries((Array.isArray(keys)?keys:[keys]).map(k=>[k,structuredClone(db[k])])),set:async values=>Object.assign(db,structuredClone(values)),remove:async k=>{delete db[k];}}},
  declarativeNetRequest:{getDynamicRules:async()=>activeRules,updateDynamicRules:async({addRules})=>{activeRules=addRules;}},
  alarms:{create:async()=>{},clear:async()=>{},onAlarm:event('alarm')},
  tabs:{query:async()=>[],sendMessage:async()=>{},update:async(id,data)=>updates.push({id,...data}),get:async()=>({active:true,windowId:1}),onActivated:event('tabActivated'),onRemoved:event('tabRemoved')},
  windows:{get:async()=>({focused:true}),onFocusChanged:event('focusChanged')},action:{onClicked:event('action')},
  webNavigation:{onCommitted:event('committed'),onHistoryStateUpdated:event('history'),onReferenceFragmentUpdated:event('fragment')}
};
await import('../extension/worker.js');
const sender={id:'test',url:'chrome-extension://test/index.html'};
const call=(type,extra={},from=sender)=>new Promise(resolve=>listeners.message({type,...extra},from,resolve));
test('worker serializes starts, enforces exit, expires rules and protects native operations',async()=>{
  const input={minutes:1,level:'easy',sites:'web.whatsapp.com',tasks:'Finish exercise'};
  const [a,b]=await Promise.all([call('start',{input}),call('start',{input})]);
  assert.equal(a.ok,true);assert.equal(b.ok,false);assert.equal(activeRules.length,1);
  assert.equal((await call('finishExit')).ok,false);
  assert.equal((await call('requestExit')).ok,true);
  db.session.exitAt=Date.now()-1;
  assert.equal((await call('finishExit')).ok,true);assert.equal(activeRules.length,0);assert.equal(db.history.length,1);
  assert.equal((await call('task',{id:db.history[0].id,index:0,done:true})).ok,true);assert.equal(db.history[0].tasks[0].done,true);
  const untrusted=await call('chooseApps',{}, {id:'test',url:'https://youtube.com/watch?v=abcdefghijk',tab:{id:1}});assert.equal(untrusted.ok,false);assert.equal(nativeCalls.length,0);
  const foreign=await call('start',{input},{id:'other',url:sender.url});assert.equal(foreign.ok,false);
  await call('start',{input});db.session.endsAt=Date.now()-1;
  assert.equal((await call('state')).session,null);assert.equal(activeRules.length,0);assert.equal(db.history.length,2);
});
test('cancelling an early exit keeps blocking and restarts the full Hard delay',async()=>{
  const realNow=Date.now;let time=realNow();Date.now=()=>time;
  try{
    await call('start',{input:{minutes:20,level:'hard',sites:'example.com'}});
    const deadline=db.session.endsAt;
    await call('requestExit');assert.equal(db.session.exitAt,time+300000);
    time+=310000;
    assert.equal((await call('cancelExit')).ok,true);
    assert.equal(db.session.exitAt,null);assert.equal(db.session.endsAt,deadline);assert.ok(activeRules.length);
    assert.equal((await call('finishExit')).ok,false);
    await call('requestExit');assert.equal(db.session.exitAt,time+300000);
    await call('cancelExit');assert.equal((await call('cancelExit')).ok,true);
    db.session.endsAt=time-1;await call('state');
    assert.equal((await call('cancelExit')).ok,false);
  }finally{Date.now=realNow;}
});
test('expired browser rules recover even when native helper is unavailable',async()=>{
  await call('start',{input:{minutes:1,level:'extreme',sites:'example.com'}});
  db.session.native=true;db.session.endsAt=Date.now()-1;nativeFailure=true;
  const result=await call('state');assert.equal(result.ok,true);assert.equal(result.session,null);assert.equal(activeRules.length,0);assert.match(db.history[0].trackingIssue,/Connecting to Focus/);
});
test('lecture accounting includes the partial interval on pause and resets on focus change',async()=>{
  const realNow=Date.now;let time=realNow();Date.now=()=>time;
  try{
    await call('start',{input:{minutes:1,level:'easy',lectureLinks:'https://youtu.be/dQw4w9WgXcQ'}});
    const content={id:'test',url:'https://youtube.com/watch?v=dQw4w9WgXcQ',frameId:0,tab:{id:7}};
    await call('lectureTick',{playing:true},content);time+=10000;await call('lectureTick',{playing:false},content);
    assert.equal(db.session.lectureSeconds.dQw4w9WgXcQ,10);
    time+=10000;await call('lectureTick',{playing:true},content);listeners.focusChanged();time+=10000;await call('lectureTick',{playing:true},content);
    assert.equal(db.session.lectureSeconds.dQw4w9WgXcQ,10);
  }finally{Date.now=realNow;}
});
test('desktop sessions push rules to the browser and clear them on completion',async()=>{
  nativeFailure=false;
  const session={id:crypto.randomUUID(),source:'desktop',startedAt:Date.now(),endsAt:Date.now()+60000,level:'hard',exitAt:null,sites:['web.whatsapp.com'],lectures:['dQw4w9WgXcQ'],studyApps:[],blockedApps:[],tasks:[],appSeconds:{},lectureSeconds:{}};
  listeners.nativeUpdate({ok:true,active:true,session});
  const active=await call('state');assert.equal(active.session.id,session.id);assert.equal(active.session.native,true);assert.ok(activeRules.length>=3);
  await listeners.history({tabId:12,frameId:0,url:'https://youtube.com/watch?v=abcdefghijk'});
  await call('state');assert.equal(updates.at(-1).id,12);
  listeners.nativeUpdate({ok:true,active:false,session:{...session,stopped:true,reason:'early'}});
  const ended=await call('state');assert.equal(ended.session,null);assert.equal(activeRules.length,0);
});
test('a late native snapshot cannot reactivate a lecture after automatic unlock',async()=>{
  const lecture={id:crypto.randomUUID(),source:'lecture',lectureLock:true,ownerClientId:'another-profile',startedAt:Date.now(),endsAt:Date.now()+60000,level:'easy',exitAt:null,sites:[],lectures:['abcdefghijk'],studyApps:[],blockedApps:[],tasks:[],appSeconds:{},lectureSeconds:{}};
  listeners.nativeUpdate({ok:true,active:true,session:lecture});await call('state');
  db.session.endsAt=Date.now()-1;await call('state');assert.equal(db.session,undefined);
  listeners.nativeUpdate({ok:true,active:true,session:lecture});await call('state');
  assert.equal(db.session,undefined);assert.equal(activeRules.length,0);
});

test('native pause wins over an expired browser replica without dropping restrictions',async()=>{
 nativeFailure=false;db.bridgeId='local';
 const remote={id:crypto.randomUUID(),source:'lecture',lectureLock:true,native:true,ownerClientId:'local',startedAt:Date.now()-60000,endsAt:Date.now()-1,timerPausedAt:Date.now(),remainingMs:50000,revision:5,level:'hard',sites:[],lectures:['abcdefghijk'],studyApps:[],blockedApps:[],tasks:[]};
 nativeStatus={ok:true,active:true,session:remote};
 listeners.nativeUpdate(nativeStatus);await call('state');
 db.session.timerPausedAt=null;db.session.revision=4;
 const result=await call('state');assert.equal(result.session.timerPausedAt,remote.timerPausedAt);assert.ok(activeRules.length>0);
 nativeStatus={ok:true,active:false,session:{...remote,stopped:true,revision:6}};listeners.nativeUpdate(nativeStatus);await call('state');nativeStatus=null;
});

test('state reads apply a newer native pause before the old deadline expires',async()=>{
  const local={id:crypto.randomUUID(),source:'desktop',native:true,startedAt:Date.now(),endsAt:Date.now()+60000,level:'hard',revision:1,sites:[],lectures:[],tasks:[],appSeconds:{},studyApps:[],blockedApps:[]};
  db.session=local;
  nativeStatus={ok:true,active:true,id:local.id,session:{...local,revision:2,timerPausedAt:Date.now(),remainingMs:50000}};
  const result=await call('state');
  assert.equal(result.session.revision,2);
  assert.equal(result.session.timerPausedAt,nativeStatus.session.timerPausedAt);
  nativeStatus={ok:true,active:false,session:{...nativeStatus.session,stopped:true,revision:3}};
  await call('state');nativeStatus=null;
});
