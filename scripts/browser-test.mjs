// Use the already available Playwright package. No production dependencies.
import {createRequire} from 'node:module';
import {createHash} from 'node:crypto';
import {resolve,sep} from 'node:path';
import {mkdir,rm,readFile} from 'node:fs/promises';
import assert from 'node:assert/strict';
import {spawn} from 'node:child_process';
const require=createRequire(import.meta.url);
const {chromium}=require(process.env.FOCUS_PLAYWRIGHT || 'playwright');
await mkdir('.test-output',{recursive:true});
const extension=resolve('extension');
const manifest=JSON.parse(await readFile(resolve(extension,'manifest.json'),'utf8'));
const hash=createHash('sha256').update(Buffer.from(manifest.key,'base64')).digest('hex').slice(0,32);
const stableId=[...hash].map(n=>String.fromCharCode(97+parseInt(n,16))).join('');
const appUrl=`chrome-extension://${stableId}/index.html`;
const profile=resolve(`.test-output/browser-${Date.now()}`);
const context=await chromium.launchPersistentContext(profile,{
  executablePath:process.env.FOCUS_CHROMIUM,
  headless:false,timeout:15000,viewport:{width:1440,height:1300},
  args:[`--disable-extensions-except=${extension}`,`--load-extension=${extension}`,'--window-position=-10000,-10000']
});
try {
  let worker=context.serviceWorkers()[0] || await context.waitForEvent('serviceworker');
  const id=new URL(worker.url()).host;
  assert.equal(id,stableId);
  const appOpened=context.waitForEvent('page',{timeout:10000});
  const launcher=spawn(process.env.FOCUS_CHROMIUM||chromium.executablePath(),[`--user-data-dir=${profile}`,'--profile-directory=Default','--new-window',appUrl],{windowsHide:true});
  launcher.stderr.on('data',chunk=>console.error('Browser launch output:',chunk.toString().slice(0,1000)));
  launcher.on('error',error=>console.error('Browser app launch:',error.message));
  const appPage=await appOpened;
  await appPage.waitForURL(appUrl,{timeout:10000});
  await appPage.waitForSelector('#sessionForm');
  console.log('Browser-window launch and stable extension identity passed.');
  await worker.evaluate(()=>chrome.storage.local.clear());
  await worker.evaluate(async()=>{const r=await chrome.declarativeNetRequest.getDynamicRules();await chrome.declarativeNetRequest.updateDynamicRules({removeRuleIds:r.map(x=>x.id)});});
  const page=await context.newPage();const errors=[];
  page.on('pageerror',error=>errors.push(error.message));
  await page.goto(`chrome-extension://${id}/index.html`);
  await page.waitForSelector('#sessionForm');
  await page.locator('#sites').fill('example.test');
  await page.locator('#tasks').fill('Read chapter\nSolve exercise');
  await page.screenshot({path:'.test-output/setup-desktop.png',fullPage:true});
  await page.locator('#reviewStart').click();await page.locator('#acknowledge').check();await page.locator('#confirmStart').click();
  await page.locator('#active').waitFor({state:'visible'});
  assert.equal(await page.locator('#activeTasks input:disabled').count(),2);
  const rules=await worker.evaluate(()=>chrome.declarativeNetRequest.getDynamicRules());assert.equal(rules.length,1);
  await context.route('https://example.test/**',route=>route.fulfill({body:'This should be blocked'}));
  const blocked=await context.newPage();await blocked.goto('https://example.test/').catch(()=>{});
  await blocked.waitForURL(`chrome-extension://${id}/blocked.html`);
  await page.locator('#exit').click();await page.waitForFunction(()=>document.querySelector('#exit').disabled);
  await page.screenshot({path:'.test-output/active-desktop.png',fullPage:true});
  // Test expiration without waiting 25 minutes. This affects only our isolated profile.
  await worker.evaluate(async()=>{const {session}=await chrome.storage.local.get('session');session.endsAt=Date.now()-1;await chrome.storage.local.set({session});});
  await page.reload();await page.locator('#historySection').waitFor({state:'visible'});
  assert.equal((await worker.evaluate(()=>chrome.declarativeNetRequest.getDynamicRules())).length,0);
  await page.locator('#history input[type=checkbox]').first().check();
  assert.equal(await worker.evaluate(async()=>(await chrome.storage.local.get('history')).history[0].tasks[0].done),true);
  // Multiple selected lectures, URL exceptions, blocked in-page navigation.
  await page.locator('#lectures').fill('https://youtu.be/dQw4w9WgXcQ\nhttps://youtube.com/watch?v=abcdefghijk');
  await page.locator('#reviewStart').click();await page.locator('#acknowledge').check();await page.locator('#confirmStart').click();
  await page.locator('#active').waitFor({state:'visible'});
  await context.route('https://www.youtube.com/**',route=>route.fulfill({contentType:'text/html',body:'<html><body><ytd-watch-flexy><video></video><div id="secondary">recommendations</div><h1>Test lecture</h1></ytd-watch-flexy></body></html>'}));
  const lecture=await context.newPage();await lecture.goto('https://www.youtube.com/watch?t=5&v=dQw4w9WgXcQ');
  console.log('Lecture fixture state:',await lecture.evaluate(()=>({url:location.href,styles:[...document.querySelectorAll('style')].map(s=>s.textContent)})));
  await lecture.waitForFunction(()=>getComputedStyle(document.querySelector('#secondary')).display==='none',null,{timeout:8000});
  await lecture.evaluate(()=>history.pushState({},'','/watch?v=zyxwvutsrqp'));
  await lecture.waitForURL(`chrome-extension://${id}/blocked.html`);
  await page.setViewportSize({width:390,height:844});await page.screenshot({path:'.test-output/active-mobile.png',fullPage:true});
  assert.equal(await page.evaluate(()=>document.documentElement.scrollWidth<=innerWidth),true);
  assert.deepEqual(errors,[]);
  console.log('Real Chromium extension checks passed: setup, rules, redirect, exit delay, expiry, task completion, multiple lectures, hidden recommendations, SPA navigation, narrow layout.');
  console.log('Screenshots saved under .test-output. Personal browser profiles were not used.');
} catch(error) {
  console.error('Browser debug:',context.pages().map(p=>p.url()));
  console.error('Session debug:',await context.serviceWorkers()[0]?.evaluate(()=>chrome.storage.local.get('session')));
  throw error;
} finally {await context.close();if(profile.startsWith(resolve('.test-output')+sep))await rm(profile,{recursive:true,force:true,maxRetries:5});}
