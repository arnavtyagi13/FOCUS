import {createServer} from 'node:http';
// Real browser rules and pages; simulated session transport; read-only real HWND binding.
import {createRequire} from 'node:module';
import {cp,mkdir,readFile,writeFile,rm} from 'node:fs/promises';
import {resolve,sep} from 'node:path';
import {generateKeyPairSync} from 'node:crypto';
import {spawn} from 'node:child_process';
import assert from 'node:assert/strict';
import {nativeFixtureSetup} from './native-fixture.mjs';
const require=createRequire(import.meta.url),{chromium}=require(process.env.FOCUS_PLAYWRIGHT||'playwright');
const root=resolve('.test-output/allowlist-browser-'+Date.now()),extension=resolve(root,'extension');
await mkdir(root,{recursive:true});await cp('extension',extension,{recursive:true});
const manifest=JSON.parse(await readFile(resolve(extension,'manifest.json'),'utf8'));
// This suite uses a simulated session. Keep reconnect attempts out of its fault injections.
const bridgePath=resolve(extension,'native-bridge.js');
await writeFile(bridgePath,(await readFile(bridgePath,'utf8')).replace('function connect() {','function connect() { return;'));
manifest.permissions.push('declarativeNetRequestFeedback'); // Test-only rule inspection.
// Simulate a tab opened before the helper was installed: Start must attach in place.
manifest.content_scripts=[];
manifest.key=generateKeyPairSync('rsa',{modulusLength:2048}).publicKey.export({type:'spki',format:'der'}).toString('base64');
await writeFile(resolve(extension,'manifest.json'),JSON.stringify(manifest));
await writeFile(resolve(extension,'worker.js'),await readFile(resolve(extension,'worker.js'),'utf8')+'\nglobalThis.allowlistFixture={controller:allowlist,sync:syncDesktop,clientId:lecture.clientId};');
const context=await chromium.launchPersistentContext(resolve(root,'profile'),{executablePath:process.env.FOCUS_CHROMIUM,headless:false,
  args:[`--load-extension=${extension}`,`--disable-extensions-except=${extension}`,'--window-position=-10000,-10000'],viewport:{width:1440,height:1000}});
function native(message){return new Promise((resolvePromise,reject)=>{
  const child=spawn(resolve(process.argv[2]||'.test-output/allowlist-build/dist/FocusHost.exe'),[],{windowsHide:true,env:{...process.env,FOCUS_TEST_DATA_DIR:resolve(root,'native')}}),chunks=[];
  child.stdout.on('data',chunk=>chunks.push(chunk));child.on('error',reject);
  child.on('exit',code=>{try{assert.equal(code,0);resolvePromise(JSON.parse(Buffer.concat(chunks).subarray(4).toString()));}catch(error){reject(error);}});
  const body=Buffer.from(JSON.stringify(message)),size=Buffer.alloc(4);size.writeInt32LE(body.length);child.stdin.end(Buffer.concat([size,body]));
});}
let server;
try{
  const worker=context.serviceWorkers()[0]||await context.waitForEvent('serviceworker');await worker.evaluate(nativeFixtureSetup);
  await worker.evaluate(()=>{
    const fallback=chrome.runtime.sendNativeMessage;
    globalThis.readyReplies=[];
    chrome.runtime.sendNativeMessage=async(host,message)=>{
      if(message.command==='bindWindow')return globalThis.rejectBinding?{ok:false,error:'Window binding rejected'}:{ok:true,browserHandle:'123',browserPid:1,browserStarted:'123'};
      if(message.command==='reportReady'){globalThis.readyReplies.push(message.reply);return {ok:true};}
      return await fallback(host,message);
    };
  });
  const fixture=`<!doctype html><title>Chemistry</title><style>body{background:#18202b;color:white;font:16px sans-serif}.player{width:850px;height:480px}video{width:100%;height:100%}a{color:#decefc}</style><div class="player"><video muted controls></video></div><a id="bad" href="https://social.test/other">Unrelated</a><a id="good" href="https://notes.test/book" target="_blank">Allowed notes</a><script>const c=document.createElement('canvas');c.width=640;c.height=360;const ctx=c.getContext('2d');ctx.fillStyle='#1e5863';ctx.fillRect(0,0,640,360);const v=document.querySelector('video');v.srcObject=c.captureStream(1);setInterval(()=>ctx.fillRect(0,0,640,360),500);v.play();</script>`;
  let wrongCaseRequests=0;
  server=createServer((req,res)=>{if(req.url==='/LESSON')wrongCaseRequests++;res.writeHead(200,{'Content-Type':'text/html'});res.end(fixture);});
  await new Promise(resolve=>server.listen(0,'127.0.0.1',resolve));
  const url='http://127.0.0.1:'+server.address().port+'/lesson';
  await context.route('https://notes.test/**',route=>route.fulfill({contentType:'text/html',body:'<title>Study notes</title><h1>Allowed notes</h1>'}));
  await context.route('https://social.test/**',route=>route.fulfill({contentType:'text/html',body:'<title>Existing work</title><input id="draft" value="Unsaved work">'}));
  const lesson=await context.newPage();await lesson.goto(url);
  const existing=await context.newPage();await existing.goto('https://social.test/');await existing.locator('#draft').fill('Keep this draft');await lesson.bringToFront();
  await lesson.waitForTimeout(300);
  const tab=await worker.evaluate(async url=>{const [tab]=await chrome.tabs.query({url});return tab;},url);
  const client=await worker.evaluate(()=>globalThis.allowlistFixture.clientId());
  // Verify a real OS browser binding without starting any Windows guard.
  const token=crypto.randomUUID();await lesson.evaluate(token=>document.title=`[Focus:${token}] Chemistry`,token);
  let binding;for(let i=0;i<15;i++){binding=await native({command:'bindWindow',token});if(binding.ok)break;await lesson.waitForTimeout(50);}
  assert.equal(binding.ok,true,binding.error);assert.ok(Number(binding.browserHandle)>0);await lesson.evaluate(()=>document.title='Chemistry');
  const before=await lesson.locator('video').boundingBox();
  const loadedAt=await lesson.evaluate(()=>performance.timeOrigin);
  assert.equal(await worker.evaluate(async id=>{try{return await chrome.tabs.sendMessage(id,{type:'focusNavigationReady'});}catch{return false;}},tab.id),false);
  await lesson.evaluate(()=>document.title='Chemistry · updated automatically');
  let reported=false;
  for(let attempt=0;attempt<30;attempt++){
    reported=await worker.evaluate(()=>globalThis.nativeFixture.calls.some(call=>call.command==='reportProfile'&&call.profile.tabs.some(tab=>tab.title==='Chemistry · updated automatically')));
    if(reported)break;await lesson.waitForTimeout(100);
  }
  assert.equal(reported,true,'A title change did not update the native tab inventory automatically');
  await lesson.evaluate(()=>document.title='Chemistry');
  const input={id:crypto.randomUUID(),anchor:client,clients:[client],selectedTabs:[{id:tab.id,windowId:tab.windowId,clientId:client}],allowedResources:[{kind:'url',value:tab.url},{kind:'site',value:'notes.test'}]};
  await worker.evaluate(input=>globalThis.allowlistFixture.controller.receive({id:'prepare',kind:'prepareAllowlist',createdAt:Date.now(),input}),input);
  const reply=await worker.evaluate(()=>globalThis.readyReplies.at(-1));assert.equal(reply.error,'');assert.equal(reply.windows.length,1);
  assert.equal(await lesson.title(),'Chemistry');
  assert.equal(await lesson.evaluate(()=>performance.timeOrigin),loadedAt,'Start reloaded the existing lecture');
  assert.equal(await worker.evaluate(id=>chrome.tabs.sendMessage(id,{type:'focusNavigationReady'}),tab.id),true);
  await worker.evaluate(id=>chrome.scripting.executeScript({target:{tabId:id,allFrames:true},files:['navigation-guard.js']}),tab.id);
  const session={...input,source:'allowlist',level:'hard',startedAt:Date.now(),endsAt:Date.now()+60000,durationMs:60000,timerPausedAt:null,exitAt:null,sites:[],lectures:[],tasks:[],studyApps:[],blockedApps:[],browserWindows:reply.windows};
  await worker.evaluate(async session=>{
    globalThis.nativeFixture.session=session;
    const send=chrome.tabs.sendMessage;
    let missed=0;
    chrome.tabs.sendMessage=(id,message,...args)=> {
      if(message.type==='focusNavigationReady'||message.type==='allowlistChanged'){
        if(message.type==='focusNavigationReady')missed++;
        return new Promise(()=>{});
      }
      return send(id,message,...args);
    };
    try{
      await globalThis.allowlistFixture.sync({ok:true,active:true,session});
      await globalThis.allowlistFixture.controller.sync(session);
      if(!missed||session.stopped||!nativeFixture.calls.some(call=>call.command==='allowlistHeartbeat'))throw Error('A silent renderer interrupted verified protection');
    }finally{chrome.tabs.sendMessage=send;}
  },session);
  const match=await worker.evaluate(async url=>({normal:await chrome.declarativeNetRequest.testMatchOutcome({url:url,type:'main_frame'}),wrongCase:await chrome.declarativeNetRequest.testMatchOutcome({url:url.replace('/lesson','/LESSON'),type:'main_frame'})}),url);
  assert.ok(match.normal.matchedRules.some(rule=>rule.ruleId===2));assert.ok(!match.wrongCase.matchedRules.some(rule=>rule.ruleId===2),'Chrome treated a different-case URL as the selected page');
  await lesson.waitForTimeout(150);
  const otherWindow=await worker.evaluate(()=>chrome.windows.create({url:'about:blank',focused:true}));
  const focusDeadline=Date.now()+5000;
  while((await worker.evaluate(()=>chrome.windows.getLastFocused())).id!==tab.windowId&&Date.now()<focusDeadline)
    await new Promise(resolve=>setTimeout(resolve,50));
  assert.equal((await worker.evaluate(()=>chrome.windows.getLastFocused())).id,tab.windowId,'Switching browser windows must return to the prepared window');
  await worker.evaluate(id=>chrome.windows.remove(id),otherWindow.id);
  assert.deepEqual(await lesson.locator('video').boundingBox(),before,'Allowlist mode changed the player layout');
  assert.equal(await lesson.locator('html').getAttribute('class'),null);
  await lesson.locator('#bad').click();
  await lesson.locator('video').waitFor();assert.equal(lesson.url(),url);
  await existing.bringToFront();await lesson.waitForTimeout(150);
  assert.equal(existing.url(),'https://social.test/');assert.equal(await existing.locator('#draft').inputValue(),'Keep this draft');
  assert.equal(await worker.evaluate(async id=>(await chrome.tabs.get(id)).active,tab.id),true);
  const [notes]=await Promise.all([context.waitForEvent('page'),lesson.locator('#good').click()]);await notes.waitForLoadState();assert.equal(notes.url(),'https://notes.test/book');
  const unapproved=await context.newPage();await unapproved.goto('https://social.test/other').catch(()=>{});await unapproved.locator('#links a').first().waitFor();assert.match(unapproved.url(),/allowed\.html/);
  assert.equal(await unapproved.locator('#links a').count(),2);
  const wrongCase=await context.newPage();await wrongCase.goto(url.replace('/lesson','/LESSON')).catch(()=>{});await wrongCase.locator('#links a').first().waitFor();assert.match(wrongCase.url(),/allowed\.html/);
  assert.equal(wrongCaseRequests,0,'A differently cased specific URL reached the website before being blocked');await wrongCase.close();
  await lesson.screenshot({path:'.test-output/allowlist-browser.png'});
  assert.equal(await worker.evaluate(async id=>(await chrome.tabs.get(id)).pinned,tab.id),true);
  const restoredPage=context.waitForEvent('page',{predicate:page=>page!==lesson});
  await lesson.close();
  const restored=await restoredPage;
  try{await restored.waitForURL(tab.url,{timeout:5000});}catch(error){console.error('After selected-tab close:',context.pages().map(p=>p.url()),await worker.evaluate(()=>chrome.storage.session.get('protectedStudyTabs')));throw error;}
  const restoredId=await worker.evaluate(async url=>(await chrome.tabs.query({url}))[0].id,tab.url);
  assert.notEqual(restoredId,tab.id);
  assert.equal(await worker.evaluate(async id=>(await chrome.tabs.get(id)).pinned,restoredId),true);
  assert.equal(await worker.evaluate(()=>globalThis.nativeFixture.session.stopped===true),false);
  await worker.evaluate(async()=>{globalThis.nativeFixture.session.stopped=true;await globalThis.allowlistFixture.sync({ok:true,active:false,session:globalThis.nativeFixture.session});await globalThis.allowlistFixture.controller.sync(null);});
  assert.equal(await worker.evaluate(async id=>(await chrome.tabs.get(id)).pinned,restoredId),false);
  assert.equal((await worker.evaluate(()=>chrome.declarativeNetRequest.getDynamicRules())).length,0);
  await existing.bringToFront();assert.equal(await existing.locator('#draft').inputValue(),'Keep this draft');
  // Manual address entry requires no lecture detection and cleans up if capture fails.
  const manual={id:crypto.randomUUID(),anchor:client,clients:[client],selectedTabs:[],allowedResources:[{kind:'site',value:'notes.test'}]};
  await worker.evaluate(input=>globalThis.allowlistFixture.controller.receive({id:'manual',kind:'prepareAllowlist',createdAt:Date.now(),input}),manual);
  assert.equal((await worker.evaluate(()=>globalThis.readyReplies.at(-1))).error,'');
  await worker.evaluate(()=>globalThis.allowlistFixture.controller.receive({id:'manual',completedAt:Date.now(),error:'Cancelled'}));
  assert.equal((await worker.evaluate(()=>chrome.declarativeNetRequest.getDynamicRules())).length,0);
  await worker.evaluate(()=>{globalThis.rejectBinding=true;});
  await worker.evaluate(input=>globalThis.allowlistFixture.controller.receive({id:'failed',kind:'prepareAllowlist',createdAt:Date.now(),input}),manual);
  assert.match((await worker.evaluate(()=>globalThis.readyReplies.at(-1))).error,/binding rejected/);
  assert.equal((await worker.evaluate(()=>chrome.declarativeNetRequest.getDynamicRules())).length,0);
  console.log('Allowlist browser passed: live inventory on title changes, attach to existing tabs without refresh, idempotent attachment, real HWND binding, allowed navigation, preserved video layout/drafts, startup rollback and cleanup. No Windows restriction was started.');
} finally {server?.close();await context.close();if(root.startsWith(resolve('.test-output')+sep))await rm(root,{recursive:true,force:true,maxRetries:5});}
