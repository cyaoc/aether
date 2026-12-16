// node docs/design/gift-animation/frames.mjs [--write]
// Plays the demo on a fake clock through its own controls, hashes the canvas with readPixels at fixed moments and compares
// the hashes with frames.txt; --write saves them there instead. macOS with Chrome, like check.mjs --browser.
import assert from 'node:assert/strict';
import {readFileSync, writeFileSync} from 'node:fs';
import {execFileSync} from 'node:child_process';
import {fileURLToPath} from 'node:url';

const driver=fileURLToPath(new URL('../desktop-pet/tools/cdp-eval.mjs',import.meta.url));
const page=new URL('index.html',import.meta.url).href;
const baseline=new URL('frames.txt',import.meta.url);
// Installed before the page's scripts: frames are drawn only when the probe moves the clock.
const clock=`{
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
}`;
const probe=`(async()=>{
  while(document.getElementById('status')){advanceClock(16);await new Promise(r=>setTimeout(r,10));}
  const canvas=document.querySelector('canvas');
  const gl=canvas.getContext('webgl2');
  const click=selector=>document.querySelector(selector).click();
  const pick=(selector,value)=>{
    const control=document.querySelector(selector);
    control.value=value;
    control.dispatchEvent(new Event('change'));
  };
  // Read in the same task as the frame, before the drawing buffer is handed to the compositor.
  const hash=()=>{
    const pixels=new Uint8Array(canvas.width*canvas.height*4);
    gl.readPixels(0,0,canvas.width,canvas.height,gl.RGBA,gl.UNSIGNED_BYTE,pixels);
    let h=0x811c9dc5;
    for(const v of new Uint32Array(pixels.buffer))h=Math.imul(h^v,0x01000193);
    return (h>>>0).toString(16).padStart(8,'0');
  };
  const solo=tier=>[['forming',reveals[tier]/2],['lit',reveals[tier]+1.3],
    ['fireworks',{30:2.84,40:3.76,50:5.33,60:6.62}[tier]],['exit',departAt[tier]+.3]];
  const smart=()=>{
    const [first,second]=test.groups;
    return [['lit',first.shown+.1],['turn',second.start+.2],['lit-2',second.shown+.1],['exit',departAt[30]+test.extra+.3]];
  };
  // Every batch lit and turned in, every stardust bridge from both sides, and the exit of every run.
  const mixed=()=>test.scenes.flatMap((scene,i)=>[
    ...scene.pages.flatMap((page,k)=>[
      ...(k?[[i+'.'+k+'-turn',page.start+.2]]:[]),
      [i+'.'+k+'-lit',page.shown+.1]]),
    ...(scene.linked?[[i+'-bridge-out',scene.end-.15],[i+'-bridge-in',scene.end+.15]]
      :[[i+'-exit',scene.start+scene.extra+departAt[scene.tier]+.3]])
  ]);
  const lines=[];
  // Choosing a show starts it at 0; one tick then lands on each moment, in order.
  const record=(key,moments)=>{
    let head=0;
    for(const [label,at] of moments.sort((a,b)=>a[1]-b[1])){
      advanceClock((at-head)*1000);
      head=at;
      lines.push([key,label,at.toFixed(3),hash()].join(' '));
    }
  };
  for(const view of ['wide','tall'])for(const bg of ['','light','clear']){
    click('[data-view='+view+']');
    click('[data-bg="'+bg+'"]');
    const key=view+' '+(bg||'stars');
    for(const tier of [30,40,50,60]){
      click('[data-tier="'+tier+'"]');
      record(key+' solo-'+tier,solo(tier));
    }
    click('[data-tier="30"]');
    pick('#small','13');
    record(key+' smart-13',smart());
    for(const scenario of ['original','relay']){
      pick('#scenario',scenario);
      record(key+' '+scenario,mixed());
    }
  }
  return lines;
})().catch(e=>e.stack)`;

const lines=JSON.parse(execFileSync(process.execPath,[driver,page,'0',probe,clock],{encoding:'utf8'}));
assert(Array.isArray(lines),lines);
if(process.argv.includes('--write')){
  writeFileSync(baseline,lines.join('\n')+'\n');
}else{
  const saved=readFileSync(baseline,'utf8').trimEnd().split('\n');
  const removed=saved.filter(line=>!lines.includes(line)), added=lines.filter(line=>!saved.includes(line));
  for(const line of removed)console.log('- '+line);
  for(const line of added)console.log('+ '+line);
  console.log(lines.length+' frames, '+added.length+' differ from frames.txt');
  assert(!removed.length && !added.length,'frames differ');
}
