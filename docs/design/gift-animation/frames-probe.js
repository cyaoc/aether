// Installed before a gift animation page's scripts, by frames.mjs on the demo and by the browser tests on the gift animation
// page: frames are drawn only when advanceClock moves the clock, and frameHash reads the frame in the same task.
{
  let now=0, id=0;
  const queue=new Map();
  performance.now=()=>now;
  window.requestAnimationFrame=f=>(queue.set(++id,f),id);
  window.cancelAnimationFrame=i=>queue.delete(i);
  window.advanceClock=ms=>{
    now+=ms;
    const due=[...queue.values()];
    queue.clear();
    for(const f of due)f(now);
  };
  window.pendingFrames=()=>queue.size;
  // Read in the same task as the frame, before the drawing buffer is handed to the compositor.
  window.readFrame=canvas=>{
    const gl=canvas.getContext('webgl2');
    const pixels=new Uint8Array(canvas.width*canvas.height*4);
    gl.readPixels(0,0,canvas.width,canvas.height,gl.RGBA,gl.UNSIGNED_BYTE,pixels);
    return pixels;
  };
  window.frameHash=canvas=>{
    let h=0x811c9dc5;
    for(const v of new Uint32Array(readFrame(canvas).buffer))h=Math.imul(h^v,0x01000193);
    return (h>>>0).toString(16).padStart(8,'0');
  };
  // A single viewer's scene forming, lit, at its fireworks and leaving.
  window.soloMoments=tier=>[['forming',reveals[tier]/2],['lit',reveals[tier]+1.3],
    ['fireworks',{30:2.84,40:3.76,50:5.33,60:6.62}[tier]],['exit',departAt[tier]+.3]];
}
