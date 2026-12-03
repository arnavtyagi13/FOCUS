// The browser can report a closed tab but cannot veto every way of closing it.
// Keep the enclosing window alive and restore selected pages within that window.
export function selectedTabs(api) {
  const store=api.storage?.session;
  let state;
  const save=()=>store?.set({protectedStudyTabs:state});
  async function load(){
    if(state===undefined)state=(await store?.get('protectedStudyTabs'))?.protectedStudyTabs??null;
  }
  async function clear(){
    for(const entry of state.entries){
      let tabs;
      try{tabs=await api.tabs.query({windowId:entry.windowId});}
      catch(error){if(!/No window with id/i.test(error.message))throw error;continue;}
      for(const page of entry.pages){
        if(!page.wasPinned && tabs.some(tab=>tab.id===page.id&&tab.pinned))
          await api.tabs.update(page.id,{pinned:false});
      }
      const spare=tabs.find(tab=>tab.id===entry.spare);
      if(spare?.url===api.runtime.getURL('allowed.html') && tabs.length>1)await api.tabs.remove(spare.id);
    }
    await store?.remove('protectedStudyTabs');state=null;
  }
  async function reconcile(entry){
    const tabs=await api.tabs.query({windowId:entry.windowId});
    for(const page of entry.pages){
      const tab=tabs.find(item=>item.id===page.id);
      if(!tab){
        const restored=await api.tabs.create({windowId:entry.windowId,url:page.url,active:true,pinned:true});
        page.id=restored.id;await save();
      }else if(!tab.pinned)await api.tabs.update(page.id,{pinned:true});
    }
    if(tabs.length===1 && entry.pages.some(page=>page.id===tabs[0].id)){
      const spare=await api.tabs.create({windowId:entry.windowId,url:api.runtime.getURL('allowed.html'),active:false});
      entry.spare=spare.id;await save();
    }
  }
  async function sync(session,windows){
    await load();
    if(state&&state.id!==session?.id)await clear();
    if(!session)return;
    if(!state){
      const entries=windows.filter(w=>w.selectedPages?.length).map(w=>({windowId:w.windowId,spare:w.spare,pages:w.selectedPages.map(page=>({...page}))}));
      if(!entries.length)return;
      state={id:session.id,entries};await save();
    }
    for(const entry of state.entries)await reconcile(entry);
  }
  async function removed(session,info){
    await load();
    if(!state||state.id!==session?.id||!info||info.isWindowClosing)return;
    const entry=state.entries.find(item=>item.windowId===info.windowId);
    if(entry)await reconcile(entry);
  }
  async function restoreBlocked(session,tab){
    await load();
    if(state?.id!==session.id)return;
    const entry=state.entries.find(item=>item.windowId===tab.windowId);
    const page=entry?.pages.find(item=>item.id===tab.id);
    if(page)await api.tabs.update(tab.id,{url:page.url});
  }
  return {sync,removed,restoreBlocked};
}
