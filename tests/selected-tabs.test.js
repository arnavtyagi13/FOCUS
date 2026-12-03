import test from 'node:test';
import assert from 'node:assert/strict';
import {selectedTabs} from '../extension/selected-tabs.js';

test('tab cleanup retains recovery state after an unpin failure and retries',async()=>{
  let saved,fail=true;
  const tab={id:1,windowId:2,pinned:false,url:'https://study.test/lesson'};
  const api={
    runtime:{getURL:path=>'chrome-extension://test/'+path},
    storage:{session:{get:async()=>({protectedStudyTabs:saved}),set:async value=>{saved=structuredClone(value.protectedStudyTabs);},remove:async()=>{saved=null;}}},
    tabs:{query:async()=>[tab,{id:2,url:'about:blank'}],update:async(_id,value)=>{if(!value.pinned&&fail)throw Error('Chrome busy');Object.assign(tab,value);}}
  };
  const controller=selectedTabs(api);
  await controller.sync({id:'session'},[{windowId:2,selectedPages:[{id:1,url:tab.url,wasPinned:false}]}]);
  assert.equal(tab.pinned,true);
  await assert.rejects(controller.sync(null,[]),/Chrome busy/);
  assert.equal(saved.id,'session');
  fail=false;
  await controller.sync(null,[]);
  assert.equal(tab.pinned,false);assert.equal(saved,null);
});
