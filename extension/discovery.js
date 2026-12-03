import {withDeadline} from './async-limit.js';
import {platformFor,probePlayer,pageIdentity,selectPlayer} from './platforms.js';

export function createDiscovery({api,native,clientId,start,current}){
  let handled=null;
  async function detect(){
    const tabs=await api.tabs.query({});
    const ordered=tabs.filter(tab=>platformFor(tab.url)).sort((a,b)=>(b.lastAccessed||0)-(a.lastAccessed||0)||Number(b.active)-Number(a.active)).slice(0,6);
    for(const tab of ordered){
      try{
        const frames=await withDeadline(api.scripting.executeScript({target:{tabId:tab.id,allFrames:true},func:probePlayer}),2000,'The player did not respond.');
        const video=selectPlayer(frames,platformFor(tab.url));
        if(!video)continue;
        const platform=platformFor(tab.url);
        return {tabId:tab.id,windowId:tab.windowId,url:tab.url,title:tab.title||video.result.title,platform:platform.id,platformLabel:platform.label,
          frameId:video.frameId,frameUrl:video.result.frameUrl,activityAt:tab.lastAccessed||Date.now(),identity:pageIdentity(tab.url),browser:navigator.userAgent.includes('Edg/')?'edge':'chrome'};
      }catch{/* Inaccessible/private frames are unsupported, never guessed. */}
    }
    return null;
  }
  async function receive(request){
    if(!request||request.id===handled||request.completedAt||Date.now()-request.createdAt>20000)return;
    const id=await clientId();if(request.kind==='start'&&request.clientId!==id)return;handled=request.id;
    if(request.kind==='connect'){
      const browser=navigator.userAgent.includes('Edg/')?'edge':'chrome';
      if(request.browser===browser)await native('completeRequest',{requestId:request.id,error:''});
      return;
    }
    if(request.kind==='detect'){
      await native('reportCandidate',{requestId:request.id,clientId:id,candidate:await detect()});return;
    }
    if(request.kind==='start'){
      let error='';try{
        const tab=await api.tabs.get(request.candidate.tabId);
        if(pageIdentity(tab.url)!==request.candidate.identity)throw new Error('The lecture changed. Return to Focus to detect it again.');
        await api.tabs.update(tab.id,{active:true});await api.windows.update(tab.windowId,{focused:true});
        await start(request.input,{tab:{id:tab.id},url:tab.url,frameId:0,fromDesktop:true,expiresAt:request.createdAt+15000});
      }catch(failure){error=failure.message;}
      await native('completeRequest',{requestId:request.id,error});
    }
  }
  return {receive,detect};
}
