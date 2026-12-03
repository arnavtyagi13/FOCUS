// Real unpacked-extension update; distinct identity/profile; no native registry or restrictions.
import {createRequire} from 'node:module';
import {cp,mkdir,readFile,writeFile,rm} from 'node:fs/promises';
import {resolve,sep} from 'node:path';
import {generateKeyPairSync} from 'node:crypto';
import assert from 'node:assert/strict';
import {nativeFixtureSetup} from './native-fixture.mjs';
const require=createRequire(import.meta.url),{chromium}=require(process.env.FOCUS_PLAYWRIGHT||'playwright');
const root=resolve('.test-output/browser-update-'+Date.now()),extension=resolve(root,'extension');
await mkdir(root,{recursive:true});await cp('extension',extension,{recursive:true});
const manifest=JSON.parse(await readFile(resolve(extension,'manifest.json'),'utf8')),expected=manifest.version;
manifest.version='0.6.0';manifest.key=generateKeyPairSync('rsa',{modulusLength:2048}).publicKey.export({type:'spki',format:'der'}).toString('base64');
await writeFile(resolve(extension,'manifest.json'),JSON.stringify(manifest));
await writeFile(resolve(extension,'worker.js'),await readFile(resolve(extension,'worker.js'),'utf8')+'\nglobalThis.allowlistFixture={controller:allowlist,sync:syncDesktop,clientId:lecture.clientId};');
let context;
try{
  context=await chromium.launchPersistentContext(resolve(root,'profile'),{executablePath:process.env.FOCUS_CHROMIUM,headless:false,args:[`--load-extension=${extension}`,`--disable-extensions-except=${extension}`,'--window-position=-10000,-10000']});
  let worker=context.serviceWorkers()[0]||await context.waitForEvent('serviceworker');
  const extensions=await context.newPage();await extensions.goto('chrome://extensions/');
  const dev=extensions.locator('#devMode');if(await dev.count()&&!await dev.evaluate(node=>node.checked))await dev.click();
  await extensions.close();
  const id=await worker.evaluate(()=>chrome.runtime.id);assert.equal(await worker.evaluate(()=>chrome.runtime.getManifest().version),'0.6.0');
  await context.route('https://study.test/**',route=>route.fulfill({contentType:'text/html',body:'<title>Lecture stays open</title><input id="draft"><video controls muted></video><a id="unrelated" href="https://study.test/unrelated">Unrelated</a><script>const canvas=document.createElement("canvas");canvas.width=640;canvas.height=360;const ctx=canvas.getContext("2d");ctx.fillStyle="teal";ctx.fillRect(0,0,640,360);const video=document.querySelector("video");video.srcObject=canvas.captureStream(2);video.play();setInterval(()=>ctx.fillRect(0,0,640,360),500);</script>'}));
  const lecture=await context.newPage();await lecture.goto('https://study.test/lecture');await lecture.locator('#draft').fill('Keep my notes');
  await lecture.waitForFunction(()=>document.querySelector('video').currentTime>0);
  const before=await lecture.evaluate(()=>({origin:performance.timeOrigin,time:document.querySelector('video').currentTime}));
  manifest.version=expected;await writeFile(resolve(extension,'manifest.json'),JSON.stringify(manifest));
  const connecting=await context.newPage(),messages=[];connecting.on('pageerror',error=>messages.push(error.message));connecting.on('console',message=>messages.push(message.text()));
  await connecting.goto(`chrome-extension://${id}/connect.html?version=${expected}`).catch(error=>messages.push(error.message));
  // Match the native wake step: extension reload closes its own page and worker.
  await new Promise(resolve=>setTimeout(resolve,1200));
  const wake=await context.newPage();await wake.goto(`chrome-extension://${id}/connect.html?version=${expected}`).catch(()=>{});
  let updated=false;
  for(let attempt=0;attempt<80;attempt++){
    for(worker of context.serviceWorkers())try{if(await worker.evaluate(()=>chrome.runtime.getManifest().version)===expected){updated=true;break;}}catch{}
    if(updated)break;await new Promise(resolve=>setTimeout(resolve,100));
  }
  if(!updated){
    const diagnostics=await context.newPage();await diagnostics.goto('chrome://extensions/');
    console.log(JSON.stringify({messages,pages:context.pages().map(page=>page.url()),workers:context.serviceWorkers().map(worker=>worker.url()),extension:await diagnostics.locator('extensions-item').evaluateAll(items=>items.map(item=>item.shadowRoot.innerText)),body:await wake.locator('body').innerText().catch(()=>'(closed)')},null,2));
  }
  assert.equal(updated,true,'The local connection page did not load the updated helper');
  await lecture.waitForTimeout(500);
  assert.equal(await lecture.evaluate(()=>performance.timeOrigin),before.origin,'Updating Focus reloaded the study page');
  assert.equal(await lecture.locator('#draft').inputValue(),'Keep my notes');
  assert.ok(await lecture.locator('video').evaluate(video=>!video.paused&&video.currentTime>0));
  worker=context.serviceWorkers()[0];await worker.evaluate(nativeFixtureSetup);
  await worker.evaluate(async()=>{
    const original=chrome.runtime.sendNativeMessage;
    chrome.runtime.sendNativeMessage=async(host,message)=>message.command==='bindWindow'?{ok:true,browserHandle:'123',browserPid:1,browserStarted:'1'}:message.command==='reportReady'?(globalThis.ready=message.reply,{ok:true}):original(host,message);
    const tab=(await chrome.tabs.query({url:'https://study.test/lecture'}))[0],client=await allowlistFixture.clientId();
    const input={id:crypto.randomUUID(),anchor:client,clients:[client],selectedTabs:[{id:tab.id,windowId:tab.windowId,clientId:client}],allowedResources:[{kind:'url',value:tab.url}]};
    await allowlistFixture.controller.receive({id:crypto.randomUUID(),kind:'prepareAllowlist',createdAt:Date.now(),input});
    if(ready.error)throw Error(ready.error);
    const session={...input,source:'allowlist',level:'easy',startedAt:Date.now(),endsAt:Date.now()+60000,browserWindows:ready.windows};
    nativeFixture.session=session;await allowlistFixture.sync({ok:true,active:true,session});await allowlistFixture.controller.sync(session);
  });
  await lecture.locator('#unrelated').click();assert.equal(lecture.url(),'https://study.test/lecture');
  assert.equal(await lecture.evaluate(()=>performance.timeOrigin),before.origin);
  console.log('Browser update passed: local page updates the extension, then Start attaches to the existing lecture and rejects unrelated links. Playing video and notes survive without page refresh. Native transport simulated; no Windows restrictions or registry changes.');
}finally{if(context)await context.close();if(root.startsWith(resolve('.test-output')+sep))await rm(root,{recursive:true,force:true,maxRetries:5});}
