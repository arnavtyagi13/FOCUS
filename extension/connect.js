// Only the app opens this local page. Updating the helper never reloads study tabs.
const expected=new URL(location.href).searchParams.get('version');
if(expected&&expected!==chrome.runtime.getManifest().version){
  chrome.runtime.reload();
}else{
  try{
    const result=await chrome.runtime.sendMessage({type:'state'});
    if(!result.ok)throw Error(result.error);
    const tab=await chrome.tabs.getCurrent();if(tab)await chrome.tabs.remove(tab.id);
  }catch(error){document.getElementById('status').textContent='Return to Focus to finish connecting. '+error.message;}
}
