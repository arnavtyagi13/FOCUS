import test from 'node:test';
import assert from 'node:assert/strict';
import {platformFor,pageIdentity,matchesLecture,selectPlayer} from '../extension/platforms.js';
import {createDiscovery} from '../extension/discovery.js';
import {createLectureSession,remainingSeconds} from '../extension/lecture.js';
import {isActive,shouldBlock,buildRules} from '../extension/core.js';

test('explicit platform adapters reject lookalikes and bind PW to one page',()=>{
  assert.equal(platformFor('https://www.pw.live/study/batches/chemistry/lecture/1').id,'pw');
  assert.equal(platformFor('https://pw.live.evil.test/study/lecture'),null);
  assert.equal(platformFor('https://vimeo.com/123456').id,'vimeo');
  const url='https://www.pw.live/study/lesson?id=1&batch=2';
  const s=createLectureSession({minutes:30,level:'easy'},{id:1,windowId:2,url,title:'Chemistry'}, {state:'normal'},1000,{frameId:3,frameUrl:'https://player.example.test/frame'});
  assert.equal(s.lockedFrameId,3);assert.equal(s.platform,'pw');
  assert.equal(matchesLecture('https://www.pw.live/study/lesson?batch=2&id=1',s),true);
  assert.equal(shouldBlock('https://www.pw.live/study/lesson?id=2&batch=2',s,1000),true);
  const allow=buildRules(s,'chrome-extension://test/blocked',1000).find(r=>r.action.type==='allow');
  assert.equal(new RegExp(allow.condition.regexFilter).test(url),true);assert.equal(new RegExp(allow.condition.regexFilter).test(url+'extra'),false);
});
test('explicit timer pause freezes remaining time without ending restrictions',()=>{
  const s={endsAt:2000,timerPausedAt:1000,remainingMs:9000,stopped:false};
  assert.equal(isActive(s,900000),true);assert.equal(remainingSeconds(s,900000),9);
  s.timerPausedAt=null;s.endsAt=910000;assert.equal(remainingSeconds(s,901000),9);
});
test('discovery picks the most recently accessed supported tab with a real player',async()=>{
  const replies=[],starts=[];
  const tabs=[{id:1,windowId:4,url:'https://www.youtube.com/watch?v=abcdefghijk',title:'Older',lastAccessed:10},{id:2,windowId:4,url:'https://www.pw.live/study/lecture/42',title:'PW chemistry',lastAccessed:20}];
  const api={tabs:{query:async()=>tabs,get:async id=>tabs.find(t=>t.id===id),update:async()=>{}},windows:{update:async()=>{}},scripting:{executeScript:async()=>[{frameId:7,result:{frameUrl:'https://player.example.test',area:500000,playing:true}}]}};
  const d=createDiscovery({api,native:async(c,m)=>{replies.push([c,m]);},clientId:async()=>'profile',start:async(...args)=>starts.push(args)});
  await d.receive({id:'a',kind:'detect',createdAt:Date.now()});const candidate=replies[0][1].candidate;
  assert.equal(candidate.tabId,2);assert.equal(candidate.frameId,7);
  await d.receive({id:'b',kind:'start',createdAt:Date.now(),clientId:'profile',candidate,input:{minutes:10,level:'easy'}});
  assert.equal(starts.length,1);assert.equal(starts[0][1].fromDesktop,true);
  await d.receive({id:'b',kind:'start',createdAt:Date.now(),clientId:'profile',candidate,input:{minutes:10,level:'easy'}});assert.equal(starts.length,1);
});

test('setup acknowledgement requires a live reply from the requested browser',async()=>{
  const replies=[];
  const d=createDiscovery({api:{},clientId:async()=>'fixture',native:async(c,m)=>replies.push([c,m])});
  const browser=navigator.userAgent.includes('Edg/')?'edge':'chrome';
  await d.receive({id:'wrong',kind:'connect',browser:browser==='chrome'?'edge':'chrome',createdAt:Date.now()});
  assert.equal(replies.length,0);
  await d.receive({id:'old',kind:'connect',browser,createdAt:Date.now()-21000});assert.equal(replies.length,0);
  const request={id:'right',kind:'connect',browser,createdAt:Date.now()};
  await d.receive(request);await d.receive(request);
  assert.deepEqual(replies,[['completeRequest',{requestId:'right',error:''}]]);
});

test('a paused lecture outranks a smaller playing advert and YouTube stays in its main frame',()=>{
 const frames=[{frameId:0,result:{area:900000,playing:false}},{frameId:7,result:{area:75000,playing:true}}];
 assert.equal(selectPlayer(frames,{id:'pw'}).frameId,0);
 frames[1].result.area=1000000;assert.equal(selectPlayer(frames,{id:'youtube'}).frameId,0);
 assert.equal(selectPlayer([],{id:'pw'}),null);
});
