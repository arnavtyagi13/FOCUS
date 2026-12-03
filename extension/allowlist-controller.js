import {allows,allowlistRules} from './allowlist.js';
import {withDeadline} from './async-limit.js';
import {selectedTabs} from './selected-tabs.js';

const canonical=value=>JSON.stringify(value,(_key,item)=>item&&typeof item==='object'&&!Array.isArray(item)?Object.fromEntries(Object.keys(item).sort().map(key=>[key,item[key]])):item);

export function createAllowlistController({api,native,clientId,current,rules}) {
  let lastRestore=0;
  let restoreSession=null,restoreGeneration=0;
  const deferredProbes=new Map();
  const pageTimeout='The page controls stopped responding.';
  const protectedTabs=selectedTabs(api);
  let handled=null,pending=null,lastCheck=0,lastInventory=null;
  const controlURL=()=>api.runtime.getURL('allowed.html');
  const ownPage=url=>url===controlURL()||url?.startsWith(api.runtime.getURL('blocked.html'));
  const permitted=(session,url)=>ownPage(url)||allows(session.allowedResources,url);
  async function restoreFocus(session){
    if(session?.source!=='allowlist'||session.stopped){restoreSession=null;lastRestore=0;restoreGeneration++;return;}
    if(restoreSession!==session.id){restoreSession=session.id;lastRestore=0;restoreGeneration++;}
    if(!session.restoreAt||session.restoreAt<=lastRestore)return;
    const id=await clientId();
    const target=session.browserWindows.find(window=>window.clientId===id&&window.browserHandle===session.restoreHandle);
    if(!target)return;
    lastRestore=session.restoreAt;
    const generation=++restoreGeneration;
    const window=await api.windows.get(target.windowId);
    if(generation!==restoreGeneration||restoreSession!==session.id)return;
    await api.windows.update(target.windowId,{focused:true,...(window.state==='minimized'?{state:'normal'}:{})});
  }
  async function rulesMatch(session){
    const installed=await withDeadline(api.declarativeNetRequest.getDynamicRules(),3000,'Chrome did not respond to the website rules check.');
    return canonical(installed.sort((a,b)=>a.id-b.id))===canonical(allowlistRules(session,api.runtime.getURL('blocked.html')));
  }

  async function inventory(force=true) {
    const id=await clientId();
    const tabs=(await api.tabs.query({})).filter(tab=>/^https?:\/\//.test(tab.url||'')&&tab.url.length<=2048)
      .sort((a,b)=>Number(b.active)-Number(a.active)||(b.lastAccessed||0)-(a.lastAccessed||0)).slice(0,30)
      .map(tab=>({id:tab.id,windowId:tab.windowId,title:String(tab.title||tab.url).slice(0,120),url:tab.url,lastAccessed:tab.lastAccessed||0}));
    const signature=JSON.stringify(tabs);
    if(!force&&signature===lastInventory)return;
    await native('reportProfile',{profile:{clientId:id,browser:navigator.userAgent.includes('Edg/')?'Edge':'Chrome',tabs}});
    lastInventory=signature;
  }

  async function mark(tabId,token,restore=null) {
    const tab=await api.tabs.get(tabId);
    if(ownPage(tab.url))return await api.tabs.sendMessage(tabId,{type:'focusWindowTitle',token,restore});
    const result=await api.scripting.executeScript({target:{tabId},func:(token,restore)=>{
      const marker=`[Focus:${token}]`;
      if(restore!==null){if(document.title.startsWith(marker))document.title=restore;return null;}
      const original=document.title;document.title=marker+' '+original;return original;
    },args:[token,restore]});
    return result[0]?.result;
  }

  async function ensureNavigation(tab,starting=true){
    const timeout=pageTimeout;
    const ping=ms=>withDeadline(api.tabs.sendMessage(tab.id,{type:'focusNavigationReady'},{frameId:0}),ms,timeout);
    try{if(await ping(1000)===true)return;}
    catch(error){
      // A busy renderer can miss one deadline while the navigation listener is intact.
      if(error.message===timeout){
        if(!starting)throw error;
        if(await ping(2000)===true)return;
      }
    }
    const target={tabId:tab.id,allFrames:true};
    // A worker/extension reload can leave a stale readiness flag in an existing page.
    await withDeadline(api.scripting.executeScript({target,func:()=>{delete globalThis.focusNavigationReady;delete globalThis.focusNavigationVersion;}}),2000,timeout);
    const frames=await withDeadline(api.scripting.executeScript({target,files:['navigation-guard.js']}),4000,timeout);
    if(!frames.some(frame=>frame.frameId===0&&frame.result===true)||await withDeadline(api.tabs.sendMessage(tab.id,{type:'focusNavigationReady'},{frameId:0}),1000,timeout)!==true)throw Error('The page controls could not be initialized.');
  }

  async function bind(tab) {
    const token=crypto.randomUUID(),deadline=Date.now()+5000;let original=null;
    try {
      for(let attempt=0;attempt<12;attempt++){
        try{if(original===null)original=await withDeadline(mark(tab.id,token),2000,'The browser page did not respond.');return {...await withDeadline(native('bindWindow',{token}),750,'The browser window did not respond.'),clientId:await clientId(),windowId:tab.windowId};}
        catch(error){if(attempt===11||Date.now()>=deadline)throw error;await new Promise(resolve=>setTimeout(resolve,50));}
      }
    } finally {if(original!==null&&original!==undefined)await mark(tab.id,token,original).catch(error=>console.warn('Could not restore the page title:',error));}
  }

  async function clearPending(expected=null) {
    if(!pending||(expected&&pending!==expected))return;
    const old=pending;clearTimeout(old.timeout);pending=null;await api.alarms.clear('allowlistPreparation');
    const session=await current();
    if(session?.id!==old.sessionId){
      try{await rules(session);}
      finally{
        for(const id of old.created)await api.tabs.remove(id).catch(()=>{});
        for(const tab of old.previous)await api.tabs.update(tab,{active:true}).catch(()=>{});
      }
    }
  }

  async function prepare(request) {
    const input=request.input,id=await clientId();
    if(!input.clients.includes(id))return;
    await clearPending();
    pending={sessionId:input.id,requestId:request.id,created:[],previous:[]};const work=pending;pending.timeout=setTimeout(()=>clearPending().catch(console.error),25000);
    await api.alarms.create('allowlistPreparation',{when:Date.now()+25000});
    const windows=[];let error='';
    try {
      // Existing pages must work even when opened before installing/reloading Focus.
      const open=(await api.tabs.query({})).filter(tab=>/^https?:\/\//.test(tab.url||''));
      const attached=await Promise.allSettled(open.map(tab=>ensureNavigation(tab)));
      for(const chosen of input.selectedTabs.filter(tab=>tab.clientId===id)){
        const index=open.findIndex(tab=>tab.id===chosen.id),result=attached[index];
        if(index<0||result.status!=='fulfilled')throw Error('This page could not be prepared. Choose a normal website tab and try again.');
      }
      const selected=input.selectedTabs.filter(tab=>tab.clientId===id),byWindow=new Map();
      for(const chosen of selected){
        let tab;try{tab=await api.tabs.get(chosen.id);}catch{throw Error('A selected browser tab was closed. Choose another page.');}
        if(!allows(input.allowedResources,tab.url))throw Error('A selected page changed while starting. Check your choices and start again.');
        if(!byWindow.has(tab.windowId))byWindow.set(tab.windowId,tab);
      }
      if(!byWindow.size&&id===input.anchor){
        const tab=await api.tabs.create({url:controlURL(),active:true});work.created.push(tab.id);if(pending!==work){await api.tabs.remove(tab.id).catch(()=>{});throw Error('Preparation expired. Try again.');}
        await new Promise(resolve=>setTimeout(resolve,100));byWindow.set(tab.windowId,tab);
      }
      for(const tab of byWindow.values()){
        const previous=(await api.tabs.query({windowId:tab.windowId,active:true}))[0];
        if(previous)work.previous.push(previous.id);
        if(pending!==work||Date.now()-request.createdAt>20000)throw Error('Preparation expired. Try again.');
        const window=await api.windows.get(tab.windowId);
        await api.tabs.update(tab.id,{active:true});
        await api.windows.update(tab.windowId,{focused:true,...(window.state==='minimized'?{state:'normal'}:{})});
        const binding=await bind(tab);
        binding.selectedPages=open.filter(page=>page.windowId===tab.windowId && selected.some(choice=>choice.id===page.id))
          .map(page=>({id:page.id,url:page.url,wasPinned:!!page.pinned}));
        if(binding.selectedPages.length && (await api.tabs.query({windowId:tab.windowId})).length===1){
          const spare=await api.tabs.create({windowId:tab.windowId,url:controlURL(),active:false});
          if(pending!==work){await api.tabs.remove(spare.id);throw Error('Preparation expired. Try again.');}
          work.created.push(spare.id);binding.spare=spare.id;
        }
        windows.push(binding);
      }
      if(pending!==work||Date.now()-request.createdAt>20000)throw Error('Preparation expired. Try again.');
      const draft={id:input.id,source:'allowlist',stopped:false,endsAt:Date.now()+60000,allowedResources:input.allowedResources};
      await rules(draft);
      if(pending!==work){await rules(await current());throw Error('Preparation expired. Try again.');}
      if(!await rulesMatch(draft))throw Error('The browser did not install the selected-page rules.');
    }catch(failure){error=failure.message;try{await clearPending(work);}catch(cleanup){error+=' Cleanup: '+cleanup.message;}}
    await native('reportReady',{requestId:request.id,reply:{clientId:id,windows,error}});
  }

  async function receive(request) {
    if(!request)return;
    if(pending?.requestId===request.id&&request.completedAt&&request.error){await clearPending();return;}
    if(request.id===handled||request.completedAt||Date.now()-request.createdAt>22000)return;
    if(request.kind==='inventory'){handled=request.id;await inventory();}
    if(request.kind==='prepareAllowlist'){handled=request.id;await prepare(request);}
  }

  async function sync(session) {
    if(session?.source!=='allowlist'){deferredProbes.clear();await protectedTabs.sync(null,[]);}
    // Preparation can be interrupted by a service-worker restart before commit.
    if(!session&&!pending){if((await api.declarativeNetRequest.getDynamicRules()).length)await rules(null);return;}
    if(session?.source==='allowlist'&&session.id===pending?.sessionId){clearTimeout(pending.timeout);pending=null;await api.alarms.clear('allowlistPreparation');}
    if(session?.source!=='allowlist')return;
    const id=await clientId();
    const windows=session.browserWindows.filter(window=>window.clientId===id);
    if(!windows.length)return;
    if(Date.now()-lastCheck<3000)return;
    lastCheck=Date.now();
    try {
      await protectedTabs.sync(session,windows);
      if(!await rulesMatch(session)){
        await rules(session);
        if(!await rulesMatch(session))throw Error('Chrome could not restore the website rules.');
      }
      await Promise.all(session.browserWindows.filter(window=>window.clientId===id).map(async window=>{
        await withDeadline(api.windows.get(window.windowId),3000,'The browser window stopped responding.');
        let tab=(await api.tabs.query({windowId:window.windowId,active:true}))[0];
        if(tab&&!permitted(session,tab.url)){await focusAllowed(session,window.windowId);tab=(await api.tabs.query({windowId:window.windowId,active:true}))[0];}
        if(!tab||!permitted(session,tab.url))throw Error('The browser could not restore an allowed page.');
        if(/^https?:\/\//.test(tab.url)){
          const deferred=deferredProbes.get(window.windowId);
          if(deferred?.session===session.id && deferred.tab===tab.id && deferred.url===tab.url && Date.now()<deferred.until)return;
          try{await ensureNavigation(tab,false);deferredProbes.delete(window.windowId);}
          catch(error){
            if(error.message!==pageTimeout)throw error;
            // A renderer can be busy while Chrome still enforces the verified
            // URL rules and active-tab policy. Retry page assistance separately.
            deferredProbes.set(window.windowId,{session:session.id,tab:tab.id,url:tab.url,until:Date.now()+30000});
          }
        }
      }));
      const health=await native('allowlistHeartbeat',{id:session.id,clientId:id});
      if(!health.guardResponsive&&Date.now()-session.startedAt>10000)throw Error('The Windows guard stopped responding.');
    }catch(error){await native('cancelLecture',{id:session.id,reason:'restriction-failed',issue:String(error.message).slice(0,240)});console.warn(error.message);}
  }

  async function focusAllowed(session,windowId){
    const tabs=await api.tabs.query({windowId});
    const allowed=tabs.find(tab=>permitted(session,tab.url));
    if(allowed)await api.tabs.update(allowed.id,{active:true});
    else await api.tabs.create({windowId,url:controlURL(),active:true});
  }
  async function checkTab(tabId,url,created=false) {
    const session=await current();if(session?.source!=='allowlist')return false;
    const id=await clientId();if(!session.browserWindows.some(window=>window.clientId===id))return true;
    const tab=await api.tabs.get(tabId);
    if(ownPage(tab.url) && !tab.pendingUrl){
      await protectedTabs.restoreBlocked(session,tab);
      return true;
    }
    if(!permitted(session,url||tab.pendingUrl||tab.url)){
      if(created)await api.tabs.update(tabId,{url:controlURL()});
      else if(tab.active)await focusAllowed(session,tab.windowId);
    }
    return true;
  }
  async function windowFocused(windowId){
    const session=await current();if(session?.source!=='allowlist')return false;
    if(windowId<0)return true;
    const id=await clientId(),windows=session.browserWindows.filter(window=>window.clientId===id);
    if(windows.length&&!windows.some(window=>window.windowId===windowId)){
      const target=await api.windows.get(windows[0].windowId);
      await api.windows.update(target.id,{focused:true,...(target.state==='minimized'?{state:'normal'}:{})});
      return true;
    }
    const tabs=await api.tabs.query({windowId,active:true});if(tabs[0])await checkTab(tabs[0].id);
    return true;
  }
  async function removed(info){await protectedTabs.removed(await current(),info);}
  return {inventory,receive,sync,checkTab,clearPending,permitted,windowFocused,removed,restoreFocus};
}
