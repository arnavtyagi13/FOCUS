import {spawnSync} from 'node:child_process';

/** Fixture benchmark only. CDP scopes CPU counters to this isolated browser. */
export async function measureBrowser(context,label,seconds=15) {
  const cdp=await context.browser().newBrowserCDPSession();
  const first=(await cdp.send('SystemInfo.getProcessInfo')).processInfo;
  const started=performance.now();
  const cpu=new Map(first.map(p=>[p.id,p.cpuTime]));
  const samples=[];
  while(performance.now()-started<seconds*1000) {
    await new Promise(resolve=>setTimeout(resolve,3000));
    const processes=(await cdp.send('SystemInfo.getProcessInfo')).processInfo;
    const ids=processes.map(p=>p.id).filter(Number.isInteger);
    const result=spawnSync('powershell.exe',['-NoProfile','-Command',
      `Get-Process -Id ${ids.join(',')} -ErrorAction SilentlyContinue | Measure-Object WorkingSet64 -Sum | Select-Object -ExpandProperty Sum`],
      {encoding:'utf8',windowsHide:true});
    if(result.status!==0)throw new Error(result.stderr||'Process measurement failed');
    samples.push(Number(result.stdout.trim()));
    for(const p of processes)cpu.set(p.id,Math.max(cpu.get(p.id)||0,p.cpuTime));
  }
  const wallSeconds=(performance.now()-started)/1000;
  const before=new Map(first.map(p=>[p.id,p.cpuTime]));
  const cpuSeconds=[...cpu].reduce((sum,[id,value])=>sum+Math.max(0,value-(before.get(id)||0)),0);
  await cdp.detach();
  return {label,wallSeconds,cpuSeconds,cpuPercentOfOneCore:100*cpuSeconds/wallSeconds,
    averageSummedWorkingSetBytes:samples.reduce((a,b)=>a+b,0)/samples.length,samples:samples.length,
    scope:'Isolated Chromium browser/GPU/renderer/utility processes; native calls stubbed; synthetic video. Working sets may double-count shared pages.'};
}
