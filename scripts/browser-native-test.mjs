// Real Chrome extension + native host + readiness transaction. Never commits a restriction session.
import {createRequire} from 'node:module';
import {cp,mkdir,readFile,writeFile,rm} from 'node:fs/promises';
import {resolve,join,sep} from 'node:path';
import {generateKeyPairSync,createHash} from 'node:crypto';
import {spawn,spawnSync} from 'node:child_process';
import assert from 'node:assert/strict';
import {testDesktop} from './interactive-focus-test.mjs';
const require=createRequire(import.meta.url),{chromium}=require(process.env.FOCUS_PLAYWRIGHT||'playwright');
const root=resolve('.test-output/browser-native-'+crypto.randomUUID()),extension=resolve(root,'extension'),state=resolve(root,'state');
const helper=resolve(process.argv[2]||'dist/FocusHost.exe'),host='com.focus.integration.'+crypto.randomUUID().replaceAll('-','');
const registry='HKCU:\\Software\\Google\\Chrome\\NativeMessagingHosts\\'+host;
const quote=value=>"'"+value.replaceAll("'","''")+"'";
function powershell(command){const result=spawnSync('powershell.exe',['-NoProfile','-Command',"$ErrorActionPreference='Stop';"+command],{encoding:'utf8',windowsHide:true});assert.equal(result.status,0,result.stderr||result.stdout);}
function native(message){return new Promise((done,fail)=>{
  const child=spawn(helper,[],{windowsHide:true,env:{...process.env,FOCUS_TEST_DATA_DIR:state,FOCUS_STUDY_WORKSPACE:process.argv.includes("--workspace")?"1":"0"}}),chunks=[];
  child.on('error',fail);child.stdout.on('data',chunk=>chunks.push(chunk));child.on('exit',code=>{try{assert.equal(code,0);const result=JSON.parse(Buffer.concat(chunks).subarray(4).toString());assert.equal(result.ok,true,result.error);done(result);}catch(error){fail(error);}});
  const body=Buffer.from(JSON.stringify(message)),header=Buffer.alloc(4);header.writeInt32LE(body.length);child.stdin.end(Buffer.concat([header,body]));
});}
await mkdir(root,{recursive:true});await cp('extension',extension,{recursive:true});
const manifest=JSON.parse(await readFile(resolve(extension,'manifest.json'),'utf8'));
manifest.key=generateKeyPairSync('rsa',{modulusLength:2048}).publicKey.export({type:'spki',format:'der'}).toString('base64');
const hash=createHash('sha256').update(Buffer.from(manifest.key,'base64')).digest();
const id=[...hash.subarray(0,16)].map(byte=>String.fromCharCode(97+(byte>>4),97+(byte&15))).join('');
await writeFile(resolve(extension,'manifest.json'),JSON.stringify(manifest));
const bridgeFile=resolve(extension,'native-bridge.js');await writeFile(bridgeFile,(await readFile(bridgeFile,'utf8')).replace("'com.focus.study'",JSON.stringify(host)));
await writeFile(resolve(root,'helper-path.txt'),helper);
if(process.argv.includes('--workspace'))await writeFile(resolve(root,'workspace-test.flag'),'explicit test opt-in');
const compiler=join(process.env.WINDIR,'Microsoft.NET/Framework64/v4.0.30319/csc.exe'),proxy=resolve(root,'NativeTestHost.exe');
const compiled=spawnSync(compiler,['/nologo','/target:exe',`/out:${proxy}`,resolve('tests/fixtures/NativeTestHost.cs')],{encoding:'utf8',windowsHide:true});assert.equal(compiled.status,0,compiled.stdout+compiled.stderr);
const hostManifest=resolve(root,'native-host.json');await writeFile(hostManifest,JSON.stringify({name:host,description:'Isolated Focus readiness test',path:proxy,type:'stdio',allowed_origins:[`chrome-extension://${id}/`]}));
let context,registered=false;
try{
  powershell(`if(Test-Path -LiteralPath ${quote(registry)}){throw 'Test host already exists'};New-Item -Path ${quote(registry)} -Force | Out-Null;Set-Item -LiteralPath ${quote(registry)} -Value ${quote(hostManifest)}`);registered=true;
  context=await chromium.launchPersistentContext(resolve(root,'profile'),{executablePath:process.env.FOCUS_CHROMIUM,headless:false,args:[`--load-extension=${extension}`,`--disable-extensions-except=${extension}`,'--window-position=-10000,-10000'],viewport:{width:1280,height:850}});
  const worker=context.serviceWorkers()[0]||await context.waitForEvent('serviceworker');
  await context.route('https://study.test/**',route=>route.fulfill({contentType:'text/html',body:'<title>Selected lecture</title><input id="draft"><video muted controls></video><script>const c=document.createElement("canvas");c.width=640;c.height=360;const ctx=c.getContext("2d");ctx.fillStyle="teal";ctx.fillRect(0,0,640,360);const v=document.querySelector("video");v.srcObject=c.captureStream(2);v.play();setInterval(()=>ctx.fillRect(0,0,640,360),500);</script>'}));
  const [lecture,window]=await Promise.all([context.waitForEvent('page'),worker.evaluate(()=>chrome.windows.create({url:'https://study.test/lecture',type:'normal'}))]);
  await lecture.locator('#draft').fill('Keep these notes');await lecture.waitForFunction(()=>document.querySelector('video').currentTime>0);
  const before=await lecture.evaluate(()=>({origin:performance.timeOrigin,width:document.querySelector('video').getBoundingClientRect().width}));
  await worker.evaluate(id=>chrome.windows.update(id,{state:'minimized'}),window.id);
  let status;
  for(let attempt=0;attempt<60;attempt++){status=await native({command:'status'});if(status.browserConnected&&status.profiles.length)break;await new Promise(resolve=>setTimeout(resolve,100));}
  if(!status.browserConnected){const probe=await worker.evaluate(host=>new Promise(resolve=>{const port=chrome.runtime.connectNative(host),timer=setTimeout(()=>{resolve('No native reply within two seconds');port.disconnect();},2000);port.onDisconnect.addListener(()=>{clearTimeout(timer);resolve(chrome.runtime.lastError?.message||'Disconnected');});port.postMessage({command:'watch',clientVersion:7});port.onMessage.addListener(message=>{clearTimeout(timer);resolve(message);port.disconnect();});}),host);console.log('Native connection diagnostic:',JSON.stringify(probe));}
  assert.equal(status.browserConnected,true,'Chrome did not establish a real native connection');
  const profile=status.profiles[0],tab=await worker.evaluate(async()=> (await chrome.tabs.query({url:'https://study.test/lecture'}))[0]);
  const request=(await native({command:'prepareAllowlist',input:{id:crypto.randomUUID(),anchor:profile.clientId,clients:[profile.clientId],selectedTabs:[{id:tab.id,windowId:tab.windowId,clientId:profile.clientId}],allowedResources:[{kind:'url',value:tab.url}]}})).request;
  assert.equal((await native({command:'inventory'})).request.id,request.id,'Refresh overwrote preparation');
  const deadline=Date.now()+12000;
  do{status=await native({command:'status'});if(status.ready.length)break;await new Promise(resolve=>setTimeout(resolve,100));}while(Date.now()<deadline);
  assert.equal(status.ready.length,1,'Real Chrome/native preparation timed out');assert.equal(status.ready[0].error,'');assert.ok(Number(status.ready[0].windows[0].browserHandle)>0);
  assert.notEqual((await worker.evaluate(id=>chrome.windows.get(id),window.id)).state,'minimized');
  const binding=status.ready[0].windows[0];
  assert.equal(binding.selectedPages[0].id,tab.id);
  const spare=await worker.evaluate(id=>chrome.tabs.get(id),binding.spare);
  assert.equal(spare.windowId,window.id);assert.equal(spare.active,false);
  assert.equal(await lecture.evaluate(()=>performance.timeOrigin),before.origin);assert.equal(await lecture.locator('#draft').inputValue(),'Keep these notes');
  assert.equal(await lecture.locator('video').evaluate(video=>video.getBoundingClientRect().width),before.width);
  if(process.argv.includes('--interactive-approved'))await testDesktop({helper,state,worker,profile,tab,binding,root,native});
  await native({command:'completeRequest',requestId:request.id,error:'Test rollback'});
  for(let attempt=0;attempt<40;attempt++){if(!(await worker.evaluate(()=>chrome.declarativeNetRequest.getDynamicRules())).length)break;await new Promise(resolve=>setTimeout(resolve,100));}
  assert.equal((await worker.evaluate(()=>chrome.declarativeNetRequest.getDynamicRules())).length,0);assert.equal((await native({command:'status'})).active,false);
  await lecture.waitForFunction(()=>document.visibilityState==='visible');
  for(let i=0;i<25 && (await worker.evaluate(id=>chrome.tabs.query({windowId:id}),window.id)).length!==1;i++)await new Promise(resolve=>setTimeout(resolve,80));
  assert.equal((await worker.evaluate(id=>chrome.tabs.query({windowId:id}),window.id)).length,1);
  console.log(process.argv.includes('--interactive-approved')
    ? 'Authorized interactive desktop test finished and recovered. Chrome/native preparation and cleanup also passed.'
    : 'Real Chrome/native startup passed: persistent port, request delivery, readiness, window restore/binding, video/notes preserved, rollback. No session or Windows restrictions started.');
}finally{
  if(context)await context.close();
  if(registered)powershell(`Remove-Item -LiteralPath ${quote(registry)} -Force`);
  if(root.startsWith(resolve('.test-output')+sep))await rm(root,{recursive:true,force:true,maxRetries:5});
}
