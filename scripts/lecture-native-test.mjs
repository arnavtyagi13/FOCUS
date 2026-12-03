import {spawn} from 'node:child_process';
import {mkdir,readFile,writeFile} from 'node:fs/promises';
import {resolve} from 'node:path';
import assert from 'node:assert/strict';

const exe=resolve(process.argv[2]||'dist/FocusHost.exe');
const dir=resolve('.test-output/lecture-native-'+crypto.randomUUID());await mkdir(dir,{recursive:true});
const env={...process.env,FOCUS_TEST_DATA_DIR:dir};
function run(args=[],message){return new Promise((done,fail)=>{
  const child=spawn(exe,args,{windowsHide:true,env});const output=[];child.on('error',fail);child.stdout.on('data',b=>output.push(b));
  child.on('exit',code=>{try{assert.equal(code,0);const buffer=Buffer.concat(output);done(message?JSON.parse(buffer.subarray(4).toString()):buffer.toString());}catch(error){fail(error);}});
  if(message){const data=Buffer.from(JSON.stringify(message));const size=Buffer.alloc(4);size.writeInt32LE(data.length);child.stdin.end(Buffer.concat([size,data]));}
});}
const call=message=>run([],message);
// Allowlist handshake and validation: no Windows guard is started by these requests.
await call({command:'reportProfile',profile:{clientId:'allowlist-fixture',browser:'Chrome',tabs:[{id:1,windowId:1,url:'https://study.test/lesson',title:'Study'}]}});
assert.equal((await call({command:'status'})).profiles[0].tabs[0].title,'Study');
const prepared=await call({command:'prepareAllowlist',input:{id:crypto.randomUUID(),clients:['allowlist-fixture']}});
await call({command:'reportReady',requestId:'stale',reply:{clientId:'allowlist-fixture',windows:[],error:''}});
assert.equal((await call({command:'status'})).ready.length,0);
await call({command:'reportReady',requestId:prepared.request.id,reply:{clientId:'allowlist-fixture',windows:[],error:'Binding failed'}});
assert.equal((await call({command:'status'})).ready[0].error,'Binding failed');
await call({command:'completeRequest',requestId:prepared.request.id,error:'Cancelled'});
await call({command:'reportReady',requestId:prepared.request.id,reply:{clientId:'allowlist-fixture',windows:[],error:''}});
assert.equal((await call({command:'status'})).ready[0].error,'Binding failed','Late readiness must not overwrite a cancelled transaction');
const explicit={id:crypto.randomUUID(),source:'allowlist',level:'easy',startedAt:Date.now(),endsAt:Date.now()+60000,durationMs:60000,allowedApps:[],allowedResources:[],browserWindows:[]};
for(const [patch,pattern] of [[{},/at least one/],[{allowedResources:[{kind:'url',value:'https://name:secret@example.test'}]},/normal website/],[{allowedResources:[{kind:'site',value:'https://pw.live/course'}]},/only the domain/],[{allowedResources:[{kind:'url',value:'https://study.test/lesson'}]},/Connect a browser/],[{allowedApps:['relative.exe']},/existing local executable/]]){
  const result=await call({command:'startAllowlist',session:{...explicit,...patch}});assert.equal(result.ok,false);assert.match(result.error,pattern);
}
console.log('Native allowlist checks passed: profile inventory, readiness transaction, late-result rejection, invalid selections and missing browser binding. No session started.');
console.log((await run(['--lecture-self-test'])).trim());
console.log((await run(['--lecture-hook-test'])).trim());
console.log((await run(['--budget-self-test',resolve(dir,'calendar-unit')])).trim());
await run(['--recover']);
assert.equal((await call({command:'verifyBrowser',browser:'unsupported'})).ok,false);
const setup=await call({command:'verifyBrowser',browser:'chrome'});assert.equal(setup.request.browser,'chrome');assert.equal(setup.request.kind,'connect');
await call({command:'completeRequest',requestId:'stale',error:''});assert.equal((await call({command:'status'})).request.completedAt,undefined);
await call({command:'completeRequest',requestId:setup.request.id,error:''});assert.ok((await call({command:'status'})).request.completedAt);
const discovery=await call({command:'discoverLecture'});const request=discovery.request;
const candidate={clientId:'fixture',title:'Chemistry',platform:'youtube',platformLabel:'YouTube',identity:'https://www.youtube.com/watch?v=abcdefghijk',url:'https://www.youtube.com/watch?v=abcdefghijk',activityAt:Date.now(),tabId:1,windowId:1};
assert.equal((await call({command:'reportCandidate',requestId:request.id,clientId:'fixture',candidate})).ok,true);
assert.equal((await call({command:'status'})).candidate.title,'Chemistry');
const queued=await call({command:'startDetected',input:{minutes:30,level:'hard'}});assert.equal(queued.request.clientId,'fixture');assert.equal(queued.request.input.minutes,30);
await call({command:'completeRequest',requestId:queued.request.id,error:'Fixture only'});assert.equal((await call({command:'status'})).request.error,'Fixture only');
const session={id:crypto.randomUUID(),source:'lecture',lectureLock:true,startedAt:Date.now(),endsAt:Date.now()+60000,level:'hard',lectures:['abcdefghijk'],sites:[],studyApps:[],blockedApps:[],tasks:[],browserHandle:'0',browserPid:0,browserStarted:'0',lockedTabId:1,lockedWindowId:1,previousWindow:{state:'normal'},ownerClientId:crypto.randomUUID()};
const rejected=await call({command:'startLecture',session});assert.equal(rejected.ok,false);assert.match(rejected.error,/lecture window/);
// Recovery fixtures only: no guard can target this invalid window, and no lock starts.
const passiveProcess=spawn(exe,[],{windowsHide:true,env});
try{
  await writeFile(resolve(dir,'session.json'),JSON.stringify({...session,stopped:false,exitAt:null,guardPid:passiveProcess.pid,lastBrowserAt:Date.now()}));
  const state=await call({command:'lectureState',id:session.id,playback:'buffering'});assert.equal(state.ok,true);assert.equal(state.session.endsAt,session.endsAt);
  assert.equal((await call({command:'lectureState',id:session.id,playback:'unknown'})).ok,false);
  const paused=await call({command:'pauseLecture',id:session.id});assert.ok(paused.session.timerPausedAt>0);
  let pauseFixture=JSON.parse(await readFile(resolve(dir,'session.json'),'utf8'));pauseFixture.endsAt=Date.now()-1;pauseFixture.remainingMs=60000;await writeFile(resolve(dir,'session.json'),JSON.stringify(pauseFixture));
  assert.equal((await call({command:'status'})).active,true);
  const resumed=await call({command:'resumeLecture',id:session.id});assert.equal(resumed.session.timerPausedAt,null);assert.ok(resumed.session.endsAt>Date.now()+58000);
  const exit=await call({command:'requestExit',id:session.id});assert.ok(exit.exitAt>Date.now()+290000);
  let fixture=JSON.parse(await readFile(resolve(dir,'session.json'),'utf8'));fixture.exitAt=Date.now()-1;await writeFile(resolve(dir,'session.json'),JSON.stringify(fixture));
  assert.equal((await call({command:'finish',id:session.id,confirmation:'WRONG'})).ok,false);
  assert.equal((await call({command:'finish',id:session.id,confirmation:'END'})).ok,true);
  fixture={...fixture,stopped:false,level:'extreme'};await writeFile(resolve(dir,'session.json'),JSON.stringify(fixture));
  assert.equal((await call({command:'requestExit',id:session.id})).ok,false);assert.equal((await call({command:'finish',id:session.id,confirmation:'END'})).ok,false);
  assert.equal((await call({command:'status'})).emergencyRemaining,2);
  for(let i=0;i<3;i++){
    const quotaFixture={...fixture,id:crypto.randomUUID(),stopped:false,guardPid:passiveProcess.pid,lastGuardAt:Date.now()};await writeFile(resolve(dir,'session.json'),JSON.stringify(quotaFixture));
    const override=await call({command:'voluntaryEmergency',id:quotaFixture.id});assert.equal(override.ok,i<2);
    if(i===2){assert.equal((await call({command:'status'})).active,true);await run(['--recover']);assert.equal((await call({command:'status'})).active,false);assert.equal((await call({command:'status'})).emergencyRemaining,0);}
  }
  await writeFile(resolve(dir,'session.json'),JSON.stringify({...fixture,stopped:false,guardPid:passiveProcess.pid,lastGuardAt:Date.now()-7000}));
  const stale=await call({command:'status'});assert.equal(stale.active,false);assert.equal(stale.session.finishReason,'guard-unresponsive');
  await writeFile(resolve(dir,'session.json'),JSON.stringify({...fixture,stopped:false,guardPid:passiveProcess.pid}));
}finally{passiveProcess.stdin.end();await new Promise(resolve=>{passiveProcess.once('exit',resolve);setTimeout(()=>{if(passiveProcess.exitCode===null)passiveProcess.kill();resolve();},2000);});}
await writeFile(resolve(dir,'session.json'),JSON.stringify({...session,stopped:false,guardPid:process.pid,lastGuardAt:Date.now()-7000}));
// A different executable is not accepted as the guard, even with a live PID.
assert.equal((await call({command:'status'})).guardResponsive,false);
await writeFile(resolve(dir,'session.json'),JSON.stringify({...session,stopped:false,guardPid:passiveProcess.pid}));
const stopped=await call({command:'status'});assert.equal(stopped.active,false);assert.equal(stopped.session.finishReason,'guard-lost');
const saved=JSON.parse(await readFile(resolve(dir,'session.json'),'utf8'));assert.equal(saved.stopped,true);
assert.equal((await call({command:'cancelLecture',id:session.id})).ok,true);
console.log('Native lecture checks passed: invalid target rejected, independent deadline, playback validation, missing-guard fail-open recovery.');
