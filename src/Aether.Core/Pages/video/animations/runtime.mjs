import {registry} from './registry.mjs';
import {AudioTrack, prepareCues} from './audio.mjs';
import {loadImage, resources} from './toolkit.mjs';

const root = '/video/';
const script = src => new Promise((resolve, reject) => {
  const tag = document.createElement('script'); tag.src = src; tag.onload = resolve; tag.onerror = () => reject(new Error('动画脚本加载失败')); document.head.append(tag);
});
let ready, application, audio, webgl, lost;
// What finds a canvas with no WebGL, or with its context lost (lib/context-loss.js, the 送礼动画页's too), comes for the first
// animation, and is asked for again by the next when it did not come: the page's video files play without it.
const contextLoss = () => webgl ??= script(root + 'lib/context-loss.js').catch(error => { webgl = undefined; throw error; });
async function load() {
  await script(root + 'lib/pixi.js'); await script(root + 'lib/pixi-filters.js');
  const ctx = audio ??= new AudioContext({latencyHint: 'interactive'});
  const entries = Object.entries(registry), images = new Map(), cues = {};
  for (const character of new Set(entries.map(([, entry]) => entry.character))) {
    images.set(character, Object.fromEntries(await Promise.all(Object.entries(character.textures).map(async ([key, path]) => [key, await loadImage(root + path)]))));
    const response = await fetch(root + character.audio);
    if (!response.ok) throw new Error('动画声音清单加载失败');
    const events = await response.json(), buffers = {};
    await Promise.all([...new Set(Object.values(events).flat().map(cue => cue.file))].map(async file => {
      const response = await fetch(root + 'audio/' + encodeURIComponent(file));
      if (!response.ok) throw new Error('动画声音加载失败');
      buffers[file] = await ctx.decodeAudioData(await response.arrayBuffer());
    }));
    for (const [id, entry] of entries)
      if (entry.character === character) cues[id] = prepareCues(events[entry.audio], buffers);
  }
  await document.fonts.load('132px "LXGW WenKai"');
  return {ctx, images, cues};
}
// A failed load fails only the play that asked for it; the next play loads again.
export function preload() {
  return ready ??= load().catch(error => { ready = undefined; throw error; });
}
async function start(canvas) {
  const app = new PIXI.Application();
  await app.init({canvas, width: 1920, height: 1080, backgroundAlpha: 0, antialias: true, preference: 'webgl', resolution: 1, autoStart: false});
  // Only an animation is drawn on the canvas: the one playing as its context goes has failed, and a video file plays on.
  onContextLost(canvas, reason => lost?.(reason));
  return app;
}

export async function play(item, canvas, done) {
  const entry = registry[item.animation]; if (!entry) throw new Error('未注册的动画：' + item.animation);
  await contextLoss();
  requireWebGL();
  lost = reason => done(false, reason);
  const {ctx, images, cues} = await preload();
  if (item.abort.signal.aborted) return;
  const app = await (application ??= start(canvas).catch(error => { application = undefined; throw error; }));
  const kit = resources(PIXI);
  let track, frame, stopped = false;
  const stop = () => {
    if (stopped) return;
    stopped = true; cancelAnimationFrame(frame); track?.stop(); kit.dispose();
    for (const child of app.stage.removeChildren()) child.destroy({children: true});
    app.render(); canvas.style.visibility = 'hidden';
  };
  item.abort.signal.addEventListener('abort', stop, {once: true});
  if (item.abort.signal.aborted) { stop(); return; }
  try {
    const move = entry.create({app, images: images.get(entry.character), character: entry.character, kit, nickname: item.nickname});
    track = new AudioTrack(ctx, cues[item.animation], item.volume, entry.duration / 1000);
    ctx.resume().catch(() => {});
    const start = performance.now(); canvas.style.visibility = 'visible';
    const tick = now => {
      if (stopped) return;
      try {
        const t = Math.min(now - start, entry.duration); move.frame(t); track.frame(t); app.render();
        if (t >= entry.duration) { stop(); done(true); return; }
        frame = requestAnimationFrame(tick);
      } catch (error) { stop(); done(false, String(error.message)); }
    };
    tick(start);
  } catch (error) { stop(); throw error; }
}
