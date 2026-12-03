// No player resizing, DOM replacement, polling, or media changes on allowed pages.
(async()=>{
  const version=chrome.runtime.getManifest().version;
  if(globalThis.focusNavigationVersion===version&&globalThis.focusNavigationReady)return await globalThis.focusNavigationReady;
  const ready=(async()=>{
  const {allows}=await import(chrome.runtime.getURL('allowlist.js'));
  let session=null,allowed=true,received=false;
  function active(){
    if(!session)return false;
    try{chrome.runtime.getManifest();return true;}catch{session=null;return false;}
  }
  function apply(next,permitted=true){
    session=next?.source==='allowlist'?next:null;allowed=permitted;
    if(session&&!allowed)for(const media of document.querySelectorAll('video,audio'))media.pause();
  }
  chrome.runtime.onMessage.addListener((message,_sender,reply)=>{
    if(message.type==='focusNavigationReady')reply(true);
    if(message.type==='allowlistChanged'){received=true;apply(message.session,message.allowed);}
  });
  document.addEventListener('play',event=>{if(!allowed&&active()&&event.target instanceof HTMLMediaElement)event.target.pause();},true);
  document.addEventListener('click',event=>{
    if(!active())return;
    const link=event.composedPath().find(node=>node instanceof HTMLAnchorElement);
    if(!link||link.hasAttribute('download')||!/^https?:\/\//.test(link.href))return;
    const target=new URL(link.href),here=new URL(location.href);
    if(target.origin===here.origin&&target.pathname===here.pathname&&target.search===here.search&&target.hash)return;
    if(!allows(session.allowedResources,link.href)){event.preventDefault();event.stopImmediatePropagation();}
  },true);
  document.addEventListener('submit',event=>{
    if(active()&&event.target instanceof HTMLFormElement&&!allows(session.allowedResources,event.target.action)){event.preventDefault();event.stopImmediatePropagation();}
  },true);
  // Do not wait for the worker: it may be waiting for this script during Start.
  chrome.runtime.sendMessage({type:'allowlistState'}).then(state=>{if(state.ok&&!received)apply(state.session,state.allowed);}).catch(error=>console.warn('Focus state:',error.message));
  return true;
  })();
  globalThis.focusNavigationReady=ready;
  globalThis.focusNavigationVersion=version;
  try{return await ready;}catch(error){delete globalThis.focusNavigationReady;console.warn('Focus navigation guard:',error.message);return false;}
})();
