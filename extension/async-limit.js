/** Bound read operations that may never reply when a renderer becomes unresponsive. */
export async function withDeadline(operation,milliseconds,message) {
  let timer;
  try {
    return await Promise.race([operation,new Promise((_,reject)=>{
      timer=setTimeout(()=>reject(new Error(message)),milliseconds);
    })]);
  } finally {clearTimeout(timer);}
}
