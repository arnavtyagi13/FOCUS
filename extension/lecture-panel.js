import {formatTime, remainingSeconds} from './lecture.js';
import {PANEL_CSS} from './lecture-panel-style.js';

const paths={play:'<path d="m9 5 11 7-11 7Z" fill="currentColor" stroke="none"/>',clock:'<circle cx="12" cy="12" r="9"/><path d="M12 6v6l4 3"/>',leaf:'<path d="M20 3C9 3 3 7 4 14s12 8 16-11ZM3 21 15 9"/>',shield:'<path d="m12 3 8 3v6c0 5-8 9-8 9s-8-4-8-9V6Z"/>',lock:'<rect x="5" y="10" width="14" height="11" rx="2"/><path d="M8 10V7a4 4 0 0 1 8 0v3m-4 5v2"/>',eye:'<path d="m3 3 18 18M10 5h2c6 0 10 7 10 7a22 22 0 0 1-4 4M6 6a24 24 0 0 0-4 6s4 7 10 7a14 14 0 0 0 5-1M10 10a3 3 0 0 0 4 4"/>',arrow:'<path d="M4 12h16m-6-6 6 6-6 6"/>',check:'<circle cx="12" cy="12" r="9"/><path d="m7 12 3 3 7-7"/>'};
const icon=name=>`<svg viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="1.6" stroke-linecap="round" stroke-linejoin="round" aria-hidden="true">${paths[name]}</svg>`;


/** Session choices and panel visibility are ephemeral, never saved preferences. */
export class LecturePanel {
  constructor({onStart,onExit,onCancelExit=async()=>null,onPause=async()=>null,onHide=async()=>{},onEmergency=async()=>{}}) {
    this.onStart=onStart;this.onExit=onExit;this.onCancelExit=onCancelExit;this.session=null;this.expanded=false;
    this.onPause=onPause;this.onHide=onHide;this.onEmergency=onEmergency;this.emergencyRemaining=2;
    this.host=document.createElement('div');this.host.id='focus-lecture-panel';
    this.root=this.host.attachShadow({mode:'open'});
    this.root.innerHTML=`<style>${PANEL_CSS}</style>
      <button class="chip" id="chip" aria-label="Open lecture focus" aria-expanded="false" aria-controls="card"><span class="handle-label" id="chipText">Focus on this lecture</span></button>
      <section class="card" id="card" aria-label="Lecture focus" hidden>
        <div class="top"><div class="brand"><span class="brand-mark" aria-hidden="true">∞</span>Focus</div><button class="close" id="close" aria-label="Collapse to edge handle">−</button></div>
        <div id="setup"><h2>Ready to focus?</h2><p class="sub">Choose your time and intensity.</p>
          <div class="lecture"><div class="lecture-icon">${icon('play')}</div><div class="lecture-copy"><div class="detected">${icon('check')} Lecture selected</div><div class="title" id="title"></div><div class="source" id="source">Current tab</div></div></div>
          <div class="label">${icon('clock')} Focus duration</div>
          <div class="presets" role="group" aria-label="Focus duration">${[30,60,90,120].map(n=>`<button class="preset" data-minutes="${n}" aria-pressed="${n===60}">${n}m</button>`).join('')}<button class="preset" id="custom" aria-pressed="false">Custom</button></div>
          <label class="custom" id="customField" hidden><input id="minutes" type="number" min="1" max="480" step="1" value="60" aria-label="Duration in minutes">minutes · up to 8 hours</label>
          <div class="label">${icon('shield')} Intensity</div><div class="levels" role="radiogroup" aria-label="Session intensity">
            ${[['easy','leaf','Easy','Gentle commitment'],['hard','shield','Hard','Strong commitment'],['extreme','lock','Extreme','Maximum commitment']].map(([value,glyph,name,desc])=>`<label class="level"><input type="radio" name="level" value="${value}" ${value==='hard'?'checked':''}><span>${icon(glyph)}<b>${name}</b><small>${desc}</small></span></label>`).join('')}
          </div><p class="hint policy" id="policy"></p>
          <button class="start" id="start">${icon('play')}<span>Start focus</span><span class="arrow">${icon('arrow')}</span></button>
          <p class="hint">This lecture goes fullscreen. Access to other apps and pages is restricted; save your work first.</p>
        </div>
        <div id="active" hidden><div class="timer-label">TIME REMAINING</div><div class="big-time" id="clock" role="timer"></div><div class="state" id="playback"></div>
          <div class="progress-row"><progress class="progress" id="progress" max="100" value="100" aria-label="Session time remaining"></progress></div>
          <div class="session-meta"><span class="mode">${icon('shield')}<span id="activeLevel"></span></span><span class="session-length">${icon('clock')}<span id="sessionLength"></span></span></div>
          <p class="health" id="health" role="status">Checking restrictions…</p><button class="hide" id="pauseTimer">Pause focus timer</button>
          <button class="hide" id="hide" style="margin-top:10px">${icon('eye')}Hide completely · Ctrl + Shift + F</button>
          <input class="confirm" id="confirmation" placeholder="Type END" aria-label="Type END to confirm early exit" hidden><button class="exit" id="exit"></button><button class="hide" id="cancelExit" hidden>Cancel exit request</button>
          <p class="hint" id="activeHint">The timer continues through pauses and buffering.</p>
        </div>
        <p class="error" id="error" role="status" aria-live="polite" hidden></p>
        <details class="recovery"><summary>Emergency override &amp; safety</summary><p class="hint" id="budget"></p><button class="exit" id="emergencyHold">Hold 8s for voluntary emergency exit</button><p class="hint">Independent safety recovery: hold Ctrl + Alt + Shift + F12 for 8 seconds. Crash recovery and this safety route are never limited by the daily counter.</p></details>
      </section>`;
    this.$=id=>this.root.getElementById(id);
    this.$('chip').onclick=()=>this.open();this.$('close').onclick=()=>this.collapse();
    this.$('hide').onclick=event=>{if(event.isTrusted)this.perform(()=>this.onHide());};
    this.$('pauseTimer').onclick=event=>{if(event.isTrusted)this.perform(async()=>this.update(await this.onPause()));};
    let hold=null,ticker=null;
    const cancelHold=()=>{clearTimeout(hold);clearInterval(ticker);hold=null;ticker=null;this.$('emergencyHold').textContent='Hold 8s for voluntary emergency exit';};
    this.$('emergencyHold').onpointerdown=event=>{if(!event.isTrusted||event.button!==0||this.emergencyRemaining<=0)return;event.target.setPointerCapture(event.pointerId);const end=Date.now()+8000;ticker=setInterval(()=>{this.$('emergencyHold').textContent=`Keep holding · ${Math.max(0,Math.ceil((end-Date.now())/1000))}s`;},100);hold=setTimeout(()=>{cancelHold();this.perform(()=>this.onEmergency());},8000);};
    this.$('emergencyHold').onpointerup=cancelHold;this.$('emergencyHold').onpointercancel=cancelHold;this.$('emergencyHold').onlostpointercapture=cancelHold;this.cancelHold=cancelHold;
    for(const button of this.root.querySelectorAll('[data-minutes]'))button.onclick=()=>{this.$('minutes').value=button.dataset.minutes;this.selectDuration(false);};
    this.$('custom').onclick=()=>{this.selectDuration(true);this.$('minutes').focus();};
    this.$('minutes').oninput=()=>this.selectDuration(true);
    for(const input of this.root.querySelectorAll('[name=level]'))input.onchange=()=>this.updatePolicy();
    this.root.addEventListener('keydown',event=>{if(event.key==='Escape'){event.stopPropagation();this.collapse();this.$('chip').focus();}});
    this.$('start').onclick=event=>{if(!event.isTrusted)return;this.perform(async()=>{
      const session=await this.onStart({minutes:this.$('minutes').value,level:this.root.querySelector('input[name=level]:checked').value});
      this.update(session);this.collapse();
    });};
    this.$('exit').onclick=event=>{if(event.isTrusted)this.perform(async()=>this.update(await this.onExit(this.$('confirmation').value)));};
    this.$('cancelExit').onclick=event=>{if(event.isTrusted)this.perform(async()=>{this.update(await this.onCancelExit());this.$('confirmation').value='';});};
    this.updatePolicy();
  }
  selectDuration(custom){
    this.$('customField').hidden=!custom;this.$('custom').setAttribute('aria-pressed',String(custom));
    for(const button of this.root.querySelectorAll('[data-minutes]'))button.setAttribute('aria-pressed',String(!custom&&button.dataset.minutes===this.$('minutes').value));
  }
  updatePolicy(){this.$('policy').textContent=({easy:'Leaving early: wait 30 seconds, then confirm.',hard:'Leaving early: wait 5 minutes, then type END.',extreme:'Committed until the timer ends. Emergency recovery stays available.'})[this.root.querySelector('input[name=level]:checked').value];}
  mount(parent=document.documentElement){if(this.host.parentElement!==parent)parent.append(this.host);}
  setTitle(title,platform='Player'){this.$('source').textContent=`${platform} · Current tab`;this.$('title').textContent=title||'The lecture open in this tab';this.$('title').title=this.$('title').textContent;}
  open(){
    if(!this.session){this.$('minutes').value='60';this.root.querySelector('input[value=hard]').checked=true;this.selectDuration(false);this.updatePolicy();}
    this.expanded=true;this.$('card').hidden=false;this.$('chip').hidden=true;this.$('chip').setAttribute('aria-expanded','true');this.$('close').focus({preventScroll:true});
  }
  collapse(){this.expanded=false;this.$('card').hidden=true;this.$('chip').hidden=false;this.$('chip').setAttribute('aria-expanded','false');}
  error(message){this.$('error').textContent=message;this.$('error').hidden=!message;if(message&&!this.expanded)this.open();}
  async perform(action){if(this.busy)return;this.busy=true;this.error('');for(const button of [this.$('start'),this.$('exit'),this.$('cancelExit'),this.$('pauseTimer'),this.$('hide'),this.$('emergencyHold')])button.disabled=true;try{await action();}catch(error){this.error(error.message);}finally{this.busy=false;this.$('start').disabled=false;this.update(this.session);}}
  update(session){
    const ended=!!this.session&&!session;this.session=session;this.$('pauseTimer').disabled=this.busy||!session;this.$('hide').disabled=this.busy||!session;this.setEmergencyRemaining(this.emergencyRemaining);
    this.$('setup').hidden=!!session;this.$('active').hidden=!session;
    if(!session){this.$('chipText').textContent=ended?'Session complete · focus again':'Focus on this lecture';this.$('chip').setAttribute('aria-label',this.$('chipText').textContent);this.$('confirmation').value='';if(ended)this.collapse();return;}
    const seconds=remainingSeconds(session),time=formatTime(seconds);
    this.$('chipText').textContent=`${time} remaining · ${session.playback||'paused'}`;this.$('chip').setAttribute('aria-label',`Open focus timer · ${time} remaining`);
    this.$('clock').textContent=time;this.$('health').textContent=this.health&&Date.now()-this.health.checkedAt<10000?(this.health.ok?'Restrictions checked':'Restriction check failed'):'Checking restrictions…';this.$('health').dataset.ok=String(!!this.health?.ok&&Date.now()-this.health.checkedAt<10000);this.$('clock').setAttribute('aria-label',`${session.timerPausedAt?'Focus timer paused':'Time remaining'}: ${time}`);this.$('activeLevel').textContent=`${session.level[0].toUpperCase()+session.level.slice(1)} mode`;
    const duration=Math.max(1,session.durationMs||session.endsAt-session.startedAt),percent=Math.max(0,Math.min(100,Math.ceil(seconds*1000/duration*100)));
    this.$('sessionLength').textContent=`${Math.round(duration/60000)} min session`;this.$('progress').value=percent;
    this.$('playback').textContent=({playing:'● Lecture playing',paused:'Ⅱ Lecture paused',buffering:'◌ Buffering',ended:'✓ Lecture ended'})[session.playback]||'Ⅱ Lecture paused';this.$('playback').dataset.state=session.playback||'paused';
    this.$('pauseTimer').textContent=session.timerPausedAt?'Resume focus timer':'Pause focus timer';this.$('active').querySelector('.timer-label').textContent=session.timerPausedAt?'FOCUS TIMER PAUSED':'TIME REMAINING';
    const ready=session.exitAt&&Date.now()>=session.exitAt;
    this.$('cancelExit').hidden=!session.exitAt;this.$('cancelExit').disabled=!!this.busy;
    if(!session.exitAt)this.$('confirmation').value='';
    this.$('confirmation').hidden=!(session.level==='hard'&&ready);this.$('exit').hidden=session.level==='extreme';this.$('activeHint').textContent=session.timerPausedAt?'Focus timer paused. Restrictions remain active; playback is tracked separately.':'Playback pauses never stop this countdown. Only Pause focus timer freezes it.';
    this.$('exit').disabled=!!this.busy||(!!session.exitAt&&!ready);this.$('exit').textContent=ready?'Confirm end session':session.exitAt?`Exit available in ${formatTime((session.exitAt-Date.now())/1000)}`:'End session early';
  }
  setHealth(health){this.health=health;this.update(this.session);}
  hide(){this.cancelHold?.();this.host.hidden=true;}
  show(){this.host.hidden=false;}
  setEmergencyRemaining(value){if(Number.isInteger(value))this.emergencyRemaining=value;this.$('budget').textContent=`${this.emergencyRemaining} of 2 voluntary emergency exits remaining today. Normal mode exits are separate.`;this.$('emergencyHold').disabled=!!this.busy||!this.session||this.emergencyRemaining<=0;}
  finished(reason){this.update(null);this.$('chipText').textContent=reason==='restriction-failed'?'Session ended · restriction check failed':reason==='guard-unresponsive'?'Guard unresponsive · safety recovery available':reason==='helper-unavailable'?'Connection lost · safety recovery available':reason==='timer'?'Session complete · focus again':reason==='emergency'||reason==='recovery'?'Unlocked · recovery used':reason==='browser-connection-lost'?'Unlocked · connection lost':reason==='guard-error'||reason==='guard-lost'?'Unlocked · protection stopped':'Session ended · focus again';this.$('chip').setAttribute('aria-label',this.$('chipText').textContent);}
}
