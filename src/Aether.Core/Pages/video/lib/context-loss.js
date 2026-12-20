// For the pages that draw their animations with Pixi on one canvas: the 视频页's 进场动画 and the 送礼动画页. The browser can
// take a canvas's WebGL context away at any time, as when its GPU process restarts. Nothing is drawn from then on, and no error
// says so, until the browser gives the context back, which Pixi takes up again on its own. So the animation playing as the
// context goes has failed, which failed(reason) is told, and the next one plays as before.
// A browser with no WebGL at all fails the animation before anything of it loads.
function requireWebGL() {
  const probe = document.createElement('canvas');
  const gl = probe.getContext('webgl2') || probe.getContext('webgl');
  if (!gl) throw new Error('推流软件不支持 WebGL');
  gl.getExtension('WEBGL_lose_context')?.loseContext();
}

function onContextLost(canvas, failed) {
  canvas.addEventListener('webglcontextlost', () => failed('推流软件丢失了 WebGL 上下文，动画没有播完'));
}
