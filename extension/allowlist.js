import {videoId} from './web-address.js';

export function resource(kind,value) {
  const text=String(value||'').trim();
  const url=new URL(text.includes('://')?text:`https://${text}`);
  if(!['http:','https:'].includes(url.protocol)||url.username||url.password)throw Error('Use a normal website or page address.');
  if(kind==='site') {
    if(url.pathname!=='/'||url.search||url.hash||url.port)throw Error('For a whole website, enter only its domain, such as pw.live.');
    return {kind:'site',value:url.hostname.toLowerCase().replace(/^www\./,'')};
  }
  if(kind!=='url')throw Error('Choose Website or Specific page.');
  const video=videoId(url.href);
  if(video)return {kind:'url',value:`https://www.youtube.com/watch?v=${video}`};
  url.hash='';
  return {kind:'url',value:url.href};
}

export function allows(resources,address) {
  let url;try{url=new URL(address);}catch{return false;}
  if(!['http:','https:'].includes(url.protocol)||url.username||url.password)return false;
  return resources.some(input=>{const item=resource(input.kind,input.value);return item.kind==='site'
    ? url.hostname===item.value||url.hostname.endsWith(`.${item.value}`)
    : resource('url',url.href).value===item.value;});
}

const escape=value=>value.replace(/[.*+?^${}()|[\]\\]/g,'\\$&');
export function allowlistRules(session,blockedPage) {
  let id=1;
  const rules=[{id:id++,priority:1,action:{type:'redirect',redirect:{url:blockedPage}},condition:{regexFilter:'^https?://',resourceTypes:['main_frame']}}];
  for(const input of session.allowedResources) {
    const item=resource(input.kind,input.value),video=item.kind==='url'&&videoId(item.value);
    const condition=item.kind==='site'?{requestDomains:[item.value],resourceTypes:['main_frame']}:
      {regexFilter:video?`^https?://(www\\.|m\\.|music\\.)?youtube\\.com/watch\\?([^#]*&)?v=${video}(&|#|$)`:`^${escape(item.value)}(#|$)`,isUrlFilterCaseSensitive:true,resourceTypes:['main_frame']};
    rules.push({id:id++,priority:10,action:{type:'allow'},condition});
    if(video)rules.push({id:id++,priority:11,action:{type:'redirect',redirect:{url:item.value}},condition:{regexFilter:`^https?://youtu\\.be/${video}([?#]|$)`,isUrlFilterCaseSensitive:true,resourceTypes:['main_frame']}});
  }
  return rules;
}
