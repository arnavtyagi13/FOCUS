// A tiny loader keeps page orchestration separate from the floating panel and policy.
void (async () => {
  if(globalThis.__focusPlayerInstalled)return;globalThis.__focusPlayerInstalled=true;
  const [{LecturePanel},{playbackState},{videoId,lectureUrl},{platformFor,matchesLecture}] = await Promise.all([
    import(chrome.runtime.getURL('lecture-panel.js')),
    import(chrome.runtime.getURL('lecture.js')),
    import(chrome.runtime.getURL('core.js')),
    import(chrome.runtime.getURL('platforms.js')),
  ]);
  if(!document.documentElement)await new Promise(resolve=>document.addEventListener('DOMContentLoaded',resolve,{once:true}));
  const send=async(type,extra={})=>{const result=await chrome.runtime.sendMessage({type,...extra});if(!result?.ok)throw new Error(result?.error||'Focus could not connect.');return result;};
  const style=document.createElement('style');
  style.textContent=`
    ytd-watch-flexy #secondary,ytd-reel-shelf-renderer,ytd-rich-shelf-renderer[is-shorts],.ytp-endscreen-content,.ytp-ce-element{display:none!important}
    html.focus-lecture-active ytd-masthead,html.focus-lecture-active #masthead-container,html.focus-lecture-active ytd-watch-metadata,html.focus-lecture-active #below,html.focus-lecture-active #comments,html.focus-lecture-active #chat{visibility:hidden!important;pointer-events:none!important}
    html.focus-lecture-active body{overflow:hidden!important;background:#000!important}
    html.focus-lecture-active [data-focus-player-ancestor]{transform:none!important;translate:none!important;rotate:none!important;scale:none!important;filter:none!important;perspective:none!important;contain:none!important;container-type:normal!important;content-visibility:visible!important;will-change:auto!important;overflow:visible!important;clip:auto!important;clip-path:none!important;isolation:auto!important;position:static!important;z-index:auto!important}
    html.focus-lecture-active [data-focus-video-container]{position:absolute!important;inset:0!important;width:100%!important;height:100%!important;transform:none!important;contain:none!important;overflow:visible!important;padding:0!important;margin:0!important}
    html.focus-lecture-active #movie_player{position:fixed!important;inset:0!important;width:100vw!important;height:100vh!important;z-index:2147483000!important;background:#000!important;margin:0!important;max-width:none!important;max-height:none!important}
    html.focus-lecture-active #movie_player video{width:100%!important;height:100%!important;left:0!important;top:0!important;transform:none!important;translate:none!important;margin:0!important;object-fit:contain!important}
    html.focus-lecture-active [data-focus-lecture-surface],html.focus-lecture-active iframe[data-focus-frame]{position:fixed!important;inset:0!important;width:100vw!important;height:100vh!important;max-width:none!important;max-height:none!important;z-index:2147483000!important;background:#000!important;margin:0!important;border:0!important}
    html.focus-lecture-active [data-focus-lecture-surface] video{width:100%!important;height:100%!important;transform:none!important;translate:none!important;left:0!important;top:0!important;margin:0!important;object-fit:contain!important}
  `;
  let session=null,owns=false,plays=false,inTab=false,interval=null,video=null,mediaEvents=null,waiting=false,lastHeartbeat=0,refreshing=false,lastReveal=0,lastHealthAt=0,checkingHealth=false;
  const top=window.top===window;
  const panel=top?new LecturePanel({
    onStart:async input=>{
      if(!document.querySelector('video,iframe'))throw new Error('Wait for the lecture player to load, then start.');
      const result=await send('startLecture',{input});session=result.session;owns=true;inTab=true;plays=(session.lockedFrameId||0)===0;apply();await heartbeat();return session;
    },
    onExit:async confirmation=>{
      const result=await send('lectureExit',{confirmation});session=result.session;owns=!!session;apply();return session;
    },
    onCancelExit:async()=>{const result=await send('lectureCancelExit');session=result.session;apply();return session;},
    onPause:async()=>{const result=await send(session.timerPausedAt?'lectureResume':'lecturePause');session=result.session;apply();return session;},
    onHide:async()=>{const result=await send('lectureVisibility',{visible:false});session=result.session;apply();},
    onEmergency:async()=>{await send('lectureEmergency');await refresh();},
  }):null;
  panel?.mount();
  function state(){return waiting&&video&&!video.paused&&!video.ended?'buffering':playbackState(video);}
  function bindVideo(){
    const next=document.querySelector('#movie_player video')||document.querySelector('video');
    if(next===video)return;
    mediaEvents?.abort();mediaEvents=new AbortController();video=next;waiting=false;
    if(!video)return;
    for(const event of ['playing','pause','ended','waiting','stalled','seeking','seeked','canplay'])video.addEventListener(event,()=>{
      waiting=['waiting','stalled','seeking'].includes(event);
      if(session?.source==='lecture'&&plays){session.playback=state();panel?.update(session);heartbeat().catch(()=>{});}
    },{signal:mediaEvents.signal});
  }
  async function heartbeat(){
    if(!session||!plays||session.source!=='lecture')return;
    lastHeartbeat=Date.now();
    const result=await send('lecturePlayback',{playback:state()});session=result.session;panel?.setEmergencyRemaining(result.emergencyRemaining);panel?.update(session);
  }
  async function checkHealth(){
    if(!session||!owns||checkingHealth)return;
    checkingHealth=true;lastHealthAt=Date.now();
    try {const result=await send('lectureHealth');panel?.setHealth(result.health);if(!result.health.ok){await refresh();panel?.error(result.health.error||'The focus session ended because restriction checks failed.');}}
    catch(error){panel?.setHealth({ok:false,checkedAt:Date.now(),error:error.message});}
    finally{checkingHealth=false;}
  }
  function cleanup(){document.documentElement.classList.remove('focus-lecture-active');document.querySelectorAll('[data-focus-lecture-surface],[data-focus-frame],[data-focus-player-ancestor],[data-focus-video-container]').forEach(node=>{node.removeAttribute('data-focus-lecture-surface');node.removeAttribute('data-focus-frame');node.removeAttribute('data-focus-player-ancestor');node.removeAttribute('data-focus-video-container');});style.remove();clearInterval(interval);interval=null;}
  function exposeSurface(surface){
    // Keep the real player in its original DOM. Neutralise ancestor clipping instead
    // of moving media nodes, which can break player controls or protected playback.
    for(let parent=surface.parentElement;parent;parent=parent.parentElement)parent.setAttribute('data-focus-player-ancestor','');
  }
  function announceFrame(){if(session&&plays&&!top)parent.postMessage({focusFrame:session.id},'*');}
  function apply(){
    if(session?.source==='allowlist'){cleanup();panel?.hide();return;}
    panel?.mount(document.fullscreenElement||document.documentElement);
    bindVideo();panel?.setTitle(session?.lectureTitle||document.querySelector('h1.ytd-watch-metadata')?.textContent?.trim()||document.title.replace(/ - YouTube$/,''),session?.platformLabel||platformFor(location.href)?.label||'Player');
    if(!session){cleanup();panel?.update(null);if(platformFor(location.href))panel?.show();else panel?.hide();return;}
    if(session.source==='lecture'&&!inTab){cleanup();panel?.hide();return;}
    if(!style.isConnected)(document.head||document.documentElement).append(style);
    if(session.source!=='lecture'){panel?.hide();return;}
    document.documentElement.classList.add('focus-lecture-active');
    if(plays&&video){const surface=document.querySelector('#movie_player')||video.closest('.shaka-video-container,.video-js,.plyr,.jwplayer,[data-player-container]')||video.parentElement;surface.setAttribute('data-focus-lecture-surface','');exposeSurface(surface);for(let container=video.parentElement;container&&container!==surface;container=container.parentElement)container.setAttribute('data-focus-video-container','');}
    announceFrame();panel?.update({...session,playback:plays?state():session.playback});
    if(session.panelVisible===false)panel?.hide();else{const hidden=panel?.host.hidden;panel?.show();if(hidden||Number(session.panelReveal||0)>lastReveal)panel?.open();}lastReveal=Number(session.panelReveal||0);
    if(!interval)interval=setInterval(()=>{
      bindVideo();announceFrame();if(owns&&Date.now()-lastHealthAt>=5000)checkHealth();if(session){if(plays)session.playback=state();panel?.update(session);}
      if(session&&!session.timerPausedAt&&Date.now()>=session.endsAt){refresh();return;}
      if(Date.now()-lastHeartbeat>=5000){if(plays)heartbeat().catch(()=>refresh());else{lastHeartbeat=Date.now();refresh();}}
    },1000);
    if(owns&&Date.now()-lastHealthAt>=5000)checkHealth();
  }
  async function refresh(){
    if(refreshing)return;refreshing=true;
    try{
      const result=await send('contentState');const ended=!!session&&!result.session,started=!session&&!!result.session;session=result.session;if(started)panel?.collapse();owns=result.ownsLecture;plays=result.playsLecture;inTab=result.inLectureTab;panel?.setEmergencyRemaining(result.emergencyRemaining);
      if(result.blocked&&session?.lectureLock&&owns){video?.pause();location.replace(session.lockedPageUrl||lectureUrl(session.lectures[0]));return;}
      if(result.blocked&&!session?.lectureLock){video?.pause();location.replace(chrome.runtime.getURL('blocked.html'));return;}
      apply();
      if(ended)panel?.finished(result.endedReason);
    }catch(error){session=null;owns=false;plays=false;cleanup();panel?.update(null);panel?.show();panel?.error("Connection lost. Restrictions may be releasing; use the safety chord if needed. "+error.message);}
    finally{refreshing=false;}
  }
  chrome.runtime.onMessage.addListener(message=>{if(message.type==='sessionChanged')refresh();if(message.type==='toggleLecturePanel'){panel?.show();panel?.open();}});
  window.addEventListener('message',event=>{if(!session||!inTab||event.data?.focusFrame!==session.id)return;const frame=[...document.querySelectorAll('iframe')].find(node=>node.contentWindow===event.source);if(frame){frame.setAttribute('data-focus-frame','');exposeSurface(frame);if(!top)parent.postMessage({focusFrame:session.id},'*');}});
  document.addEventListener('yt-navigate-finish',refresh);
  document.addEventListener('fullscreenchange',()=>{panel?.mount(document.fullscreenElement||document.documentElement);});
  document.addEventListener('yt-navigate-start',()=>{if(session?.source==='lecture'&&owns)video?.pause();});
  document.addEventListener('contextmenu',event=>{if(session?.lectureLock&&owns)event.preventDefault();},true);
  document.addEventListener('click',event=>{
    if(!session?.lectureLock||!owns)return;
    const anchor=event.composedPath().find(node=>node instanceof HTMLAnchorElement);
    if(anchor&&!matchesLecture(anchor.href,session)){event.preventDefault();event.stopPropagation();}
  },true);
  document.addEventListener('keydown',event=>{
    if(event.ctrlKey&&event.shiftKey&&event.key.toLowerCase()==='f'){event.preventDefault();if(session&&owns)send('lectureVisibility',{visible:true}).then(()=>refresh()).catch(()=>{});else if(!session&&panel){panel.show();panel.open();}return;}
    if(!session?.lectureLock||!inTab)return;
    if(event.key==='Tab'&&!event.ctrlKey&&!event.altKey&&!event.metaKey){
      const selector='button,a[href],input,select,textarea,[tabindex]:not([tabindex="-1"])';
      const surface=document.querySelector('[data-focus-lecture-surface]');
      const controls=[...(surface?.querySelectorAll(selector)||[]),...(panel?.root.querySelectorAll(selector)||[])]
        .filter(element=>!element.disabled&&element.getClientRects().length&&getComputedStyle(element).visibility!=='hidden');
      if(controls.length){const focused=panel?.root.activeElement||document.activeElement;const index=controls.indexOf(focused);controls[(index+(event.shiftKey?-1:1)+controls.length)%controls.length].focus();event.preventDefault();}
      return;
    }
    if(event.ctrlKey||event.altKey||event.metaKey||event.key==='Escape'||/^F\d+$/.test(event.key)||event.key.toLowerCase()==='f')event.preventDefault();
  },true);
  document.addEventListener('visibilitychange',()=>{if(session?.source==='lecture')heartbeat().catch(()=>{});});
  await refresh();
})().catch(()=>{});
