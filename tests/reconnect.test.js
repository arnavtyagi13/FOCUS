import test from 'node:test';
import assert from 'node:assert/strict';
import {createNativeBridge} from '../extension/native-bridge.js';

test('native disconnect retries promptly, backs off, resets on success and ignores stale ports',async()=>{
  const ports=[];
  const event=()=>({listeners:[],addListener(fn){this.listeners.push(fn);}});
  const tick=ms=>new Promise(resolve=>setTimeout(resolve,ms));
  const runtime={connectNative(){
      const port={onMessage:event(),onDisconnect:event(),postMessage(message){if(message.command!=='watch')queueMicrotask(()=>port.onMessage.listeners[0]({ok:true,rpcId:message.rpcId}));}};ports.push(port);return port;
  }};
  const client=createNativeBridge({runtime,alarms:{create:async()=>{}},onUpdate:()=>{}});
  client.connect();assert.equal(ports.length,1);
  ports[0].onDisconnect.listeners[0]();await tick(350);assert.equal(ports.length,2,'First retry should not wait 30 seconds');
  ports[1].onDisconnect.listeners[0]();await tick(600);assert.equal(ports.length,3);
  ports[2].onMessage.listeners[0]({ok:true,active:false,session:null});await tick(25);
  ports[2].onDisconnect.listeners[0]();await tick(350);assert.equal(ports.length,4,'A healthy connection should reset the backoff');
  ports[0].onDisconnect.listeners[0]();await tick(350);assert.equal(ports.length,4,'An old port must not disconnect its replacement');
});

test('native transport correlates concurrent replies and preserves host rejection messages',async()=>{
  const messages=[];let receive;
  const port={onMessage:{addListener:fn=>{receive=fn;}},onDisconnect:{addListener:()=>{}},postMessage:message=>messages.push(message)};
  const runtime={connectNative:()=>port,sendNativeMessage:async()=>({ok:true,via:'fallback'})};
  const client=createNativeBridge({runtime,alarms:{create:async()=>{}},onUpdate:()=>{}});
  assert.equal((await client.request('status')).via,'fallback');
  client.connect();
  const first=client.request('status'),second=client.request('pauseLecture');
  receive({ok:true,rpcId:messages[2].rpcId,value:'paused'});
  receive({ok:true,rpcId:messages[1].rpcId,value:'status'});
  assert.equal((await first).value,'status');assert.equal((await second).value,'paused');
  const rejected=client.request('finish');
  receive({ok:false,rpcId:messages[3].rpcId,error:'The early-exit delay has not finished.'});
  await assert.rejects(rejected,/early-exit delay/);
  const completed=client.request('completeRequest',{requestId:'focus-transaction'});
  assert.equal(messages[4].requestId,'focus-transaction');assert.notEqual(messages[4].rpcId,messages[4].requestId);
  receive({ok:true,rpcId:messages[4].rpcId});await completed;
});
