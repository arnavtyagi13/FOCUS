import {videoId} from './core.js';

const within=(host,domain)=>host===domain||host.endsWith(`.${domain}`);
export function platformFor(value){
  try{const url=new URL(value);if(url.protocol!=='https:')return null;
    if(within(url.hostname,'youtube.com')&&videoId(value))return {id:'youtube',label:'YouTube'};
    if(within(url.hostname,'pw.live'))return {id:'pw',label:'Physics Wallah'};
    if(within(url.hostname,'vimeo.com'))return {id:'vimeo',label:'Vimeo'};
    return null;
  }catch{return null;}
}
export function pageIdentity(value){const url=new URL(value);url.hash='';url.searchParams.sort();return url.href;}
export function matchesLecture(value,session){
  if(!session.platform||session.platform==='youtube')return session.lectures.includes(videoId(value));
  try{return pageIdentity(value)===session.lectureIdentity;}catch{return false;}
}
/** Runs only on demand in the tab's frames, never as an all-page observer. */
export function probePlayer(){
  const videos=[...document.querySelectorAll('video')].map(video=>{const box=video.getBoundingClientRect();return {video,box,area:box.width*box.height};}).filter(x=>x.area>20000).sort((a,b)=>b.area-a.area);
  const found=videos[0];if(!found)return null;
  return {frameUrl:location.href,playing:!found.video.paused&&!found.video.ended,area:found.area,title:document.title};
}

/** Prefer the lecture surface over a smaller playing advert. YouTube watch uses frame 0. */
export function selectPlayer(frames,platform){
  return frames.filter(frame=>frame.result&&(platform.id!=='youtube'||frame.frameId===0))
    .sort((a,b)=>b.result.area-a.result.area||Number(b.result.playing)-Number(a.result.playing))[0]||null;
}
