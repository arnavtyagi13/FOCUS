// Public signed-out compatibility smoke test. Uses a distinct profile/extension ID
// and simulated native messages, so it never restricts the user's Windows desktop.
import {createRequire} from 'node:module';
import {cp,mkdir,readFile,writeFile,rm} from 'node:fs/promises';
import {resolve,sep} from 'node:path';
import {generateKeyPairSync} from 'node:crypto';
import {nativeFixtureSetup} from './native-fixture.mjs';
const require=createRequire(import.meta.url);
const {chromium}=require(process.env.FOCUS_PLAYWRIGHT||'playwright');
const url=new URL(process.argv[2]);
if(url.hostname!=='www.youtube.com'||url.pathname!=='/watch')throw Error('Use a public YouTube watch URL.');
const root=resolve('.test-output/live-'+Date.now()),extension=resolve(root,'extension');
await mkdir(root,{recursive:true});await cp('extension',extension,{recursive:true});
const manifest=JSON.parse(await readFile(resolve(extension,'manifest.json'),'utf8'));
const allowlist=process.argv.includes('--allowlist'),diagnose=process.argv.includes('--diagnose-pauses');
if(!allowlist)manifest.content_scripts.push({matches:['https://www.youtube.com/*'],js:['youtube.js'],run_at:'document_idle'});
manifest.key=generateKeyPairSync('rsa',{modulusLength:2048}).publicKey.export({type:'spki',format:'der'}).toString('base64');
await writeFile(resolve(extension,'manifest.json'),JSON.stringify(manifest));
if(allowlist)await writeFile(resolve(extension,'worker.js'),await readFile(resolve(extension,'worker.js'),'utf8')+'\nglobalThis.allowlistFixture={controller:allowlist,sync:syncDesktop,clientId:lecture.clientId};');
if(allowlist&&diagnose){const path=resolve(extension,'navigation-guard.js');await writeFile(path,(await readFile(path,'utf8')).replaceAll('media.pause()',"(console.warn('FOCUS_TEST_PAUSE',location.href,allowed),media.pause())").replaceAll('event.target.pause()',"(console.warn('FOCUS_TEST_PAUSE',location.href,allowed),event.target.pause())"));}
let context;const result={scope:'Public signed-out YouTube in isolated Chromium; native transport simulated; no Windows guard. Actual Chrome/PW account verification remains separate.'};
try {
  context=await chromium.launchPersistentContext(resolve(root,'profile'),{executablePath:process.env.FOCUS_CHROMIUM,headless:false,
    args:[`--load-extension=${extension}`,`--disable-extensions-except=${extension}`,'--window-position=-10000,-10000'],viewport:{width:1440,height:1000}});
  const worker=context.serviceWorkers()[0]||await context.waitForEvent('serviceworker');
  await worker.evaluate(nativeFixtureSetup);
  const page=await context.newPage();page.setDefaultTimeout(15000);
  result.pauseDiagnostics=diagnose;result.guardPauses=[];page.on('console',message=>{if(message.text().startsWith('FOCUS_TEST_PAUSE'))result.guardPauses.push(message.text());});
  if(diagnose)await page.addInitScript(()=>{window.playbackPauses=[];const pause=HTMLMediaElement.prototype.pause;HTMLMediaElement.prototype.pause=function(){window.playbackPauses.push({time:this.currentTime,stack:new Error().stack});return pause.call(this);};});
  await page.goto(url.href,{waitUntil:'domcontentloaded',timeout:30000});
  await page.locator('video').waitFor({state:'visible'});
  await page.locator('video').evaluate(async video=>{video.muted=true;await Promise.race([video.play(),new Promise((_,reject)=>setTimeout(()=>reject(Error('Playback did not start')),8000))]);});
  await page.waitForFunction(()=>{const v=document.querySelector('video');return v&&v.readyState>=2&&v.currentTime>1;},{},{timeout:20000});
  await page.waitForTimeout(2500);
  await page.screenshot({path:'.test-output/live-youtube-before.png'});
  if(allowlist){
    const before=await page.locator('video').boundingBox();
    await worker.evaluate(async address=>{
      const original=chrome.runtime.sendNativeMessage;
      chrome.runtime.sendNativeMessage=async(host,message)=>message.command==='bindWindow'?{ok:true,browserHandle:'123',browserPid:1,browserStarted:'1'}:message.command==='reportReady'?(globalThis.reply=message.reply,{ok:true}):original(host,message);
      const tab=(await chrome.tabs.query({})).find(tab=>tab.url===address),client=await allowlistFixture.clientId();
      const input={id:crypto.randomUUID(),anchor:client,clients:[client],selectedTabs:[{id:tab.id,windowId:tab.windowId,clientId:client}],allowedResources:[{kind:'url',value:address}]};
      await allowlistFixture.controller.receive({id:crypto.randomUUID(),kind:'prepareAllowlist',createdAt:Date.now(),input});
      if(reply.error)throw Error(reply.error);
      const session={...input,source:'allowlist',level:'easy',startedAt:Date.now(),endsAt:Date.now()+60000,durationMs:60000,timerPausedAt:null,exitAt:null,sites:[],lectures:[],tasks:[],studyApps:[],blockedApps:[],browserWindows:reply.windows};
      nativeFixture.session=session;await allowlistFixture.sync({ok:true,active:true,session});await allowlistFixture.controller.sync(session);
    },url.href);
    if(process.argv.includes('--health')){
      for(let i=0;i<8;i++){
        await page.waitForTimeout(4000);
        await worker.evaluate(async()=>{
          const s=nativeFixture.session;
          await allowlistFixture.controller.sync(s);
          if(s.stopped)throw Error(nativeFixture.calls.find(c=>c.command==='cancelLecture')?.issue||'Session stopped');
        });
      }
    }
    await page.waitForTimeout(1500);result.before=before;result.after=await page.locator('video').boundingBox();result.layoutUnchanged=JSON.stringify(before)===JSON.stringify(result.after);
  }else{
  const panel=page.locator('#focus-lecture-panel');await panel.locator('#chip').click();await panel.locator('#start').click();
  await page.waitForFunction(()=>document.documentElement.classList.contains('focus-lecture-active'));
  await panel.locator('#chip').click();await panel.locator('#health').filter({hasText:'Restrictions checked'}).waitFor();
  }
  await page.waitForFunction(()=>{const v=document.querySelector('video');return v&&v.readyState>=2&&v.getBoundingClientRect().height>100;},{},{timeout:15000});const picture=await page.screenshot({path:'.test-output/live-youtube-active.png'});
  result.visibleFrame=await page.evaluate(async bytes=>{const bitmap=await createImageBitmap(new Blob([new Uint8Array(bytes)],{type:'image/png'}));const canvas=document.createElement('canvas');canvas.width=bitmap.width;canvas.height=bitmap.height;const ctx=canvas.getContext('2d');ctx.drawImage(bitmap,0,0);const data=ctx.getImageData(70,100,850,700).data;let bright=0,total=0;for(let i=0;i<data.length;i+=64){if(Math.max(data[i],data[i+1],data[i+2])>35)bright++;total++;}return bright/total;},[...picture]);
  result.player=await page.locator('video').evaluate(video=>({width:video.videoWidth,height:video.videoHeight,readyState:video.readyState,paused:video.paused,currentTime:video.currentTime,visibleWidth:video.getBoundingClientRect().width,visibleHeight:video.getBoundingClientRect().height}));
  result.platformPauses=await page.evaluate(()=>window.playbackPauses);
  result.layout=await page.locator('video').evaluate(video=>{const chain=[];for(let node=video;node&&chain.length<14;node=node.parentElement){const s=getComputedStyle(node),b=node.getBoundingClientRect();chain.push({tag:node.tagName,id:node.id,classes:node.className,rect:{x:b.x,y:b.y,width:b.width,height:b.height},position:s.position,visibility:s.visibility,opacity:s.opacity,overflow:s.overflow,transform:s.transform,zIndex:s.zIndex});}return chain;});
  result.ok=result.player.readyState>=2&&result.player.width>0&&result.player.visibleHeight>100&&!result.player.paused&&result.visibleFrame>.01&&(!allowlist||result.layoutUnchanged);
} catch(error){result.ok=false;result.error=error.stack||error.message;}
finally {
  if(context)await context.close();
  await writeFile('.test-output/live-youtube-result.json',JSON.stringify(result,null,2));
  if(root.startsWith(resolve('.test-output')+sep))await rm(root,{recursive:true,force:true,maxRetries:5});
}
console.log(JSON.stringify(result,null,2));
if(!result.ok)process.exitCode=1;
