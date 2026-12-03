// Actual extension/UI/rules; Windows-native messages are stubbed in this isolated profile.
// No keyboard restrictions or personal browser profile are used by this test.
import {createRequire} from 'node:module';
import {mkdir,rm,cp,readFile,writeFile} from 'node:fs/promises';
import {generateKeyPairSync} from 'node:crypto';
import {resolve,sep} from 'node:path';
import assert from 'node:assert/strict';
import {measureBrowser} from './browser-resources.mjs';
import {nativeFixtureSetup} from './native-fixture.mjs';
const require=createRequire(import.meta.url);
const {chromium}=require(process.env.FOCUS_PLAYWRIGHT||'playwright');
const testRoot=resolve(`.test-output/lecture-browser-${Date.now()}`);
const profile=resolve(testRoot,'profile');
await mkdir('.test-output',{recursive:true});
const extension=resolve(testRoot,'extension');await cp(resolve('extension'),extension,{recursive:true});
// A distinct identity cannot connect to a native host registered for the user's real extension.
const manifest=JSON.parse(await readFile(resolve(extension,'manifest.json'),'utf8'));
manifest.content_scripts.push({matches:['*://*.youtube.com/*','*://*.pw.live/*','*://*.vimeo.com/*'],js:['youtube.js'],run_at:'document_start'});
manifest.key=generateKeyPairSync('rsa',{modulusLength:2048}).publicKey.export({type:'spki',format:'der'}).toString('base64');
await writeFile(resolve(extension,'manifest.json'),JSON.stringify(manifest));
await writeFile(resolve(extension,'worker.js'),(await readFile(resolve(extension,'worker.js'),'utf8'))+'\nglobalThis.fixtureDiscovery=discovery;');
const context=await chromium.launchPersistentContext(profile,{executablePath:process.env.FOCUS_CHROMIUM,headless:false,
  viewport:{width:1440,height:1000},timeout:15000,args:[`--load-extension=${extension}`,`--disable-extensions-except=${extension}`,'--window-position=-10000,-10000']});
try{
  const worker=context.serviceWorkers()[0]||await context.waitForEvent('serviceworker');
  await worker.evaluate(nativeFixtureSetup);
  const fixture=`<!doctype html><html><head><meta charset="utf-8"><title>Chemical equilibrium — Chemistry - YouTube</title><style>
    .player-shell{transform:translateZ(0);contain:paint;overflow:hidden;width:640px;height:240px;margin:30px} body{margin:0;background:#10141c;color:#eee;font:16px 'Segoe UI',sans-serif}header{padding:25px;background:#181e29}h1{font-size:24px;padding:20px}#movie_player{position:relative;width:100%;height:650px;background:#101821}video{position:absolute;width:100%;height:100%}.board{position:absolute;inset:0;display:flex;flex-direction:column;align-items:center;justify-content:center;background:radial-gradient(ellipse at 25% 10%,#1f3b42,#0e1922 70%);color:#d0e8e0}.course{font:12px 'Segoe UI';letter-spacing:4px;color:#91aaa6}.board h2{font:42px Georgia;margin:25px}.formula{font:35px Georgia;letter-spacing:5px}.note{font-size:15px;color:#90aaa4;margin:25px}#secondary{padding:20px}</style></head><body><ytd-masthead><header>YouTube · Study lecture</header></ytd-masthead><h1 class="ytd-watch-metadata">Chemical equilibrium — Chemistry</h1><ytd-watch-flexy><div class="player-shell"><div id="movie_player"><div class="html5-video-container" style="position:relative"><video style="height:650px"></video></div><div class="board"><div class="course">CHEMISTRY / CHAPTER 07</div><h2>When reactions find balance.</h2><div class="formula">N₂ + 3H₂ ⇌ 2NH₃</div><p class="note">Forward rate = Reverse rate</p></div></div></div><aside id="secondary">Unrelated recommendations</aside></ytd-watch-flexy><script>
    const video=document.querySelector('video');video.muted=true;
    window.setMedia=async(value,event)=>{if(value.paused===false){if(!video.srcObject){const canvas=document.createElement('canvas');canvas.width=640;canvas.height=360;video.srcObject=canvas.captureStream(1);const paint=()=>{const ctx=canvas.getContext('2d');ctx.fillStyle='#1e5863';ctx.fillRect(0,0,640,360);ctx.fillStyle='#f3eee2';ctx.font='30px Georgia';ctx.fillText('Chemical equilibrium',80,140);ctx.font='20px Georgia';ctx.fillText('Forward rate = Reverse rate',80,190);};paint();window.fixtureFrames=setInterval(paint,500);}await video.play();document.querySelector('.board')?.remove();}else if(value.paused===true)video.pause();video.dispatchEvent(new Event(event));};
  </script></body></html>`;
  await context.route('https://www.youtube.com/**',route=>route.fulfill({contentType:'text/html; charset=utf-8',body:fixture}));
  await context.route('https://example.test/**',route=>route.fulfill({body:'Unrelated page'}));
  const page=await context.newPage();const errors=[];page.on('pageerror',error=>errors.push(error.message));
  await page.goto('https://www.youtube.com/watch?v=abcdefghijk');const other=await context.newPage();await other.goto('https://example.test/');const existingWindow=await worker.evaluate(()=>chrome.windows.create({url:'https://example.test/',focused:false,state:'minimized'}));await page.bringToFront();
  const panel=page.locator('#focus-lecture-panel');await panel.locator('#chip').waitFor();await panel.locator('#chip').click();
  await page.screenshot({animations:'disabled',path:'.test-output/lecture-setup.png'});
  await panel.locator('#card').screenshot({animations:'disabled',path:'.test-output/lecture-panel-preview.png'});
  await panel.locator('[data-minutes="90"]').click();assert.equal(await panel.locator('#minutes').inputValue(),'90');
  await panel.locator('[data-minutes="60"]').click();
  await page.setViewportSize({width:390,height:700});
  const mobile=await panel.locator('#card').boundingBox();assert.ok(mobile.x>=0&&mobile.x+mobile.width<=390&&mobile.y>=0&&mobile.y+mobile.height<=700);
  await page.screenshot({animations:'disabled',path:'.test-output/lecture-mobile.png'});
  await page.setViewportSize({width:1440,height:1000});
  await panel.locator('#custom').click();await panel.locator('#minutes').fill('42');await panel.locator('input[value=extreme]').check();await panel.locator('#close').click();await panel.locator('#chip').click();
  assert.equal(await panel.locator('#minutes').inputValue(),'60');assert.equal(await panel.locator('input[value=hard]').isChecked(),true);
  await page.evaluate(()=>document.querySelector('#focus-lecture-panel').shadowRoot.getElementById('start').click());
  assert.equal((await worker.evaluate(()=>chrome.storage.local.get('session'))).session,undefined);
  await panel.locator('#custom').click();await panel.locator('#minutes').fill('10');await panel.locator('input[value=hard]').check();
  let baseline;
  if(process.env.FOCUS_BENCHMARK){
    await page.evaluate(async()=>{await setMedia({paused:false},'playing');document.querySelector('.player-shell').style.cssText='transform:none;contain:none;overflow:visible';document.querySelector('#movie_player').style.cssText='position:fixed;inset:0;width:100vw;height:100vh';});
    await page.waitForTimeout(5000);baseline=await measureBrowser(context,'Extension installed, no focus session, matched fullscreen synthetic video');await page.evaluate(()=>{document.querySelector('.player-shell').removeAttribute('style');document.querySelector('#movie_player').removeAttribute('style');});
  }
  await panel.locator('#start').click();
  await page.waitForFunction(()=>document.documentElement.classList.contains('focus-lecture-active'));
  const started=await worker.evaluate(()=>chrome.storage.local.get('session'));const end=started.session.endsAt;
  assert.equal(started.session.level,'hard');assert.equal(started.session.lectures[0],'abcdefghijk');
  assert.equal(await worker.evaluate(async id=>(await chrome.windows.get(id)).state,started.session.lockedWindowId),'fullscreen');
  await panel.locator('#chip').waitFor({state:'visible'});
  assert.equal(await panel.locator('#card').isVisible(),false);
  const handle=await panel.locator('#chip').boundingBox();assert.ok(handle.width<=32&&handle.x+handle.width<=1441);
  await page.mouse.move(600,100);await page.screenshot({animations:'disabled',path:'.test-output/lecture-collapsed.png'});
  await page.evaluate(()=>setMedia({paused:false,readyState:4},'playing'));await panel.locator('#chip').click();
  await panel.locator('#playback').filter({hasText:'Lecture playing'}).waitFor();await panel.locator('#health').filter({hasText:'Restrictions checked'}).waitFor();
  const rendered=await page.screenshot({animations:'disabled',path:'.test-output/lecture-active.png'});
  const pixel=await page.evaluate(async bytes=>{const bitmap=await createImageBitmap(new Blob([new Uint8Array(bytes)],{type:'image/png'}));const canvas=document.createElement('canvas');canvas.width=bitmap.width;canvas.height=bitmap.height;const ctx=canvas.getContext('2d');ctx.drawImage(bitmap,0,0);return [...ctx.getImageData(100,250,1,1).data];},[...rendered]);
  assert.ok(pixel[0]<60&&pixel[1]>60&&pixel[2]>70,'The actual rendered video is black or hidden: '+pixel);
  if(process.env.FOCUS_BENCHMARK){await page.waitForTimeout(5000);const active=await measureBrowser(context,'Focus active, same synthetic video');await writeFile('.test-output/browser-resources.json',JSON.stringify({date:new Date().toISOString(),baseline,active},null,2));console.log('Browser benchmark recorded in .test-output/browser-resources.json');}
  const visibleVideo=await page.evaluate(()=>{const video=document.querySelector('video'),x=innerWidth/2,y=innerHeight/2;return document.elementsFromPoint(x,y).includes(video);});
  assert.equal(await page.locator('ytd-masthead').isVisible(),false);
  assert.equal(visibleVideo,true,'The playing video is clipped by a transformed/contained ancestor.');
  await other.goto('https://example.test/').catch(()=>{});
  await other.waitForURL(/chrome-extension:\/\/.*\/blocked.html/);
  assert.equal(await worker.evaluate(async id=>(await chrome.tabs.get(id)).active,started.session.lockedTabId),true);
  for(const url of ['about:blank','chrome://newtab/','https://example.test/']){
    const created=await worker.evaluate(url=>chrome.tabs.create({url,active:true}),url);
    const removed=await worker.evaluate(async id=>{for(let i=0;i<60;i++){try{await chrome.tabs.get(id);}catch{return true;}await new Promise(r=>setTimeout(r,50));}return false;},created.id);
    assert.equal(removed,true,'A new tab survived the lecture session: '+url);
  }
  await other.bringToFront();
  await worker.evaluate(async id=>{for(let i=0;i<60;i++){if((await chrome.tabs.get(id)).active)return;await new Promise(r=>setTimeout(r,50));}throw Error('An existing distraction tab stayed active');},started.session.lockedTabId);
  await worker.evaluate(id=>chrome.windows.update(id,{focused:true,state:'normal'}),existingWindow.id);
  await worker.evaluate(async id=>{for(let i=0;i<60;i++){if((await chrome.windows.get(id)).focused)return;await new Promise(r=>setTimeout(r,50));}throw Error('A pre-existing browser window retained focus');},started.session.lockedWindowId);
  assert.ok(await worker.evaluate(id=>chrome.windows.get(id),existingWindow.id),'An existing browser window was closed');
  assert.equal(await panel.locator('#sessionLength').textContent(),'10 min session');
  await page.keyboard.press('Tab');
  assert.equal(await page.evaluate(()=>document.activeElement===document.querySelector('#focus-lecture-panel')||document.querySelector('#movie_player').contains(document.activeElement)),true);
  assert.ok(Number(await panel.locator('#progress').getAttribute('value'))>95);
  await panel.locator('#pauseTimer').click();const frozen=await panel.locator('#clock').textContent();
  await page.waitForTimeout(1200);assert.equal(await panel.locator('#clock').textContent(),frozen);assert.equal(await panel.locator('.timer-label').textContent(),'FOCUS TIMER PAUSED');assert.ok((await worker.evaluate(()=>chrome.declarativeNetRequest.getDynamicRules())).length>0);
  await panel.locator('#pauseTimer').click();await panel.locator('#pauseTimer').filter({hasText:'Pause focus timer'}).waitFor();
  await panel.locator('#hide').click();await panel.waitFor({state:'hidden'});
  await page.keyboard.press('Control+Shift+f');await panel.locator('#card').waitFor({state:'visible'});assert.equal(await panel.locator('#activeLevel').textContent(),'Hard mode');
  await page.evaluate(()=>setMedia({paused:false,readyState:2},'waiting'));await panel.locator('#playback').filter({hasText:'Buffering'}).waitFor();
  const resumedEnd=(await worker.evaluate(()=>chrome.storage.local.get('session'))).session.endsAt;
  assert.ok(resumedEnd>end);
  await page.evaluate(()=>setMedia({paused:true,readyState:4},'pause'));await panel.locator('#playback').filter({hasText:'Lecture paused'}).waitFor();assert.equal((await worker.evaluate(()=>chrome.storage.local.get('session'))).session.endsAt,resumedEnd);
  await panel.locator('#exit').click();await page.waitForFunction(()=>document.querySelector('#focus-lecture-panel').shadowRoot.getElementById('exit').disabled);
  await panel.locator('#cancelExit').click();await panel.locator('#cancelExit').waitFor({state:'hidden'});
  assert.equal((await worker.evaluate(()=>chrome.storage.local.get('session'))).session.exitAt,null);
  assert.equal((await worker.evaluate(()=>chrome.storage.local.get('session'))).session.endsAt,resumedEnd);
  assert.ok((await worker.evaluate(()=>chrome.declarativeNetRequest.getDynamicRules())).length>0);
  await panel.locator('#exit').click();
  const renewed=(await worker.evaluate(()=>chrome.storage.local.get('session'))).session;
  assert.ok(renewed.exitAt>Date.now()+298000,'Re-request did not restart the full Hard wait.');
  await worker.evaluate(async()=>{globalThis.nativeFixture.session.exitAt=Date.now()-1;const {session}=await chrome.storage.local.get('session');session.exitAt=Date.now()-1;await chrome.storage.local.set({session});});
  await page.evaluate(()=>setMedia({paused:false,readyState:4},'playing'));
  await panel.locator('#confirmation').waitFor({state:'visible'});await panel.locator('#confirmation').fill('WRONG');await panel.locator('#exit').click();
  await panel.locator('#error').filter({hasText:'Type END'}).waitFor();assert.ok((await worker.evaluate(()=>chrome.declarativeNetRequest.getDynamicRules())).length>0);
  await panel.locator('#confirmation').fill('END');await panel.locator('#exit').click();
  await page.waitForFunction(()=>!document.documentElement.classList.contains('focus-lecture-active'));
  assert.equal((await worker.evaluate(()=>chrome.declarativeNetRequest.getDynamicRules())).length,0);
  const after=await worker.evaluate(()=>chrome.storage.local.get(null));assert.equal(after.session,undefined);assert.equal(after.draft,undefined);assert.equal(after.history,undefined);
  assert.equal(await page.locator('[data-focus-player-ancestor]').count(),0);assert.equal(await page.locator('ytd-masthead').isVisible(),true);
  assert.notEqual(await page.evaluate(()=>getComputedStyle(document.querySelector('.player-shell')).transform),'none');
  const allowed=await worker.evaluate(()=>chrome.tabs.create({url:'about:blank'}));assert.equal(await worker.evaluate(async id=>(await chrome.tabs.get(id)).id,allowed.id),allowed.id);await worker.evaluate(id=>chrome.tabs.remove(id),allowed.id);await page.bringToFront();
  await panel.locator('#chip').click();assert.equal(await panel.locator('#minutes').inputValue(),'60');
  await worker.evaluate(()=>{globalThis.nativeFixture.failStart=true;});await panel.locator('#start').click();
  await panel.locator('#error').filter({hasText:'could not start'}).waitFor();
  assert.equal((await worker.evaluate(()=>chrome.storage.local.get('session'))).session,undefined);
  assert.equal(await worker.evaluate(async id=>(await chrome.windows.get(id)).state,started.session.lockedWindowId),started.session.previousWindow.state);
  // Embedded, cross-origin HTML5 fixture: no platform account or DRM bypass.
  await worker.evaluate(()=>{globalThis.nativeFixture.failStart=false;});
  await context.route('https://www.pw.live/**',route=>route.fulfill({contentType:'text/html',body:'<!doctype html><title>PW chemistry fixture</title><h1>Lesson</h1><iframe src="https://media.example.test/player" style="width:900px;height:600px"></iframe>'}));
  await context.route('https://media.example.test/**',route=>route.fulfill({contentType:'text/html',body:'<!doctype html><style>body{margin:0;background:#14232a}.video-js{width:100vw;height:100vh}video{width:100%;height:100%}</style><div class="video-js"><video controls></video></div>'}));
  await page.goto('https://www.pw.live/study/lecture/chemistry');await page.bringToFront();
  const pwPanel=page.locator('#focus-lecture-panel');await pwPanel.locator('#chip').click();
  const found=await worker.evaluate(()=>globalThis.fixtureDiscovery.detect());
  assert.equal(found.platform,'pw');assert.ok(found.frameId>0);assert.equal(found.title,'PW chemistry fixture');
  await worker.evaluate(async candidate=>{const {bridgeId}=await chrome.storage.local.get('bridgeId');await globalThis.fixtureDiscovery.receive({id:crypto.randomUUID(),kind:'start',createdAt:Date.now(),clientId:bridgeId,candidate,input:{minutes:25,level:'hard'}});},found);
  await page.waitForFunction(()=>document.documentElement.classList.contains('focus-lecture-active'));
  await page.locator('iframe[data-focus-frame]').waitFor();
  const frame=page.frames().find(f=>f.url().startsWith('https://media.example.test/'));
  await frame.waitForFunction(()=>document.querySelector('video').closest('[data-focus-lecture-surface]'));
  const embedded=(await worker.evaluate(()=>chrome.storage.local.get('session'))).session;
  assert.equal(embedded.platform,'pw');assert.equal(embedded.lockedFrameId,found.frameId);
  await other.reload();await other.locator('#links a').waitFor();assert.equal(await other.locator('#links a').getAttribute('href'),'https://www.pw.live/study/lecture/chemistry');
  assert.equal(await worker.evaluate(async()=>(await chrome.declarativeNetRequest.getDynamicRules()).length)>0,true);
  if(await pwPanel.locator('#chip').isVisible())await pwPanel.locator('#chip').click();await pwPanel.locator('#pauseTimer').click();
  await pwPanel.locator('#pauseTimer').filter({hasText:'Resume'}).waitFor();
  await page.screenshot({animations:'disabled',path:'.test-output/lecture-paused.png'});
  // Simulated native recovery push via a content refresh, then verify both frames clean up.
  await worker.evaluate(async()=>{const rules=await chrome.declarativeNetRequest.getDynamicRules();await chrome.declarativeNetRequest.updateDynamicRules({removeRuleIds:rules.map(r=>r.id)});});
  await frame.evaluate(()=>document.querySelector('video').dispatchEvent(new Event('pause')));
  await page.waitForFunction(()=>!document.documentElement.classList.contains('focus-lecture-active'));
  await frame.waitForFunction(()=>!document.documentElement.classList.contains('focus-lecture-active'));
  assert.equal((await worker.evaluate(()=>chrome.declarativeNetRequest.getDynamicRules())).length,0);
  assert.deepEqual(errors,[]);
  console.log('Lecture browser checks passed: actual video pixels under clipped ancestors, new-tab rejection, pre-existing-tab retention, focus restoration, floating controls, pause/resume, iframe fixture, cleanup, no saved preferences/history. Native restriction calls were stubbed.');
}catch(error){console.error('Pages:',context.pages().map(p=>p.url()));const lecture=context.pages().find(p=>p.url().includes('youtube.com/watch'));if(lecture)console.error('Lecture diagnostics:',await lecture.evaluate(()=>({error:document.querySelector('#focus-lecture-panel')?.shadowRoot?.querySelector('#error')?.textContent,video:document.querySelector('video')?.readyState})));await lecture?.screenshot({path:'.test-output/lecture-test-failure.png'}).catch(()=>{});throw error;}
finally{await context.close();if(testRoot.startsWith(resolve('.test-output')+sep))await rm(testRoot,{recursive:true,force:true,maxRetries:5});}
