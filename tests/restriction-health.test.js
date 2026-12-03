import test from 'node:test';
import assert from 'node:assert/strict';
import {inspectRestrictions} from '../extension/restriction-health.js';
import {createLectureSession} from '../extension/lecture.js';
import {buildRules} from '../extension/core.js';

test('restriction health requires the live guard, installed rules, selected tab and fullscreen',async()=>{
  const tab={id:1,windowId:2,url:'https://www.youtube.com/watch?v=abcdefghijk',active:true};
  const session=createLectureSession({minutes:5,level:'hard'},tab,{state:'normal'});
  const state={active:true,guardResponsive:true,session};
  let installed=buildRules(session,'chrome-extension://fixture/blocked.html');
  const window={state:'fullscreen'};
  let playerVisible=true;
  const api={scripting:{executeScript:async()=>[{frameId:0,result:playerVisible?{area:100000}:null}]},runtime:{getURL:path=>'chrome-extension://fixture/'+path},
    declarativeNetRequest:{getDynamicRules:async()=>installed},
    tabs:{get:async()=>tab},windows:{get:async()=>window}};
  const inspect=()=>inspectRestrictions(api,async()=>state,session);
  assert.equal((await inspect()).ok,true);
  session.playback='playing';state.guardResponsive=false;
  assert.equal((await inspect()).checks.guard,false,'Playback cannot certify protection');
  state.guardResponsive=true;installed=[];
  assert.equal((await inspect()).checks.rules,false);
  installed=buildRules(session,'chrome-extension://fixture/blocked.html');tab.active=false;
  assert.equal((await inspect()).checks.tab,false);
  tab.active=true;window.state='normal';
  assert.equal((await inspect()).checks.fullscreen,false);
  window.state='fullscreen';playerVisible=false;assert.equal((await inspect()).checks.player,false);playerVisible=true;state.active=false;
  assert.equal((await inspect()).ok,false);
  api.windows.get=()=>new Promise(()=>{});
  await assert.rejects(inspectRestrictions(api,async()=>state,session,10),/timed out/);
});
