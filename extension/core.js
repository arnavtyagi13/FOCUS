import {videoId} from './web-address.js';
export {videoId} from './web-address.js';
import {allows,allowlistRules} from './allowlist.js';
export const LEVELS = Object.freeze({easy: 30, hard: 300, extreme: null});
export function domains(text) {
  return [...new Set(String(text || '').split(/[\s,]+/).filter(Boolean).map(value => {
    const url = new URL(value.includes('://') ? value : `https://${value}`);
    if (!['http:', 'https:'].includes(url.protocol) || url.username || url.password || url.port ||
        (url.pathname !== '/' && url.pathname !== '') || url.search || url.hash ||
        !/^(?:[a-z0-9](?:[a-z0-9-]*[a-z0-9])?\.)+[a-z]{2,63}$/i.test(url.hostname)) {
      throw new Error(`Use a website domain such as web.whatsapp.com, without a path: ${value}`);
    }
    return url.hostname.toLowerCase().replace(/^www\./, '');
  }))];
}
export const lectureUrl = id => `https://www.youtube.com/watch?v=${id}`;
export const isActive = (s, now = Date.now()) => Boolean(s && !s.stopped && (s.timerPausedAt||s.endsAt > now));
export function shouldBlock(value, session, now = Date.now()) {
  if (!isActive(session, now)) return false;
  if(session.source==='allowlist')return !allows(session.allowedResources,value);
  let u; try { u = new URL(value); } catch { return false; }
  if (!['http:', 'https:'].includes(u.protocol)) return false;
  if (session.lectureLock) {
    if(session.platform&&session.platform!=='youtube'){try{const target=new URL(session.lockedPageUrl);target.hash='';target.searchParams.sort();u.hash='';u.searchParams.sort();return u.href!==target.href;}catch{return true;}}
    return !session.lectures.includes(videoId(value));
  }
  const host = u.hostname.toLowerCase();
  const yt = host === 'youtu.be' || host === 'youtube.com' || host.endsWith('.youtube.com') || host === 'youtube-nocookie.com' || host.endsWith('.youtube-nocookie.com');
  if (session.lectures.length && yt) return !session.lectures.includes(videoId(value));
  return session.sites.some(d => host === d || host.endsWith(`.${d}`));
}
export function createSession(input, now = Date.now()) {
  const minutes = Number(input.minutes);
  if (!Number.isInteger(minutes) || minutes < 1 || minutes > 480) throw new Error('Choose a whole number of minutes from 1 to 480.');
  if (!(input.level in LEVELS)) throw new Error('Choose an exit level.');
  const links = String(input.lectureLinks || '').split(/\s+/).filter(Boolean);
  const lectures = [...new Set(links.map(link => {
    const id = videoId(link); if (!id) throw new Error(`Use a YouTube video link (not a playlist): ${link}`); return id;
  }))];
  if (lectures.length > 30) throw new Error('Choose up to 30 lectures per session.');
  const sites = domains(input.sites);
  if (sites.length > 100) throw new Error('Choose up to 100 website domains.');
  const cleanApps = apps => [...new Set((Array.isArray(apps) ? apps : []).map(String))].slice(0, 30);
  const studyApps = cleanApps(input.studyApps), blockedApps = cleanApps(input.blockedApps);
  if (studyApps.some(a => blockedApps.some(b => b.toLowerCase() === a.toLowerCase()))) throw new Error('An app cannot be both a study app and a distraction.');
  if (!sites.length && !lectures.length && !studyApps.length && !blockedApps.length) throw new Error('Choose a study app, a lecture, or something to block.');
  const tasks = String(input.tasks || '').split('\n').map(t => t.trim()).filter(Boolean).slice(0, 20).map(t => ({text: t.slice(0, 200), done: false}));
  return {id: crypto.randomUUID(), startedAt: now, endsAt: now + minutes * 60000, level: input.level,
    sites, lectures, studyApps, blockedApps, tasks, exitAt: null, lectureSeconds: {}, appSeconds: {}, native: false};
}
export function requestExit(session, now = Date.now()) {
  if (!isActive(session, now)) return session;
  if (session.level === 'extreme') throw new Error('Extreme ends when the timer finishes. Recovery instructions are in the README if something malfunctions.');
  const wait=session.exitWaitMs??LEVELS[session.level]*1000;
  if(!Number.isFinite(wait)||wait<1000||wait>3600000||wait%1000!==0)throw new Error('Choose an early-exit wait of 1–3600 whole seconds.');
  return {...session, exitAt: session.exitAt || now + wait};
}
export function canFinishExit(session, now = Date.now()) {
  return !isActive(session, now) || (session.level !== 'extreme' && session.exitAt !== null && now >= session.exitAt);
}
export function buildRules(session, blockedPage, now = Date.now()) {
  if (!isActive(session, now)) return [];
  if(session.source==='allowlist')return allowlistRules(session,blockedPage);
  let id = 1;
  const rules = session.sites.map(domain => ({id: id++, priority: 1, action: {type: 'redirect', redirect: {url: blockedPage}},
    condition: {requestDomains: [domain], resourceTypes: ['main_frame', 'sub_frame']}}));
  if (session.lectureLock) rules.push({id: id++, priority: 2,
    action: {type: 'redirect', redirect: {url: blockedPage}},
    condition: {regexFilter: '^https?://', resourceTypes: ['main_frame']}});
  if(session.lectureLock&&session.platform&&session.platform!=='youtube'){
    const url=session.lockedPageUrl.split('#')[0];
    rules.push({id:id++,priority:10,action:{type:'allow'},condition:{regexFilter:`^${url.replace(/[.*+?^${}()|[\]\\]/g,'\\$&')}(#|$)`,resourceTypes:['main_frame']}});
    return rules;
  }
  if (session.lectures.length) {
    rules.push({id: id++, priority: 2, action: {type: 'redirect', redirect: {url: blockedPage}},
      condition: {requestDomains: ['youtube.com', 'youtu.be', 'youtube-nocookie.com'], resourceTypes: ['main_frame', 'sub_frame']}});
    for (const video of session.lectures) {
      rules.push({id: id++, priority: 10, action: {type: 'allow'}, condition: {
        regexFilter: `^https?://(www\\.|m\\.|music\\.)?youtube\\.com/watch\\?([^#]*&)?v=${video}(&|#|$)`, resourceTypes: ['main_frame']}});
      rules.push({id: id++, priority: 10, action: {type: 'redirect', redirect: {url: lectureUrl(video)}}, condition: {
        regexFilter: `^https?://youtu\\.be/${video}([?#]|$)`, resourceTypes: ['main_frame']}});
    }
  }
  return rules;
}
