import test from 'node:test';
import assert from 'node:assert/strict';
import {domains,videoId,createSession,shouldBlock,requestExit,canFinishExit,buildRules} from '../extension/core.js';
const now=1700000000000;
const input={minutes:25,level:'easy',sites:'web.whatsapp.com',lectureLinks:'https://youtu.be/dQw4w9WgXcQ',tasks:'Read chapter\nSolve examples',studyApps:[],blockedApps:[]};
const session=(overrides={})=>createSession({...input,...overrides},now);
test('normalizes and deduplicates domains, rejects paths, credentials and ports',()=>{
  assert.deepEqual(domains('https://www.Example.com/ example.com,web.whatsapp.com'),['example.com','web.whatsapp.com']);
  for(const invalid of ['youtube.com/watch?v=abc','https://user@example.com','example.com:8000','file:///C:/','localhost','example.com?x=1']) assert.throws(()=>domains(invalid));
});
test('video identity accepts query order and timestamps, rejects lookalikes and duplicate IDs',()=>{
  for(const url of ['https://youtu.be/dQw4w9WgXcQ?t=3','https://www.youtube.com/watch?list=PL123&v=dQw4w9WgXcQ&t=20'])assert.equal(videoId(url),'dQw4w9WgXcQ');
  for(const url of ['https://youtube.com.evil.test/watch?v=dQw4w9WgXcQ','https://youtube.com/watch?v=dQw4w9WgXcQ&v=abcdefghijk','https://youtube.com/playlist?list=PL123','https://youtu.be/dQw4w9WgXcQ/other','javascript:alert(1)'])assert.equal(videoId(url),null);
});
test('blocks selected hosts and subdomains but preserves lecture exceptions',()=>{
  const s=session({sites:'youtube.com web.whatsapp.com'});
  assert.equal(shouldBlock('https://web.whatsapp.com/',s,now),true);
  assert.equal(shouldBlock('https://a.web.whatsapp.com/',s,now),true);
  assert.equal(shouldBlock('https://web.whatsapp.com.evil.test/',s,now),false);
  assert.equal(shouldBlock('https://www.youtube.com/watch?v=dQw4w9WgXcQ&t=30',s,now),false);
  for(const url of ['https://www.youtube.com/','https://youtube.com/shorts/abcdefghijk','https://youtube.com/watch?v=abcdefghijk','https://youtube-nocookie.com/embed/abcdefghijk'])assert.equal(shouldBlock(url,s,now),true);
  assert.equal(shouldBlock('https://youtube.com/',s,s.endsAt),false);
});
test('supports multiple lectures and app-only sessions without forcing YouTube rules',()=>{
  const s=session({lectureLinks:input.lectureLinks+' https://youtube.com/watch?v=abcdefghijk'});assert.equal(s.lectures.length,2);
  assert.equal(shouldBlock('https://youtube.com/watch?v=abcdefghijk',s,now),false);
  const apps=session({lectureLinks:'',sites:'',studyApps:['C:\\Apps\\Reader.exe']});assert.equal(apps.studyApps.length,1);assert.equal(shouldBlock('https://youtube.com/',apps,now),false);
});
test('validates duration, level, empty sessions and conflicting apps',()=>{
  for(const minutes of [0,-1,1.2,481,Infinity])assert.throws(()=>session({minutes}));
  assert.throws(()=>session({level:'unknown'}));
  assert.throws(()=>session({sites:'',lectureLinks:''}));
  assert.throws(()=>session({studyApps:['C:\\a.exe'],blockedApps:['c:\\A.exe']}));
});
test('Easy exit persists its first deadline and cannot finish early',()=>{
  const s=requestExit(session(),now);assert.equal(s.exitAt,now+30000);
  assert.equal(requestExit(s,now+10000).exitAt,s.exitAt);
  assert.equal(canFinishExit(s,now+29999),false);assert.equal(canFinishExit(s,now+30000),true);
});
test('Hard requires five minutes; Extreme has no normal early exit',()=>{
  const s=requestExit(session({level:'hard'}),now);assert.equal(s.exitAt,now+300000);assert.equal(canFinishExit(s,now+299999),false);
  const extreme=session({level:'extreme'});assert.throws(()=>requestExit(extreme,now));assert.equal(canFinishExit(extreme,now),false);assert.equal(canFinishExit(extreme,extreme.endsAt),true);
});

test('custom exit waits restart in full and reject invalid durations',()=>{
  const custom={...session({level:'hard'}),exitWaitMs:90000};
  const requested=requestExit(custom,now);assert.equal(requested.exitAt,now+90000);
  assert.equal(requestExit(requested,now+10000).exitAt,requested.exitAt);
  assert.equal(requestExit({...requested,exitAt:null},now+20000).exitAt,now+110000);
  for(const exitWaitMs of [0,-1,Infinity,NaN,1001,3601000])assert.throws(()=>requestExit({...custom,exitWaitMs},now));
  assert.throws(()=>requestExit({...custom,level:'extreme'},now));
});
test('declarative rules match only selected video IDs and are empty after expiry',()=>{
  const s=session({sites:'youtube.com web.whatsapp.com'}),rules=buildRules(s,'chrome-extension://test/blocked.html',now);
  assert.equal(new Set(rules.map(r=>r.id)).size,rules.length);
  const allow=rules.find(r=>r.action.type==='allow');const regex=new RegExp(allow.condition.regexFilter);
  assert.equal(regex.test('https://www.youtube.com/watch?t=5&v=dQw4w9WgXcQ&list=PL123'),true);
  assert.equal(regex.test('https://www.youtube.com/watch?v=dQw4w9WgXcQextra'),false);
  assert.equal(regex.test('https://www.youtube.com.evil.test/watch?v=dQw4w9WgXcQ'),false);
  assert.deepEqual(buildRules(s,'extension://blocked',s.endsAt),[]);
});
test('tasks start unticked and are bounded; every session has its own identity',()=>{
  const a=session(),b=session();assert.notEqual(a.id,b.id);assert.deepEqual(a.tasks,[{text:'Read chapter',done:false},{text:'Solve examples',done:false}]);
});
