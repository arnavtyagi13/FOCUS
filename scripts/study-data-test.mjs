// Isolated native RPC/state tests. Never launches a guard or restricts input.
import {spawnSync} from 'node:child_process';
import {mkdir,writeFile,readFile} from 'node:fs/promises';
import {resolve} from 'node:path';
import assert from 'node:assert/strict';
const helper=resolve(process.argv[2]||'dist/FocusHost.exe'),root=resolve('.test-output/study-data-'+crypto.randomUUID());await mkdir(root,{recursive:true});
function native(command,extra={},directory=root){
 const body=Buffer.from(JSON.stringify({command,...extra})),header=Buffer.alloc(4);header.writeInt32LE(body.length);
 const child=spawnSync(helper,[],{env:{...process.env,FOCUS_TEST_DATA_DIR:directory},input:Buffer.concat([header,body]),windowsHide:true,timeout:7000});
 assert.equal(child.status,0,child.stderr?.toString());return JSON.parse(child.stdout.subarray(4));
}
const self=spawnSync(helper,['--study-data-self-test',resolve(root,'unit')],{windowsHide:true,encoding:'utf8',timeout:10000});assert.equal(self.status,0,self.stderr);console.log(self.stdout.trim());
const now=Date.now(),id=crypto.randomUUID();
const seed={id,source:'allowlist',level:'hard',startedAt:now-2000,endsAt:now+60000,durationMs:60000,focusElapsedMs:0,focusRunningSince:now-2000,allowedApps:[],allowedResources:[],browserWindows:[],events:[],stopped:false,exitAt:null,exitWaitMs:2000};
await writeFile(resolve(root,'session.json'),JSON.stringify(seed));
let result=native('requestExit',{id});assert.equal(result.ok,true);assert.ok(result.exitAt>Date.now()+1000);
assert.equal(native('cancelExit',{id}).ok,true);assert.equal(native('pauseLecture',{id}).ok,true);
const paused=native('sessionRecords');assert.equal(paused.ok,true);
assert.equal(native('resumeLecture',{id}).ok,true);
result=native('requestExit',{id,exitWaitMs:1000});assert.ok(result.exitAt>Date.now()+1000,'RPC arguments shortened the immutable session wait');
assert.equal(native('cancelLecture',{id,reason:'restriction-failed',issue:'Test protection failure'}).ok,true);
result=native('sessionRecords');assert.equal(result.sessions.length,1);const record=result.sessions[0];assert.equal(record.reason,'restriction-failed');assert.equal(record.issue,'Test protection failure');
assert.deepEqual(record.events.map(e=>e.kind),['exit-requested','exit-cancelled','paused','resumed','exit-requested','ended']);assert.ok(record.focusMs>=1900&&record.focusMs<10000);
assert.equal(native('requestExit',{id}).ok,false);assert.equal(native('finish',{id,confirmation:'END'}).session.finishReason,'restriction-failed');
assert.equal(spawnSync(helper,['--recover'],{env:{...process.env,FOCUS_TEST_DATA_DIR:root},windowsHide:true,timeout:7000}).status,0);
assert.equal(native('sessionRecords').sessions[0].reason,'restriction-failed','Recovery erased the original failure');
assert.equal(native('saveLibrary',{entries:[{kind:'site',value:'youtube.com',title:'YouTube—all videos'}]}).library.length,1);
assert.equal(native('sessionRecords').sessions.length,1);
const broken=resolve(root,'broken');await mkdir(resolve(broken,'study-data.json'),{recursive:true});await writeFile(resolve(broken,'session.json'),JSON.stringify({...seed,id:'broken'}));
assert.equal(native('cancelLecture',{id:'broken',reason:'guard-error'},broken).ok,true);
const recovered=JSON.parse(await readFile(resolve(broken,'session.json'),'utf8'));assert.equal(recovered.stopped,true);assert.match(recovered.recordsIssue,/could not be saved/);
console.log('Study RPC passed: adjustable immutable wait, event timeline, original failure preservation, explicit library and nonblocking record-write failure. No guard started.');
