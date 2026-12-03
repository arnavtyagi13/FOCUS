import test from 'node:test';
import assert from 'node:assert/strict';
import {resource,allows,allowlistRules} from '../extension/allowlist.js';
import {createAllowlistController} from '../extension/allowlist-controller.js';
import {buildRules,shouldBlock} from '../extension/core.js';

test('whole websites and exact pages have distinct, strict boundaries',()=>{
  const sites=[resource('site','https://www.pw.live')];
  assert.equal(allows(sites,'https://study.pw.live/lesson/1'),true);
  assert.equal(allows(sites,'https://pw.live.evil.test/lesson'),false);
  assert.equal(allows(sites,'https://evil.test/?site=pw.live'),false);
  assert.throws(()=>resource('site','https://pw.live/study'),/only its domain/);
  assert.throws(()=>resource('url','javascript:alert(1)'));
  assert.throws(()=>resource('url','https://name:secret@pw.live'));
  const exact=[resource('url','https://www.pw.live/lesson?b=2&a=1#notes')];
  assert.equal(allows(exact,'https://www.pw.live/lesson?b=2&a=1#chapter'),true);
  assert.equal(allows(exact,'https://www.pw.live/lesson?a=2&b=2'),false);
});

test('selected YouTube lectures allow normal time/query changes without allowing other videos',()=>{
  const resources=[resource('url','https://youtu.be/abcdefghijk?t=10')];
  assert.equal(allows(resources,'https://www.youtube.com/watch?v=abcdefghijk&t=100'),true);
  assert.equal(allows(resources,'https://www.youtube.com/watch?v=zyxwvutsrqp'),false);
  const s={source:'allowlist',allowedResources:resources,endsAt:Date.now()+60000};
  assert.equal(shouldBlock('https://example.test/',s),true);
  assert.equal(buildRules(s,'blocked').length,3);
  assert.ok(allowlistRules(s,'blocked').every(rule=>rule.condition.resourceTypes.every(type=>type==='main_frame')),'Media/CDN subresources must remain untouched');
});

function harness({bind,beforeInstall,beforeClear}={}){
  const calls=[],tabs=new Map([[1,{id:1,windowId:2,url:'https://study.test/lesson',title:'Lesson',active:true}],[3,{id:3,windowId:2,url:'https://social.test/',title:'Unsaved form',active:false}]]);
  let installed=[],session=null,next=10;
  const api={runtime:{getURL:path=>'chrome-extension://fixture/'+path},
    tabs:{query:async filter=>[...tabs.values()].filter(tab=>(!filter.windowId||tab.windowId===filter.windowId)&&(!filter.active||tab.active)),get:async id=>{if(!tabs.has(id))throw Error('Closed');return tabs.get(id);},
      update:async(id,update)=>{calls.push(['update',id,update]);if(update.active)for(const tab of tabs.values())if(tab.windowId===tabs.get(id).windowId)tab.active=false;Object.assign(tabs.get(id),update);return tabs.get(id);},
      create:async input=>{const tab={id:next++,windowId:2,...input};tabs.set(tab.id,tab);calls.push(['create',tab.id]);return tab;},remove:async id=>{tabs.delete(id);calls.push(['remove',id]);},sendMessage:async(_id,message)=>message.type==='focusNavigationReady'?true:'Focus'},
    scripting:{executeScript:async({args,files})=>{if(files){calls.push(['attach']);return [{frameId:0,result:true}];}return [{result:args&&args[1]===null?'Lesson':null}];}},
    windows:{get:async()=>({id:2}),update:async(id,value)=>{calls.push(['focusWindow',id,value]);}},alarms:{create:async()=>{},clear:async()=>{}},declarativeNetRequest:{getDynamicRules:async()=>installed}};
  const native=async(command,input)=>{calls.push([command,input]);if(command==='bindWindow')return bind?await bind():{browserHandle:'123',browserPid:5,browserStarted:'123'};if(command==='allowlistHeartbeat')return {guardResponsive:true};return {};};
  const setRules=async s=>{if(s&&beforeInstall)await beforeInstall();if(!s&&beforeClear)await beforeClear();installed=buildRules(s,'chrome-extension://fixture/blocked.html');};
  const controller=createAllowlistController({api,native,clientId:async()=>'profile',current:async()=>session,rules:setRules});
  return {api,controller,calls,tabs,install:setRules,get rules(){return installed;},set session(value){session=value;}};
}

test('restarted controller removes orphaned preparation rules when native state has no session',async()=>{
  const h=harness();await h.install({source:'allowlist',endsAt:Date.now()+60000,allowedResources:[resource('site','study.test')]});
  assert.ok(h.rules.length);await h.controller.sync(null);assert.equal(h.rules.length,0);
});

test('inventory reports changed tabs and titles without rewriting unchanged snapshots',async()=>{
  const h=harness();await h.controller.inventory(false);await h.controller.inventory(false);
  assert.equal(h.calls.filter(call=>call[0]==='reportProfile').length,1);
  h.tabs.get(1).title='Updated lesson';await h.controller.inventory(false);
  assert.equal(h.calls.filter(call=>call[0]==='reportProfile').at(-1)[1].profile.tabs[0].title,'Updated lesson');
  h.tabs.delete(3);await h.controller.inventory(false);
  assert.equal(h.calls.filter(call=>call[0]==='reportProfile').at(-1)[1].profile.tabs.length,1);
  await h.controller.inventory();assert.equal(h.calls.filter(call=>call[0]==='reportProfile').length,4);
});

test('foreground recovery handles delayed requests once and cancels after a stop',async()=>{
  const h=harness(),session={id:crypto.randomUUID(),source:'allowlist',restoreAt:Date.now()-5000,restoreHandle:'123',browserWindows:[{clientId:'profile',windowId:2,browserHandle:'123'}]};
  await h.controller.restoreFocus(session);
  await h.controller.restoreFocus(session);
  assert.equal(h.calls.filter(call=>call[0]==='focusWindow').length,1);
  let entered,release;
  const reached=new Promise(resolve=>{entered=resolve;});
  h.api.windows.get=()=>new Promise(resolve=>{release=resolve;entered();});
  const pending=h.controller.restoreFocus({...session,restoreAt:session.restoreAt+1});
  await reached;
  await h.controller.restoreFocus(null);
  release({id:2});
  await pending;
  assert.equal(h.calls.filter(call=>call[0]==='focusWindow').length,1);
});

test('current lecture remains visible in inventory even with more than 30 open tabs',async()=>{
  const h=harness();for(let id=4;id<45;id++)h.tabs.set(id,{id,windowId:2,url:'https://study.test/'+id,title:'Old tab',active:false,lastAccessed:id});
  h.tabs.get(1).active=false;h.tabs.get(44).active=true;await h.controller.inventory();
  const tabs=h.calls.find(call=>call[0]==='reportProfile')[1].profile.tabs;
  assert.equal(tabs.length,30);assert.equal(tabs[0].id,44);
});

test('failed rule cleanup still closes temporary tabs and retries orphaned rules later',async()=>{
  let fail=true;const h=harness({beforeClear:async()=>{if(fail)throw Error('Rule cleanup unavailable');}});
  const input={id:crypto.randomUUID(),anchor:'profile',clients:['profile'],selectedTabs:[],allowedResources:[resource('site','pw.live')]};
  const request={id:'cleanup-fault',kind:'prepareAllowlist',createdAt:Date.now(),input};
  await h.controller.receive(request);const created=h.calls.find(call=>call[0]==='create')[1];
  await assert.rejects(h.controller.receive({...request,completedAt:Date.now(),error:'Cancelled'}),/Rule cleanup unavailable/);
  assert.equal(h.tabs.has(created),false);assert.equal(h.tabs.has(3),true);
  assert.ok(h.rules.length,'Do not pretend rule cleanup succeeded');
  fail=false;await h.controller.sync(null);assert.equal(h.rules.length,0);
});

for(const recoverable of [true,false])test(`page-control health ${recoverable?'repairs a missing listener without navigation':'cancels if controls cannot be restored'}`,async()=>{
  const h=harness();let ready=false,attachments=0;
  h.api.tabs.sendMessage=async()=>ready;
  h.api.scripting.executeScript=async({files})=>{if(files){attachments++;ready=recoverable;return [{frameId:0,result:ready}];}return [];};
  const session={id:crypto.randomUUID(),source:'allowlist',startedAt:Date.now(),endsAt:Date.now()+60000,allowedResources:[resource('url','https://study.test/lesson')],browserWindows:[{clientId:'profile',windowId:2}]};
  h.session=session;await h.install(session);await h.controller.sync(session);
  assert.equal(attachments,1);assert.equal(h.tabs.get(1).url,'https://study.test/lesson');
  assert.equal(h.calls.some(call=>call[0]==='allowlistHeartbeat'),recoverable);
  assert.equal(h.calls.some(call=>call[0]==='cancelLecture'),!recoverable);
});

test('a silent renderer leaves verified browser protection and the Windows heartbeat active',async()=>{
  const h=harness(),session={id:crypto.randomUUID(),source:'allowlist',startedAt:Date.now(),endsAt:Date.now()+60000,allowedResources:[resource('url','https://study.test/lesson')],browserWindows:[{clientId:'profile',windowId:2}]};
  let calls=0;
  h.api.tabs.sendMessage=async()=>{calls++;return new Promise(()=>{});};
  h.session=session;await h.controller.sync(session);
  assert.equal(calls,1);assert.ok(h.rules.length);
  assert.ok(h.calls.some(call=>call[0]==='allowlistHeartbeat'));
  assert.ok(!h.calls.some(call=>call[0]==='cancelLecture'));
});

test('persistent rule failure records the failed check and withholds heartbeat',async()=>{
  const h=harness(),session={id:crypto.randomUUID(),source:'allowlist',startedAt:Date.now(),endsAt:Date.now()+60000,allowedResources:[resource('site','study.test')],browserWindows:[{clientId:'profile',windowId:2}]};
  h.api.declarativeNetRequest.getDynamicRules=async()=>[];
  await h.controller.sync(session);
  assert.match(h.calls.find(call=>call[0]==='cancelLecture')[1].issue,/restore the website rules/);
  assert.ok(!h.calls.some(call=>call[0]==='allowlistHeartbeat'));
});

test('selected open tabs prepare without navigation and unapproved existing work is preserved',async()=>{
  const h=harness(),id=crypto.randomUUID();
  const input={id,anchor:'profile',clients:['profile'],selectedTabs:[{id:1,windowId:2,clientId:'profile'}],allowedResources:[resource('url','https://study.test/lesson')]};
  await h.controller.receive({id:'request',kind:'prepareAllowlist',createdAt:Date.now(),input});
  const reply=h.calls.find(call=>call[0]==='reportReady')[1].reply;
  assert.equal(reply.error,'');assert.equal(reply.windows.length,1);assert.ok(h.rules.length>0);
  const session={...input,source:'allowlist',endsAt:Date.now()+60000,startedAt:Date.now(),browserWindows:reply.windows};h.session=session;
  await h.controller.sync(session);
  h.tabs.get(1).active=false;h.tabs.get(3).active=true;
  await h.controller.checkTab(3);
  assert.equal(h.tabs.get(3).url,'https://social.test/','Do not overwrite an existing form/tab');
  assert.equal(h.tabs.get(1).active,true);
  h.tabs.set(4,{id:4,windowId:2,url:'chrome://newtab/',active:true});await h.controller.checkTab(4,null,true);
  assert.equal(h.tabs.get(4).url,'chrome-extension://fixture/allowed.html');
  assert.ok(h.calls.some(call=>call[0]==='allowlistHeartbeat'));
});

test('preparation restores a minimized lecture window before binding it',async()=>{
  const h=harness();h.api.windows.get=async()=>({id:2,state:'minimized'});
  await h.controller.receive({id:'restore',kind:'prepareAllowlist',createdAt:Date.now(),input:{id:crypto.randomUUID(),anchor:'profile',clients:['profile'],selectedTabs:[{id:1,clientId:'profile'}],allowedResources:[resource('url','https://study.test/lesson')]}});
  const restore=h.calls.findIndex(call=>call[0]==='focusWindow');
  assert.deepEqual(h.calls[restore],['focusWindow',2,{focused:true,state:'normal'}]);
  assert.ok(h.calls.findIndex(call=>call[0]==='bindWindow')>restore);
  assert.equal(h.calls.find(call=>call[0]==='reportReady')[1].reply.error,'');
});

test('the first selected tab gets the startup retry after a delayed reply',async()=>{
  const h=harness();let calls=0;
  h.api.tabs.sendMessage=async(_id,message)=>{
    if(message.type==='focusNavigationReady'&&++calls===1)return new Promise(()=>{});
    return true;
  };
  await h.controller.receive({id:'busy-first-tab',kind:'prepareAllowlist',createdAt:Date.now(),input:{
    id:crypto.randomUUID(),anchor:'profile',clients:['profile'],selectedTabs:[{id:1,clientId:'profile'}],
    allowedResources:[resource('url','https://study.test/lesson')]
  }});
  assert.equal(h.calls.find(call=>call[0]==='reportReady')[1].reply.error,'');
});

for(const stage of ['binding','rules'])test(`cancelled preparation cannot install restrictions after delayed ${stage}`,async()=>{
  let release,reached;const wait=new Promise(resolve=>{release=resolve;}),started=new Promise(resolve=>{reached=resolve;});
  const delay=async()=>{reached();await wait;return {browserHandle:'123',browserPid:5,browserStarted:'123'};};
  const h=harness(stage==='binding'?{bind:delay}:{beforeInstall:delay});
  const input={id:crypto.randomUUID(),anchor:'profile',clients:['profile'],selectedTabs:[{id:1,clientId:'profile'}],allowedResources:[resource('url','https://study.test/lesson')]};
  const prepare=h.controller.receive({id:'delayed-'+stage,kind:'prepareAllowlist',createdAt:Date.now(),input});
  await started;await h.controller.clearPending();release();await prepare;
  assert.equal(h.rules.length,0);assert.match(h.calls.find(call=>call[0]==='reportReady')[1].reply.error,/expired/);
});

test('a manually entered website works with no detected player and aborted preparation rolls back',async()=>{
  const h=harness(),input={id:crypto.randomUUID(),anchor:'profile',clients:['profile'],selectedTabs:[],allowedResources:[resource('site','pw.live')]};
  const request={id:'manual',kind:'prepareAllowlist',createdAt:Date.now(),input};
  await h.controller.receive(request);
  assert.ok(h.calls.some(call=>call[0]==='create'));
  assert.equal(h.calls.find(call=>call[0]==='reportReady')[1].reply.error,'');
  await h.controller.receive({...request,completedAt:Date.now(),error:'Startup cancelled'});
  assert.equal(h.rules.length,0);assert.ok(h.calls.some(call=>call[0]==='remove'));
  assert.equal(h.tabs.has(3),true);
});
