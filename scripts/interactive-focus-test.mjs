// Explicit opt-in required. Real input-desktop restriction with an independent
// 20-second recovery process. Uses isolated native storage and disposable apps.
import {spawn,spawnSync} from 'node:child_process';
import {resolve,join} from 'node:path';
import {writeFile} from 'node:fs/promises';
import assert from 'node:assert/strict';
export async function testDesktop({helper,state,worker,profile,tab,binding,root,native}){
  if(!process.argv.includes('--interactive-approved'))throw Error('Interactive test requires explicit authorization.');
  const compiler=join(process.env.WINDIR,'Microsoft.NET/Framework64/v4.0.30319/csc.exe');
  const probe=resolve(root,'ForegroundProbe.exe');
  let result=spawnSync(compiler,['/nologo','/target:winexe','/reference:System.Windows.Forms.dll','/reference:System.Drawing.dll',`/out:${probe}`,resolve('tests/fixtures/ForegroundProbe.cs')],{encoding:'utf8',windowsHide:true});
  assert.equal(result.status,0,result.stderr||result.stdout);
  const env={...process.env,FOCUS_TEST_DATA_DIR:state,FOCUS_STUDY_WORKSPACE:process.argv.includes("--workspace")?"1":"0"};
  const watchdogFile=resolve(root,'recover-test.ps1');
  const quote=value=>"'"+value.replaceAll("'","''")+"'";
  await writeFile(watchdogFile,`Start-Sleep -Seconds 20\n$env:FOCUS_TEST_DATA_DIR=${quote(state)}\n& ${quote(helper)} --recover\n`);
  let dummy,watchdog;
  const report={startedAt:new Date().toISOString(),workspace:process.argv.includes('--workspace'),manualControls:process.argv.includes('--manual-controls'),passed:false};
  try{
    dummy=spawn(probe,[],{windowsHide:false});
    const handle=await new Promise((resolve,reject)=>{
      let output='';
      const timeout=setTimeout(()=>reject(Error('Disposable window did not open.')),5000);
      dummy.stdout.on('data',chunk=>{
        output+=chunk;
        if(output.includes('\n')){clearTimeout(timeout);resolve(output.trim());}
      });
      dummy.once('error',error=>{clearTimeout(timeout);reject(error);});
    });
    assert.match(handle,/^[1-9][0-9]*$/);
    await worker.evaluate(id=>chrome.windows.update(id,{state:'normal',left:20,top:40,width:950,height:700,focused:true}),tab.windowId);
    const savedId=crypto.randomUUID();
    await writeFile(resolve(state,'session.json'),JSON.stringify({id:savedId,source:'allowlist',stopped:true,finishReason:'shutdown',remainingMs:19000,endsAt:0}));
    watchdog=spawn('powershell.exe',['-NoProfile','-ExecutionPolicy','Bypass','-File',watchdogFile],{windowsHide:true,env});
    const now=Date.now(),session={id:crypto.randomUUID(),source:'allowlist',level:'easy',startedAt:now,endsAt:now+60000,durationMs:60000,allowedApps:[],allowedResources:[{kind:'url',value:tab.url}],browserWindows:[binding],resumeShutdownId:savedId};
    if(process.argv.includes('--whole-site'))session.allowedResources=[{kind:'site',value:new URL(tab.url).hostname}];
    const started=await native({command:'startAllowlist',session});
    assert.equal(started.active,true);
    report.guardDesktop=started.session.guardDesktop;report.inputDesktop=started.session.inputDesktop;
    report.windows=spawnSync(probe,['--inspect',String(started.guardPid)],{encoding:'utf8',windowsHide:true}).stdout;
    console.log('Study window diagnostics:',report.windows);
    console.log('Guard desktop:',started.session.guardDesktop,'Input desktop:',started.session.inputDesktop);
    const workspace=process.argv.includes('--workspace');
    if(process.argv.includes('--manual-controls')){
      console.log('Preview started. Please click Pause timer, then Resume timer. Timed recovery is armed.');
      const deadline=Date.now()+16000;let paused=false,resumed=false;
      do{
        const status=await native({command:'status'});
        if(!status.active){report.finishReason=status.session?.finishReason;break;}
        if(status.session.timerPausedAt)paused=true;
        if(paused&&!status.session.timerPausedAt){resumed=true;break;}
        await new Promise(resolve=>setTimeout(resolve,200));
      }while(Date.now()<deadline);
      console.log('Hand-operated control results:',JSON.stringify({paused,resumed}));
      Object.assign(report,{paused,resumed});
      assert.ok(paused&&resumed,'Pause/Resume was not verified by the user before automatic recovery.');
      report.passed=true;
      return;
    }
    if(workspace&&!process.argv.includes('--cursor-only')){
      for(const [label,paused] of [['Pause timer',true],['Resume timer',false]]){
        result=spawnSync(probe,['--button',String(started.guardPid),label],{encoding:'utf8',windowsHide:true});
        assert.equal(result.status,0,'Study controls were obscured.');
        const deadline=Date.now()+1000;
        let status;
        do{status=await native({command:'status'});if(!!status.session.timerPausedAt===paused)break;await new Promise(resolve=>setTimeout(resolve,50));}while(Date.now()<deadline);
        if(!!status.session.timerPausedAt!==paused){
          report.controlResult={active:status.active,paused:status.session.timerPausedAt,reason:status.session.finishReason};
          console.log('Control diagnostics:',JSON.stringify({result:report.controlResult,probe:result.stderr}));
        }
        assert.equal(!!status.session.timerPausedAt,paused,'Study timer control failed.');
      }
    }
    if(process.argv.includes('--cursor-only'))console.log('Cursor-only coverage test; timer controls are not exercised in this run.');
    if(workspace){
      const deadline=Date.now()+2000;
      do{result=spawnSync(probe,['--visible-window',String(binding.browserHandle)],{windowsHide:true});if(result.status===0)break;await new Promise(resolve=>setTimeout(resolve,100));}while(Date.now()<deadline);
      assert.equal(result.status,0,'The study screen covered the allowed browser.');report.browserCentreUncovered=true;
    }
    for(let attempt=0;attempt<2;attempt++){
      result=spawnSync(probe,workspace?['--click-protected',handle,String(started.guardPid),String(binding.browserHandle)]:['--click',handle],{encoding:'utf8',windowsHide:true});
      assert.equal(result.status,0,'Click target was obscured or unavailable.');
      const deadline=Date.now()+(workspace?0:1800);
      let focused=false;
      do{
        focused=await worker.evaluate(id=>chrome.windows.get(id).then(w=>w.focused),tab.windowId);
        if(focused)break;
        await new Promise(resolve=>setTimeout(resolve,50));
      }while(Date.now()<deadline);
      if(!workspace)assert.equal(focused,true,'Chrome did not recover after clicking another app.');
      assert.equal((await native({command:'status'})).active,true,'Focus ended after a cursor switch.');
    }
    if(workspace&&process.argv.includes('--cursor-only')){
      const temporary=[];
      if(process.argv.includes('--whole-site')){
        const allowed=await worker.evaluate(windowId=>chrome.tabs.create({windowId,url:'https://study.test/notes',active:true}),tab.windowId);
        temporary.push(allowed.id);
        const deadline=Date.now()+3000;let available=false;
        do{const current=await worker.evaluate(id=>chrome.tabs.get(id),allowed.id);available=current.url==='https://study.test/notes';if(available)break;await new Promise(resolve=>setTimeout(resolve,100));}while(Date.now()<deadline);
        assert.equal(available,true,'Whole-site permission did not allow another page on the selected site.');report.wholeSiteNavigationAllowed=true;
      }
      const outside=await worker.evaluate(windowId=>chrome.tabs.create({windowId,url:'https://unrelated.test/',active:true}),tab.windowId);
      temporary.push(outside.id);
      const deadline=Date.now()+4000;let blocked=false;
      do{const current=await worker.evaluate(id=>chrome.tabs.get(id),outside.id);blocked=current.url?.startsWith('chrome-extension://')||current.pendingUrl?.startsWith('chrome-extension://');if(blocked)break;await new Promise(resolve=>setTimeout(resolve,100));}while(Date.now()<deadline);
      assert.equal(blocked,true,'An unrelated website remained available.');
      await worker.evaluate(id=>chrome.tabs.update(id,{active:true}),tab.id);
      assert.equal((await native({command:'status'})).active,true,'Protection stopped after blocking an unrelated website.');
      report.unrelatedWebsiteBlocked=true;
      await worker.evaluate(ids=>chrome.tabs.remove(ids),temporary);
    }
    console.log(workspace?'Interactive study-screen test passed: unrelated app covered and two protected cursor clicks left the session active.':'Interactive cursor-switch test passed twice with the real Windows guard and isolated Chrome.');
    report.passed=true;
  }catch(error){
    report.error=error.message;throw error;
  }finally{
    const recovered=spawnSync(helper,['--recover'],{env,windowsHide:true,timeout:7000});
    if(dummy&&dummy.exitCode===null)dummy.kill();
    if(watchdog&&watchdog.exitCode===null&&recovered.status===0)watchdog.kill();
    report.recovered=recovered.status===0;
    await writeFile(resolve('.test-output',`interactive-${Date.now()}.json`),JSON.stringify(report,null,2));
    assert.equal(recovered.status,0,'Immediate test recovery failed; the independent timed recovery remains armed.');
  }
}
