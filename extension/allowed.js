async function refresh(){
  const result=await chrome.runtime.sendMessage({type:'state'}),session=result.session;
  const list=document.getElementById('links');list.replaceChildren();
  if(session?.source!=='allowlist'){document.getElementById('message').textContent='No focus session is active. Open Focus to choose your apps and pages.';return;}
  for(const item of session.allowedResources){const link=document.createElement('a');link.href=item.kind==='site'?'https://'+item.value:item.value;link.textContent=item.value;list.append(link);}
}
chrome.runtime.onMessage.addListener((message,_sender,reply)=>{
  if(message.type==='focusWindowTitle'){
    const marker=`[Focus:${message.token}]`;
    if(message.restore!==null){if(document.title.startsWith(marker))document.title=message.restore;reply(null);}
    else {const original=document.title;document.title=marker+' '+original;reply(original);}
  }
  if(message.type==='sessionChanged')refresh();
});
refresh().catch(error=>{document.getElementById('message').textContent=error.message;});
