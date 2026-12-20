// Installed before a gift animation page's scripts, by frames.mjs on the demo and by the browser tests on the gift animation
// page: frames are drawn only when advanceClock moves the clock, and frameHash reads the frame in the same task.
{
  let now=0, id=0;
  const queue=new Map();
  performance.now=()=>now;
  window.requestAnimationFrame=f=>(queue.set(++id,f),id);
  window.cancelAnimationFrame=i=>queue.delete(i);
  // A browser stamps a frame as it begins, and a task may read the clock after that and before the frame is drawn: the frames
  // due are handed the moment `behind` ms before the clock.
  window.advanceClock=(ms,behind=0)=>{
    now+=ms;
    const due=[...queue.values()];
    queue.clear();
    for(const f of due)f(now-behind);
  };
  // The clock moves on with no frame drawn, as while a streaming software does not refresh the page.
  window.idleClock=ms=>{now+=ms};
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
  // Moves the clock a frame at a time, letting the page's own tasks run in between, until done() holds: the demo or the page
  // has loaded, or a run plays.
  window.advanceUntil=async done=>{
    while(!done()){advanceClock(16);await new Promise(r=>setTimeout(r,10));}
  };
  // A scene's batches turned in and lit, and once it is closed its stardust bridge from both sides or its exit, as far as the
  // batches handed over so far tell, each named by label(kind,k) with k the batch's place in the scene.
  window.sceneMoments=(scene,label)=>[
    ...scene.pages.flatMap((page,k)=>[...(k?[[label('turn',k),page.start+.2]]:[]),[label('lit',k),page.shown+.1]]),
    ...(scene.open?[]:scene.linked?[[label('bridge-out'),scene.end-.15],[label('bridge-in'),scene.end+.15]]
      :[[label('exit'),scene.start+scene.extra+departAt[scene.tier]+.3]])
  ];
  // frames.txt's names for the moments of a mixed run's i-th scene, and of 智能感谢's two batches.
  window.mixedLabel=i=>(kind,k)=>k===undefined?i+'-'+kind:i+'.'+k+'-'+kind;
  window.smartLabel=(kind,k)=>kind==='lit' && k?'lit-2':kind;
  // Every scene's moments of the run playing.
  window.mixedMoments=()=>timeline.scenes.flatMap((scene,i)=>sceneMoments(scene,mixedLabel(i)));
  // A single viewer's scene forming, lit, at its fireworks and leaving.
  window.soloMoments=tier=>[['forming',reveals[tier]/2],['lit',reveals[tier]+1.3],
    ['fireworks',{30:2.84,40:3.76,50:5.33,60:6.62}[tier]],['exit',departAt[tier]+.3]];
}
