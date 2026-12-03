// Real persistent native transport and request delivery, with isolated state; no restrictions.
import {spawn} from 'node:child_process';
import {mkdir} from 'node:fs/promises';
import {resolve} from 'node:path';
import assert from 'node:assert/strict';
import {createNativeBridge} from '../extension/native-bridge.js';

const exe=resolve(process.argv[2]||'dist/FocusHost.exe');
const directory=resolve('.test-output/bridge-transaction-'+crypto.randomUUID());
await mkdir(directory,{recursive:true});
const env={...process.env,FOCUS_TEST_DATA_DIR:directory};
let child,closing=false,lastSnapshot;
const event=()=>({listeners:[],addListener(fn){this.listeners.push(fn);}});
const runtime={connectNative(){
  child=spawn(exe,[],{windowsHide:true,env});
  const port={onMessage:event(),onDisconnect:event(),postMessage(message){
    const body=Buffer.from(JSON.stringify(message)),header=Buffer.alloc(4);header.writeInt32LE(body.length);
    child.stdin.write(Buffer.concat([header,body]));
  }};
  let buffer=Buffer.alloc(0);
  child.stdout.on('data',chunk=>{
    buffer=Buffer.concat([buffer,chunk]);
    while(buffer.length>=4&&buffer.length>=4+buffer.readInt32LE(0)){
      const length=buffer.readInt32LE(0),message=JSON.parse(buffer.subarray(4,4+length).toString());
      buffer=buffer.subarray(4+length);for(const fn of port.onMessage.listeners)fn(message);
    }
  });
  child.on('exit',()=>{if(!closing)for(const fn of port.onDisconnect.listeners)fn();});
  return port;
}};
const bridge=createNativeBridge({runtime,alarms:{create:async()=>{}},onUpdate:snapshot=>{lastSnapshot=snapshot;}});
async function waitFor(predicate){
  const end=Date.now()+6000;
  while(!predicate()){if(Date.now()>end)throw Error('Native request delivery timed out.');await new Promise(resolve=>setTimeout(resolve,25));}
}
try{
  bridge.connect();await waitFor(()=>lastSnapshot);
  const request=(await bridge.request('prepareAllowlist',{input:{id:crypto.randomUUID(),clients:['test-client']}})).request;
  await waitFor(()=>lastSnapshot?.request?.id===request.id);
  const refresh=await bridge.request('inventory');
  assert.equal(refresh.request.id,request.id,'An inventory refresh replaced an in-flight focus request');
  await bridge.request('reportReady',{requestId:request.id,reply:{clientId:'test-client',windows:[],error:'Preparation test only'}});
  const status=await bridge.request('status');
  assert.equal(status.ready.length,1,'A connected native port discarded browser readiness');
  assert.equal(status.ready[0].error,'Preparation test only');
  await bridge.request('completeRequest',{requestId:request.id,error:'Test complete'});
  assert.ok((await bridge.request('status')).request.completedAt,'Domain request ID was lost during completion');
  assert.equal((await bridge.request('status')).active,false);
  console.log('Persistent native transaction passed: real request delivery, readiness, completion and separate request identities. No session started.');
}finally{
  closing=true;if(child){child.stdin.end();await new Promise(resolve=>{if(child.exitCode!==null)return resolve();const timer=setTimeout(()=>{child.kill();resolve();},2000);child.once('exit',()=>{clearTimeout(timer);resolve();});});}
}
