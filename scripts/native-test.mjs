import {spawn,spawnSync} from 'node:child_process';
import {resolve,join} from 'node:path';
import {mkdir,readFile,writeFile,rename} from 'node:fs/promises';
import assert from 'node:assert/strict';
const dir=resolve('.test-output/native-'+crypto.randomUUID());await mkdir(dir,{recursive:true});
const exe=resolve(process.argv[2]||'dist/FocusHost.exe');
const compiler=join(process.env.WINDIR,'Microsoft.NET/Framework64/v4.0.30319/csc.exe');
const target=resolve(dir,'FocusDisposableTarget.exe'),other=resolve(dir,'FocusDisposableOther.exe');
for(const path of [target,other]) {const result=spawnSync(compiler,['/nologo','/target:winexe',`/out:${path}`,resolve('tests/fixtures/DisposableApp.cs')],{encoding:'utf8',windowsHide:true});assert.equal(result.status,0,result.stdout+result.stderr);}
function native(message){return new Promise((done,fail)=>{
 const child=spawn(exe,[],{windowsHide:true,env:{...process.env,FOCUS_TEST_DATA_DIR:dir}});const chunks=[];
 child.on('error',fail);child.stdout.on('data',x=>chunks.push(x));
 child.on('exit',code=>{try{assert.equal(code,0);const out=Buffer.concat(chunks);assert.equal(out.readInt32LE(0),out.length-4);done(JSON.parse(out.subarray(4).toString()));}catch(e){fail(e);}});
 const body=Buffer.from(JSON.stringify(message));const size=Buffer.alloc(4);size.writeInt32LE(body.length);child.stdin.end(Buffer.concat([size,body]));
});}
const initial=await native({command:'status'});assert.equal(initial.ok,true);assert.equal(initial.active,false);
const id=crypto.randomUUID();
const session={id,startedAt:Date.now(),endsAt:Date.now()+60000,level:'easy',studyApps:[],blockedApps:[]};
const started=await native({command:'start',session});assert.equal(started.ok,true);assert.equal(started.id,id);
try {
 assert.equal((await native({command:'start',session:{...session,id:crypto.randomUUID()}})).ok,false);
 assert.equal((await native({command:'finish',id})).ok,false);
 const exit=await native({command:'requestExit',id});assert.equal(exit.ok,true);assert.ok(exit.exitAt>Date.now()+28000);
 assert.equal((await native({command:'requestExit',id})).exitAt,exit.exitAt);
 assert.equal((await native({command:'cancelExit',id:'wrong'})).ok,false);
 const cancelled=await native({command:'cancelExit',id});
 assert.equal(cancelled.ok,true);assert.equal(cancelled.exitAt,null);assert.equal(cancelled.active,true);
 assert.equal(cancelled.session.endsAt,session.endsAt);
 assert.equal(cancelled.emergencyRemaining,started.emergencyRemaining);
 assert.equal((await native({command:'finish',id})).ok,false);
 assert.equal((await native({command:'cancelExit',id})).ok,true);
 await new Promise(resolve=>setTimeout(resolve,50));
 assert.ok((await native({command:'requestExit',id})).exitAt>exit.exitAt);
 assert.equal((await native({command:'finish',id:'wrong'})).ok,false);
 assert.equal((await native({command:'rollback',id})).ok,true);
 assert.equal((await native({command:'cancelExit',id})).ok,false);
 assert.equal((await native({command:'status'})).active,false);
 const state=JSON.parse(await readFile(resolve(dir,'session.json'),'utf8'));assert.equal(state.stopped,true);
 console.log('Native protocol/lifecycle checks passed using isolated state and zero app targets.');
 const selected=spawn(target,[],{windowsHide:true}),unselected=spawn(other,[],{windowsHide:true});
 try {
  const next={...session,id:crypto.randomUUID(),startedAt:Date.now(),endsAt:Date.now()+60000,blockedApps:[target]};
  const result=await native({command:'start',session:next});assert.equal(result.ok,true);assert.ok(result.guardPid>0);
  await new Promise((done,fail)=>{const timer=setTimeout(()=>fail(new Error('Disposable target was not blocked within 14 seconds')),14000);selected.once('exit',()=>{clearTimeout(timer);done();});});
  assert.equal(unselected.exitCode,null);
  console.log('Real Windows enforcement check passed: only the explicitly selected disposable test executable was closed.');
  // Capture the tested worker's footprint; this is a short sample, not a lecture benchmark.
  const sample=spawnSync('powershell.exe',['-NoProfile','-Command',`Get-Process -Id ${result.guardPid} | Select-Object Id,WorkingSet64,PrivateMemorySize64,CPU | ConvertTo-Json -Compress`],{encoding:'utf8',windowsHide:true});
  console.log('Short guard resource snapshot:',sample.stdout.trim()||sample.stderr.trim());
 } finally {if(selected.exitCode===null)selected.kill();if(unselected.exitCode===null)unselected.kill();}
} finally {
 await new Promise((done,fail)=>{const p=spawn(exe,['--recover'],{windowsHide:true,env:{...process.env,FOCUS_TEST_DATA_DIR:dir}});p.on('exit',done);p.on('error',fail);});
}
// Exercise the same push bridge used by the desktop app, without registry setup.
const watch=spawn(exe,[],{windowsHide:true,env:{...process.env,FOCUS_TEST_DATA_DIR:dir}});
let pending=Buffer.alloc(0),snapshots=[],waiters=[];
watch.stdout.on('data',chunk=>{pending=Buffer.concat([pending,chunk]);while(pending.length>=4&&pending.length>=4+pending.readInt32LE(0)){const length=pending.readInt32LE(0);const value=JSON.parse(pending.subarray(4,4+length));pending=pending.subarray(4+length);snapshots.push(value);for(const w of [...waiters])if(w.predicate(value)){waiters=waiters.filter(x=>x!==w);clearTimeout(w.timer);w.resolve(value);}}});
function snapshot(predicate){const found=snapshots.find(predicate);if(found)return Promise.resolve(found);return new Promise((resolve,reject)=>{const w={predicate,resolve,timer:setTimeout(()=>reject(new Error('Native state push timed out')),5000)};waiters.push(w);});}
const watchBody=Buffer.from(JSON.stringify({command:'watch',clientVersion:7}));const watchSize=Buffer.alloc(4);watchSize.writeInt32LE(watchBody.length);watch.stdin.write(Buffer.concat([watchSize,watchBody]));
try{
 await snapshot(x=>x.browserConnected===true);
 async function rpcCall(message){const requestId=crypto.randomUUID(),body=Buffer.from(JSON.stringify({...message,requestId})),size=Buffer.alloc(4);size.writeInt32LE(body.length);watch.stdin.write(Buffer.concat([size,body]));return await snapshot(x=>x.requestId===requestId);}
 const replies=await Promise.all([rpcCall({command:'status'}),rpcCall({command:'status'})]);
 for(const reply of replies){assert.equal(reply.ok,true);assert.equal(reply.hostPid,watch.pid);}
 assert.equal((await rpcCall({command:'not-a-command'})).ok,false);
 const shared={...session,id:crypto.randomUUID(),source:'desktop',startedAt:Date.now(),endsAt:Date.now()+60000,sites:['web.whatsapp.com'],lectures:['dQw4w9WgXcQ'],tasks:[{text:'Shared test task',done:false}]};
 assert.equal((await native({command:'start',session:shared})).ok,true);
 const pushed=await snapshot(x=>x.active&&x.session?.id===shared.id);assert.deepEqual(pushed.session.sites,['web.whatsapp.com']);
 assert.equal((await native({command:'lectureTick',id:shared.id,video:'dQw4w9WgXcQ',seconds:5})).ok,true);
 assert.equal((await native({command:'desktopState'})).session.lectureSeconds.dQw4w9WgXcQ,5);
 const exit=await rpcCall({command:'requestExit',id:shared.id});assert.equal(exit.ok,true);assert.equal(exit.hostPid,watch.pid);assert.ok(exit.exitAt>Date.now());
 const stateFile=resolve(dir,'session.json');const data=JSON.parse(await readFile(stateFile,'utf8'));data.exitAt=Date.now()-1;
 await writeFile(stateFile+'.test',JSON.stringify(data));await rename(stateFile+'.test',stateFile);
 assert.equal((await native({command:'finish',id:shared.id})).ok,true);
 await snapshot(x=>x.session?.id===shared.id&&!x.active);
 assert.equal((await native({command:'task',id:shared.id,index:0,done:true})).ok,true);
 assert.equal((await native({command:'desktopState'})).history[0].tasks[0].done,true);
 console.log('Persistent native RPC (same PID), concurrent framing, state push, playback samples, shared history and task ticks passed. No browser registry settings changed.');
}finally{watch.stdin.end();await new Promise(resolve=>{watch.once('exit',resolve);setTimeout(()=>{if(watch.exitCode===null)watch.kill();resolve();},2000);});}
