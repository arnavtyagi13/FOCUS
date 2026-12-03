if((await chrome.runtime.sendMessage({type:'state'})).session?.source==='allowlist')location.replace(chrome.runtime.getURL('allowed.html'));
import {lectureUrl} from './core.js';
const r=await chrome.runtime.sendMessage({type:'state'});
if(r.ok&&!r.session)document.getElementById('copy').textContent='Your session has ended. You can navigate to the website again.';
for(const [index,id] of (r.session?.lectures||[]).entries()){const a=document.createElement('a');a.href=r.session?.source==='lecture'&&r.session.lockedPageUrl?r.session.lockedPageUrl:lectureUrl(id);a.textContent=`Return to lecture ${index+1} ↗`;document.getElementById('links').append(a);}
