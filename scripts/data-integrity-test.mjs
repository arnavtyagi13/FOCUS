// Isolated persistence tests. Never launches a guard or changes user data.
import {spawn, spawnSync} from 'node:child_process';
import {mkdir, readFile, writeFile, readdir, copyFile} from 'node:fs/promises';
import {resolve} from 'node:path';
import assert from 'node:assert/strict';
const helper=resolve(process.argv[2]||'dist/FocusHost.exe');
const root=resolve('.test-output/data-integrity-'+crypto.randomUUID());await mkdir(root,{recursive:true});
function request(message){const body=Buffer.from(JSON.stringify(message)),header=Buffer.alloc(4);header.writeInt32LE(body.length);return Buffer.concat([header,body]);}
function call(directory,message={command:'sessionRecords'}){
 const child=spawnSync(helper,[],{env:{...process.env,FOCUS_TEST_DATA_DIR:directory},input:request(message),windowsHide:true,timeout:10000});
 assert.equal(child.status,0,child.stderr?.toString());return JSON.parse(child.stdout.subarray(4));
}
async function fixture(name,data){const directory=resolve(root,name);await mkdir(directory);await writeFile(resolve(directory,'study-data.json'),typeof data==='string'?data:JSON.stringify(data));return directory;}
const session={id:'historic-session',level:'hard',startedAt:1000,endedAt:61000,durationMs:60000,focusMs:30000,reason:'early',events:[]};
const resource={id:'resource-a',kind:'site',value:'https://WWW.Example.com/',title:'Study'};
const original={sessions:[session,{...session}],library:[resource,{...resource,id:'resource-b'}],extensionField:{preserve:true}};
const directory=await fixture('legacy',original),file=resolve(directory,'study-data.json'),before=await readFile(file);
let result=call(directory);assert.equal(result.ok,true,result.error);assert.equal(result.sessions.length,1);assert.equal(result.library.length,1);assert.equal(result.library[0].value,'example.com');
const migrated=JSON.parse(await readFile(file,'utf8'));assert.equal(migrated.schemaVersion,1);assert.deepEqual(migrated.extensionField,original.extensionField);assert.equal(migrated.sessions[0].focusMs,30000);
const backups=await readdir(resolve(directory,'backups'));assert.equal(backups.length,1);assert.deepEqual(await readFile(resolve(directory,'backups',backups[0])),before);
call(directory);assert.equal((await readdir(resolve(directory,'backups'))).length,1,'Migration was not idempotent');
const restored=resolve(root,'restored');await mkdir(restored);await copyFile(resolve(directory,'backups',backups[0]),resolve(restored,'study-data.json'));assert.equal(call(restored).sessions.length,1,'Backup could not be re-migrated');
for(const [name,data] of [
 ['conflicting-session',{sessions:[session,{...session,focusMs:10000}],library:[]}],
 ['conflicting-library',{sessions:[],library:[resource,{...resource,id:'other',title:'Different title'}]}],
 ['future-version',{schemaVersion:2,sessions:[session],library:[]}],
 ['negative-time',{schemaVersion:1,sessions:[{...session,focusMs:-1}],library:[]}],
 ['over-plan',{schemaVersion:1,sessions:[{...session,focusMs:60001}],library:[]}],
 ['malformed-array',{sessions:'not an array',library:[]}],
 ['corrupt-json','{"sessions":'], ['null-root','null']
]){
 const dir=await fixture(name,data),path=resolve(dir,'study-data.json'),bytes=await readFile(path);assert.equal(call(dir).ok,false,name);assert.deepEqual(await readFile(path),bytes,name+' modified rejected data');
}
const failed=await fixture('backup-failure',{sessions:[session],library:[]});await writeFile(resolve(failed,'backups'),'blocks backup directory');const unchanged=await readFile(resolve(failed,'study-data.json'));assert.equal(call(failed).ok,false);assert.deepEqual(await readFile(resolve(failed,'study-data.json')),unchanged);
const invalidEncoding=await fixture('invalid-utf8','');const invalidBytes=Buffer.from([123,34,120,34,58,34,195,40,34,125]);await writeFile(resolve(invalidEncoding,'study-data.json'),invalidBytes);assert.equal(call(invalidEncoding).ok,false);assert.deepEqual(await readFile(resolve(invalidEncoding,'study-data.json')),invalidBytes);
const missingApp=await fixture('missing-app',{sessions:[],library:[{id:'app',kind:'app',value:'C:\\Missing-study-app.exe',title:'Moved app'},{id:'same-app',kind:'app',value:'c:\\MISSING-study-app.exe',title:'Moved app'}]});assert.equal(call(missingApp).library.length,1,'Migration mishandled a case-insensitive duplicate or missing saved app');
const committed=await readFile(file);assert.equal(call(directory,{command:'saveLibrary',entries:[{kind:'url',value:'https://user:secret@example.com'}]}).ok,false);assert.deepEqual(await readFile(file),committed,'Rejected write changed existing data');
assert.equal(call(directory,{command:'saveLibrary',entries:[null]}).ok,false,'Malformed list entries were silently dropped');
const large=await fixture('full-history',{schemaVersion:1,library:[],sessions:Array.from({length:30},(_,i)=>({...session,id:`full-${i}`,events:Array.from({length:128},(_,j)=>({kind:'paused',at:1000+j,detail:'अ'.repeat(240)}))}))});
const largeBytes=await readFile(resolve(large,'study-data.json'));const largeResult=call(large);assert.equal(largeResult.ok,false);assert.match(largeResult.error,/native-message size limit/);assert.deepEqual(await readFile(resolve(large,'study-data.json')),largeBytes,'Full Unicode history was modified by transport sizing');
await Promise.all(Array.from({length:12},(_,i)=>new Promise((done,fail)=>{
 const child=spawn(helper,[],{env:{...process.env,FOCUS_TEST_DATA_DIR:directory},windowsHide:true});const chunks=[];child.stdout.on('data',data=>chunks.push(data));child.on('error',fail);
 child.on('exit',code=>{try{assert.equal(code,0);const answer=JSON.parse(Buffer.concat(chunks).subarray(4));assert.equal(answer.ok,true,answer.error);done();}catch(error){fail(error);}});
 child.stdin.end(request({command:'saveLibrary',entries:[{kind:'site',value:`study${i}.test`,title:`Study ${i}`}]}));
})));
assert.equal(call(directory).library.length,13,'Concurrent writes lost resources');assert.equal((await readdir(directory)).filter(name=>name.endsWith('.tmp')).length,0,'Writes leaked temporary files');
console.log('Data integrity passed: verified reversible/idempotent migration, exact duplicate cleanup, conflict/corruption/future-schema rejection, missing-app preservation, failed-backup rollback, rejected-write atomicity, full-history Unicode transport limits and concurrent writes. No guard started.');
