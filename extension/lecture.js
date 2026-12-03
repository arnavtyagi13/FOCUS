import {createSession, videoId} from './core.js';
import {platformFor,pageIdentity} from './platforms.js';

export const PLAYBACK_STATES = Object.freeze(['playing', 'paused', 'buffering', 'ended']);

/** A fixed wall-clock deadline. Playback events never modify endsAt. */
export function createLectureSession(input, tab, previousWindow, now = Date.now(),candidate=null) {
  const id = videoId(tab.url);
  const platform=platformFor(tab.url);
  if (!platform || !Number.isInteger(tab.id) || !Number.isInteger(tab.windowId)) {
    throw new Error('Open a supported lecture first.');
  }
  const session = createSession({minutes: input.minutes, level: input.level, lectureLinks:id?tab.url:'',sites:id?'':new URL(tab.url).hostname}, now);
  session.sites=[];session.lectures=[id||pageIdentity(tab.url)];
  return {...session, source: 'lecture', lectureLock: true, native: true,
    platform:platform.id,platformLabel:platform.label,lockedPageUrl:tab.url,lectureIdentity:pageIdentity(tab.url),lockedFrameId:candidate?.frameId||0,lockedFrameUrl:candidate?.frameUrl||tab.url,durationMs:Number(input.minutes)*60000,timerPausedAt:null,panelVisible:true,
    lockedTabId: tab.id, lockedWindowId: tab.windowId,
    previousWindow: {state: previousWindow.state, left: previousWindow.left,
      top: previousWindow.top, width: previousWindow.width, height: previousWindow.height},
    lectureTitle: String(tab.title || 'Your lecture').slice(0, 200), playback: 'paused'};
}

export function playbackState(video) {
  if (!video) return 'buffering';
  if (video.ended) return 'ended';
  if (video.paused) return 'paused';
  return video.seeking || video.readyState < 3 ? 'buffering' : 'playing';
}

export function remainingSeconds(session, now = Date.now()) {
  if(session.timerPausedAt)return Math.max(0,Math.ceil(session.remainingMs/1000));
  return Math.max(0, Math.ceil((session.endsAt - now) / 1000));
}

export function formatTime(seconds) {
  const value = Math.max(0, Math.ceil(seconds));
  return `${Math.floor(value / 60)}:${String(value % 60).padStart(2, '0')}`;
}
