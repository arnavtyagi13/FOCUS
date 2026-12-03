import {spawn,spawnSync} from 'node:child_process';
import {resolve} from 'node:path';
import {writeFile} from 'node:fs/promises';
const child=spawn(resolve(process.argv[2]||'dist/FocusHost.exe'),[],{windowsHide:true,
  env:{...process.env,FOCUS_TEST_DATA_DIR:resolve('.test-output/bridge-'+crypto.randomUUID())}});
function sample(){
  const r=spawnSync('powershell.exe',['-NoProfile','-Command',
    `Get-Process -Id ${child.pid} | Select-Object CPU,WorkingSet64,PrivateMemorySize64 | ConvertTo-Json -Compress`],
    {encoding:'utf8',windowsHide:true});
  if(r.status!==0)throw Error(r.stderr);return JSON.parse(r.stdout);
}
try {
  const ready=new Promise((resolve,reject)=>{child.stdout.once('data',resolve);child.once('error',reject);});
  child.stdout.on('data',()=>{});
  const body=Buffer.from(JSON.stringify({command:'watch',clientVersion:7})),size=Buffer.alloc(4);size.writeInt32LE(body.length);
  child.stdin.write(Buffer.concat([size,body]));await ready;
  const first=sample(),start=performance.now(),samples=[];
  while(performance.now()-start<15000){await new Promise(r=>setTimeout(r,3000));samples.push(sample());}
  const seconds=(performance.now()-start)/1000,last=samples.at(-1);
  const result={wallSeconds:seconds,cpuPercentOfOneCore:100*(last.CPU-first.CPU)/seconds,
    averageWorkingSetBytes:samples.reduce((sum,s)=>sum+s.WorkingSet64,0)/samples.length,
    averagePrivateBytes:samples.reduce((sum,s)=>sum+s.PrivateMemorySize64,0)/samples.length,
    scope:'One idle native messaging bridge with framed watch connection, isolated empty state; no session or browser.'};
  await writeFile('.test-output/bridge-resources.json',JSON.stringify(result,null,2));console.log(JSON.stringify(result));
} finally {
  child.stdin.end();
  await new Promise(resolve=>{const timeout=setTimeout(()=>{child.kill();resolve();},2000);child.once('exit',()=>{clearTimeout(timeout);resolve();});});
}
