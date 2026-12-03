// Test transport only: never starts a Windows guard.
export function nativeFixtureSetup(){
    globalThis.nativeFixture={session:null,calls:[],failStart:false};
    chrome.runtime.sendNativeMessage=async(host,message)=>{
      const fixture=globalThis.nativeFixture;fixture.calls.push(message);
      if(message.command==='prepareLecture')return {ok:true,browserHandle:'1234',browserPid:123,browserStarted:'777'};
      if(message.command==='startLecture'){
        if(fixture.failStart)return {ok:false,error:'Test guard could not start.'};
        fixture.session={...message.session};return {ok:true,session:fixture.session};
      }
      const s=fixture.session;
      if(message.command==='lectureState'){s.playback=message.playback;return {ok:true,session:s};}
      if(message.command==='pauseLecture'){s.remainingMs=s.endsAt-Date.now();s.timerPausedAt=Date.now();return {ok:true,session:s};}
      if(message.command==='resumeLecture'){s.endsAt=Date.now()+s.remainingMs;s.timerPausedAt=null;return {ok:true,session:s};}
      if(message.command==='panelVisibility'||message.command==='showPanel'){s.panelVisible=message.command==='showPanel'?true:message.visible;s.panelReveal=Date.now();return {ok:true,session:s,active:true};}
      if(message.command==='requestExit'){
        if(s.level==='extreme')return {ok:false,error:'Extreme runs until the timer finishes.'};
        s.exitAt=s.exitAt||Date.now()+(s.level==='easy'?30000:300000);return {ok:true,session:s,exitAt:s.exitAt};
      }
      if(message.command==='cancelExit'){s.exitAt=null;return {ok:true,session:s,exitAt:null};}
      if(message.command==='finish'){
        if(s.endsAt>Date.now()&&s.level==='hard'&&message.confirmation!=='END')return {ok:false,error:'Type END to confirm the early exit.'};
        s.stopped=true;return {ok:true,session:s};
      }
      if(message.command==='cancelLecture'){if(s)s.stopped=true;return {ok:true};}
      return {ok:true,session:s,active:!!s&&!s.stopped&&(!!s.timerPausedAt||s.endsAt>Date.now()),guardResponsive:true,appSeconds:{}};
    };

}
