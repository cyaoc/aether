// node docs/design/gift-animation/check.mjs
import assert from 'node:assert/strict';
import {readFileSync} from 'node:fs';
import {runInNewContext} from 'node:vm';
import {execFileSync} from 'node:child_process';
import {fileURLToPath} from 'node:url';

const source=['whale','ocean','garden','tree','score','timeline'].map(name=>
  readFileSync(new URL('../../../src/Aether.Core/Pages/gift-animation/'+name+'.js',import.meta.url),'utf8')).join('\n');
const {departAt,reveals,viewAt}=runInNewContext(source+`
  function viewAt(t,tier=60){aimShot(tier,t);return [eye,right,down,forward,goldAt(t)]}
  ({departAt,reveals,viewAt})`);
// The camera settles before the name starts. Seeking back from the finale must reproduce the close-up.
const dot=(a,b)=>a[0]*b[0]+a[1]*b[1]+a[2]*b[2];
for(const tier of [30,40,50]){
  const at=reveals[tier], mid=Array.from(viewAt(at/2,tier)[0]);
  let zoom=1, left=0, right=0;
  for(let i=0;i<at*60;i++){
    const t=i/60, [camera,r,d,f]=viewAt(t,tier);
    assert([camera,r,d,f].every(row=>row.every(Number.isFinite)));
    zoom=Math.max(zoom,camera[3]/f[3]);
    left=Math.min(left,f[0]);right=Math.max(right,f[0]);
    if(tier===40 && t>=.6 && t<=1.5){
      const wing=[723*Math.cos(2.42*t-.3)-camera[0],445+231*Math.sin(4.26*t)-camera[1],-camera[2]];
      const scale=camera[3]/dot(wing,f);
      assert(scale>0 && Math.abs(scale*dot(wing,r))<480 && Math.abs(scale*dot(wing,d))<325,'lost butterfly '+t);
    }
  }
  assert(zoom>2 && right-left>.5,'missing close-up or turn '+tier);
  for(const t of [at,departAt[tier]]){
    const [camera,r]=viewAt(t,tier);
    assert.deepEqual(Array.from(camera),[0,540,4400,4400]);
    assert.equal(r[3],0);
  }
  assert.deepEqual(Array.from(viewAt(at/2,tier)[0]),mid);
}
const closeUp=Array.from(viewAt(4.06)[0]);
const wide=Array.from(viewAt(4.85)[0]);
assert(viewAt(2.3)[0][0]>115 && viewAt(2.75)[0][0]<-70,'camera must cross the tree on the turn');
const heightAt=t=>viewAt(t)[0][1];
const coast=heightAt(2.99)-heightAt(3.17), burst=heightAt(3.3)-heightAt(3.48);
assert(Math.abs(coast)<38 && burst>65,'slow down at the meeting before the ascent');
for(let i=0;i<=540;i++){
  const t=i/60, [camera,r,d,f,gold]=viewAt(t);
  assert([camera,r,d,f].every(row=>row.every(Number.isFinite)));
  for(const v of [r,d,f])assert(Math.abs(dot(v,v)-1)<1e-5);
  assert(Math.max(Math.abs(dot(r,d)),Math.abs(dot(d,f)),Math.abs(dot(f,r)))<1e-5);
  if(t>=4.85)assert.deepEqual(Array.from(camera),wide);
  // Show both spirals from outside, then climb inside the branches while they form.
  if(t>=.55 && t<=1.72){
    for(const [x,y,z] of [[0,895,0],[0,185,0],[540,830,0],[-540,830,0],[0,830,540]]){
      const point=[x-camera[0],y-camera[1],z-camera[2]];
      const scale=camera[3]/dot(point,f);
      assert(scale>.84 && Math.abs(scale*dot(point,r))<900 && Math.abs(scale*dot(point,d))<510,'cropped growth '+t);
    }
  }
  if(t>=2.35 && t<=3.15)
    assert(Math.hypot(camera[0],camera[2])<.74*(camera[1]-140),'camera outside canopy '+t);
  // The old vertical climb lost the gold tip above the frame as it entered the tree.
  if(t>=1.68 && t<=3.15){
    const delta=gold.map((x,k)=>x-camera[k]);
    const depth=dot(delta,f), scale=camera[3]/depth;
    assert(depth>112 && Math.abs(scale*dot(delta,r))<430 && Math.abs(scale*dot(delta,d))<320,'lost gold tip '+t);
  }
  // Keep the star's top point on screen, including the fastest part of the pullback.
  if(t>=4 && t<=4.85){
    const top=[-camera[0],49-camera[1],-camera[2]];
    const y=540+camera[3]*dot(top,d)/dot(top,f);
    assert(y>0 && y<540,'cropped star '+t);
  }
}
assert.deepEqual(Array.from(viewAt(4.06)[0]),closeUp);

// The fir must widen towards the water, with no gap through the centre as it rotates.
const {fir}=runInNewContext(source+'\ncanopy()');
for(const turn of [0,.6,1.2,1.8]) {
  let width=0;
  for(let top=190;top<815;top+=90){
    const slice=fir.filter(([angle,r,y])=>Math.abs(y+.105*r*Math.sin(angle+turn)-top-45)<45);
    const xs=slice.map(([angle,r])=>Math.abs(r*Math.cos(angle+turn)));
    assert(Math.min(...xs)<9,'gap at y='+top);
    const reach=Math.max(...xs);
    assert(reach>width+15,'narrowing at y='+top);
    width=reach;
  }
}
for(const [tier,duration,scene] of [[30,5,'flowers(add)'],[40,6,'moonlight(add)'],[50,8,'add(83001,sampleWhale);starTide(add)'],[60,9,'wishingTree(add)']]) {
  const windows=[];
  const add=(count,sample,motion,from,until)=>{
    if(from!=null)windows.push([from,until]);
    assert(count>0);
    for(let i=0;i<count;i++) {
      const point=sample(i);
      assert(point.length===5 && point.every(Number.isFinite),tier+' invalid particle '+i);
      // Both arcs must meet within one pixel at the tips of the crescent.
      if(tier===40 && count===38900 && (point[4]<.001 || point[4]>.999))
        assert(Math.abs(1-Math.hypot(point[0],point[1]))*295<1,'open crescent tip '+point[4]);
    }
  };
  runInNewContext(source+'\n'+scene,{tier,duration,add});
  const peak={30:2.68,40:3.7,50:5.32,60:7.55}[tier];
  assert(windows.some(([from,until])=>from>=reveals[tier] && from<peak && peak<until),
    'fireworks must play in the wide shot '+tier);
}

// Each secondary burst starts on a distinct outer ray, never on the delayed inner crown.
const rays=new Set(), tips=new Set();
runInNewContext(source+'\nfireworks(add)',{add(count,sample,motion,from){
  for(let i=0;i<count;i++){
    const [x,y,at,id]=sample(i);
    if(from!=null && (id!==4 || at>=6.7))continue;
    (from==null?tips:rays).add([x,y,at].join());
  }
}});
assert.equal(tips.size,16);
for(const tip of tips)assert(rays.has(tip),'detached burst');

const demo=['crowds','mixed'].map(name=>readFileSync(new URL(name+'.js',import.meta.url),'utf8')).join('\n');
const {crowdShow,settle,mixedShow,mixedProgress,extraTime,lengths,arrange}=runInNewContext(source+demo+
  '\n({crowdShow,settle,mixedShow,mixedProgress,extraTime,lengths,arrange})');
// A run of the demo's, its batches handed to the arrangement the player draws, here without drawing it.
const arranged=(show,...args)=>{
  const run=arrange();
  return Object.assign(run.timeline,show(...args,run));
};
for(const [tier,seconds] of [[30,5],[40,6],[50,8],[60,9]]) {
  for(const count of [10,50,100]) for(const joint of [false,true]){
    const test=arranged(crowdShow,count,tier,joint?'joint':'single');
    assert.equal(test.total,seconds*count/(joint?10:1));
    assert.equal(new Set(test.groups.flatMap(g=>g.names)).size,count);
    let done=0,wait=0;
    for(const group of test.groups){
      assert((done+group.names.length-1)*test.interval<=group.shown-1.23);
      const before=mixedProgress(test,group.shown-.01);
      assert.equal(before.thanked,done);
      done+=group.names.length;
      const after=mixedProgress(test,group.shown);
      assert.equal(after.thanked,done);
      assert(after.longest>=wait && after.waiting>=0);
      wait=after.longest;
    }
    assert.equal(mixedProgress(test,test.total).waiting,0);
    assert.equal(mixedProgress(test,0).thanked,0);
  }
}

for(const [tier,seconds,reveal] of [[30,5,1.91],[40,6,2.54],[50,8,3.97],[60,9,4.85]]) {
  for(const count of [1,2,3,4,5,6,10,13,50,100]){
    const test=arranged(crowdShow,count,tier,'smart'), [scene]=test.scenes;
    assert.equal(new Set(test.groups.flatMap(g=>g.names)).size,count);
    assert.equal(test.groups.length,Math.ceil(count/10));
    assert(Math.abs(mixedProgress(test,test.total).local-seconds)<1e-6);
    const exit=mixedProgress(test,departAt[tier]+scene.extra);
    assert(departAt[tier]>=scene.hold+.9 && departAt[tier]<seconds-.5);
    assert.equal(exit.group,test.groups.at(-1));
    assert(Math.abs(exit.local-departAt[tier])<1e-6,'name departure follows the final page');
    if(count===1)assert.equal(test.total,seconds);
    let longest=0;
    for(const [i,g] of test.groups.entries()){
      assert((g.first+g.names.length-1)*test.interval<=g.start+(i?0:reveal));
      if(i){
        assert(Math.abs(g.shown-test.groups[i-1].shown-2.5)<1e-6);
        for(const at of [g.start-.01,g.start,g.shown]) {
          assert(Math.abs(mixedProgress(test,at).local-scene.hold)<1e-6);
        }
      }
      const state=mixedProgress(test,g.shown);
      assert.equal(state.thanked,g.first+g.names.length);
      assert.equal(mixedProgress(test,g.shown-.01).thanked,g.first);
      assert(state.longest>=longest && state.longest<=25);
      longest=state.longest;
    }
    assert.equal(mixedProgress(test,test.total).waiting,0);
    assert.equal(mixedProgress(test,0).local,0);
  }
}

const mix=arranged(mixedShow,'original');
const byName=name=>mix.rounds.find(r=>r.name===name);
assert.equal(byName('栗子').spend,100);
assert.equal(byName('栗子').ready,5);
assert.equal(byName('南风').spend,500);
assert.equal(byName('云海').tier,50);
// The tree settles at 7.25 s, after the first flower lit its names at 6.14 s, so the whale goes first.
assert.deepEqual(Array.from(mix.scenes,s=>s.tier),[30,50,60,30,40]);
assert.deepEqual(Array.from(mix.scenes,s=>+s.start.toFixed(2)),[3,9.3,17.8,26.8,33.1]);
assert.equal(mix.groups[3].reason,'久候优先');
assert.equal(mix.groups[2].names[0],'月落星河');
assert.equal(new Set(mix.groups.flatMap(g=>g.names)).size,mix.count);
// The last six leave together: no next batch, and the reading time of the last smart page.
assert(Math.abs(mix.total-41.1)<1e-6);
const near=(a,b)=>Math.abs(a-b)<1e-6;
function checkShow(show){
  let lit=-Infinity;
  for(const [i,scene] of show.scenes.entries()){
    const last=scene.pages.at(-1), next=show.scenes[i+1];
    assert.equal(scene.linked,!!next && near(next.start,scene.end) && near(next.pages[0].picked,last.shown));
    for(const [k,g] of scene.pages.entries()){
      assert(g.names.length<={30:10,40:6,50:3,60:1}[g.tier] && (!k || g.tier!==60));
      // Nothing is picked before the batch in front of it is lit, or from rounds still open then.
      assert(g.picked>=lit && g.names.every(n=>show.rounds.find(r=>r.name===n).ready<=g.picked));
      assert(near(g.shown,scene.shown+2.5*k) && g.picked<=g.start);
      lit=g.shown;
      assert.equal(mixedProgress(show,g.start).group,g);
      assert.equal(mixedProgress(show,g.shown).group,g);
      if(k){
        // The scene waits on the lit frame while a page turns.
        for(const at of [g.start-.01,g.start,g.shown])assert(near(mixedProgress(show,at).local,scene.hold));
        assert(near(mixedProgress(show,g.start-.3).until,.3) && near(mixedProgress(show,g.start+.1).turn,.1));
      }
    }
    assert.equal(mixedProgress(show,scene.end-.01).group,last);
    const exit=mixedProgress(show,scene.start+scene.extra+departAt[scene.tier]);
    assert.equal(exit.group,last);
    assert(near(exit.local,departAt[scene.tier]),'name departure follows the final page');
    assert(exit.phase>0 || exit.phase<-.38,'name must disperse before the spiral takes over');
    assert(near(mixedProgress(show,scene.start+.2).phase,show.scenes[i-1]?.linked?.2:10));
  }
  assert.equal(mixedProgress(show,show.total).thanked,show.count);
  assert.equal(mixedProgress(show,show.total).waiting,0);
}
checkShow(mix);
// Thirteen flowers turn one page, the tree cuts in, eight butterflies turn one, and a lone whale is joined by two.
const relay=arranged(mixedShow,'relay');
checkShow(relay);
assert.deepEqual(Array.from(relay.scenes,s=>[s.tier,...s.pages.map(p=>p.names.length)]),[[30,10,3],[60,1],[40,6,2],[50,1,2]]);
assert.deepEqual(Array.from(relay.scenes,s=>s.linked),[true,true,false,false]);
assert.deepEqual(Array.from(relay.scenes,s=>+s.extra.toFixed(2)),[3.8,0,4.5,4.5]);
assert(relay.scenes[3].start-relay.scenes[2].end>1,'the whale opens a new run');
// A run that fails to start is taken back off the timeline it followed on, with a scene a batch told it meanwhile opened: the
// timeline is as it was, for the next run to keep the beat of the one played before.
const played=()=>{const run=arrange();run.begin(30,['花']);run.last();return run;};
for(const told of [[],[[60,['树']]]]){
  const run=played(), first=run.follow(40,['蝶'],.5);
  for(const [tier,names] of told)run.batch(tier,names);
  run.drop(first);
  assert.deepEqual(run.timeline,played().timeline);
}
assert.equal(mixedProgress(mix,2.99).waiting,0);
assert.equal(mixedProgress(mix,0).thanked,0);
const item={uid:1,name:'同名',spend:100,at:0};
const split=settle([{...item,tid:1},{...item,tid:1,at:1},{...item,uid:2},{...item,at:3},{...item,uid:3,spend:99}]);
assert.deepEqual(Array.from(split,r=>[r.uid,r.spend]),[[1,100],[2,100],[1,100]]);


// The next gift is unknown when each bar is started. All tier pairs share the same clock.
const musician=runInNewContext(source+'\nmusician');
// A scene by itself, linked into the one after it or closing.
const scene=(tier,start,extra=0,linked=false)=>({tier,start,end:start+lengths[tier]+extra,shown:start+reveals[tier]+1.23,extra,linked});
for(const tier of [30,40,50,60]){
  for(const next of [30,40,50,60]){
    const a=scene(tier,0,1.3,true), b=scene(next,a.end), enter=musician();
    const opening=enter(a), follow=enter(b);
    assert(Math.max(...opening.map(n=>n.at+n.length))>=Math.min(...follow.map(n=>n.at)),
      'silent cut '+tier+' to '+next);
    // A long decay alone can mask a missing beat in the score.
    const notesAtCut=opening.concat(follow);
    const beat=.625;
    for(let t=.12;t<b.start+beat;t+=beat){
      if(t>=b.start-2*beat)assert(notesAtCut.some(n=>Math.abs(n.at-t)<.04 && ['key','harp','cello'].includes(n.part)),
        'missed beat '+t+' in '+tier+' to '+next);
    }
    for(const [group,notes] of [[a,opening],[b,follow]]){
      assert(notes.length>0);
      assert(notes.every(n=>n.at>=group.start && n.at<group.end && n.gain>0 && n.length>0 && Math.abs(n.pan)<=1));
      const bass=notes.filter(n=>n.part==='cello' && n.key<=45);
      assert(bass.length && bass.every(n=>Math.abs((n.at-.12)/2.5-Math.round((n.at-.12)/2.5))<1e-6));
    }
  }
}
// Each scene linked into the next, the last one closing.
function sequenceOf(tiers){
  const groups=[];
  for(const [i,tier] of tiers.entries())groups.push(scene(tier,groups.at(-1)?.end??0,extraTime[tier],i+1<tiers.length));
  return groups;
}
// The whale, tree and last flower used to put a pluck 70–105 ms from the piano.
for(const order of [[30,60,50,40,30],[50,60,30,40,30]]){
  const groups=sequenceOf(order), enter=musician();
  for(const group of groups){
    const notes=enter(group);
    for(const n of notes){
      if(n.part!=='harp' && n.part!=='bell')continue;
      const t=n.at-group.start;
      if(group.tier===60 && (t<1.25 || t>3))continue;
      const halfBeats=(n.at-.12)/.3125;
      assert(Math.abs(halfBeats-Math.round(halfBeats))<1e-6,
        'off-beat '+group.tier+' '+n.part+' at '+t+' in '+order);
    }
  }
}
const moonTree=sequenceOf([40,60,30,30,50]);
const treeStart=moonTree.map(musician())[1];
const pluck=treeStart.find(n=>n.part==='harp' && n.key===62);
assert(!treeStart.some(n=>n.part==='key' && Math.abs(n.at-pluck.at)<.13),'double attack on the water');
assert(treeStart.some(n=>n.part==='cello' && Math.abs(n.at-pluck.at)<.13),'lost the downbeat');
for(const order of [[30,30,50,60,40],[30,30,60,50,40]]){
  const groups=sequenceOf(order), moon=groups.map(musician()).at(-1);
  const wing=moon.find(n=>n.part==='harp' && n.key===66);
  assert(!moon.some(n=>n.part==='string' && Math.abs(n.key-wing.key)===1 && n.at<wing.at && n.at+n.length>wing.at),
    'semitone against the first wing');
}
const whaleMoon=sequenceOf([50,40]);
const whale=musician()(whaleMoon[0]);
assert(whale.some(n=>n.part==='cello' && n.key===50 && n.at+n.length>whaleMoon[1].start+.8),
  'the whale should still be singing under the first wing');
// Each solo has its own lead at the reveal, even with the same pulse underneath.
for(const [tier,part,key] of [[30,'key',74],[40,'harp',76],[50,'key',69],[60,'key',81]]){
  const one=scene(tier,0), notes=musician()(one);
  assert(notes.some(n=>n.part===part && n.key===key && Math.abs(n.at-one.shown)<.16 && n.gain>.25));
}
// Holding the page extends accompaniment alone, including when the fireworks have already fired.
for(const [tier,part,key,times] of [[30,'harp',81,[2.3075]],[40,'silk',66,[2.68]],[40,'silk',64,[2.98]],[50,'bell',81,[4.495]]]){
  const notes=musician()(scene(tier,0,23.75,true));
  assert.deepEqual(Array.from(notes.filter(n=>n.part===part && n.key===key),n=>n.at),times);
  assert(!notes.some(n=>n.part==='burst' || n.part==='embers'),'reserve the boom for the tree');
}
const long=musician()(scene(60,0,23.75,true));
const finale=notes=>Array.from(notes.filter(n=>n.part==='burst' || n.part==='embers'),n=>[n.part,n.at]);
assert.deepEqual(finale(long),[['burst',6.57],['embers',6.79]]);
assert.deepEqual(Array.from(long.filter(n=>n.part==='bell'),n=>n.at),[4.15,8.56+23.75]);
assert.equal(long.filter(n=>n.part==='key' && n.gain>.3).length,1);
const ringing=long.filter(n=>n.at<=4 && n.at+n.length>4);
assert.deepEqual(Array.from(ringing,n=>n.part),['harp'],'leave only the last pluck before the star');
assert(long.some(n=>n.part==='key' && n.at>15 && n.key>=69),'missing melody during long hold');
const butterfly=musician()(scene(40,0,0,true)).filter(n=>n.at<2.3 && n.part==='harp');
assert(butterfly.some(n=>n.pan>.25) && butterfly.some(n=>n.pan<-.25),'butterflies cross the stereo field');
const flowers=mix.scenes.map(musician()).filter((_,i)=>mix.scenes[i].tier===30);
const melody=notes=>Array.from(notes.filter(n=>n.part==='key' && n.gain>=.2 && n.key>=69),n=>n.key);
assert.deepEqual(melody(flowers[0]),[69,74,74]);
assert.deepEqual(melody(flowers[1]),[76,74,69]);
const peaks=arranged(mixedShow,'peaks');
assert.deepEqual(Array.from(peaks.scenes,s=>s.tier),[60,60,60,30]);
checkShow(peaks);
assert(peaks.scenes.slice(0,3).every(s=>s.linked));
const repeated=peaks.scenes.flatMap(musician());
assert.deepEqual(finale(repeated),[['burst',3+6.57],['embers',3+6.79]]);
const pause=arranged(mixedShow,'pause');
checkShow(pause);
assert.deepEqual(Array.from(pause.scenes,s=>s.linked),[false,false,true,false]);
for(const [i,gap] of [[1,1.2],[2,5]]){
  const prev=pause.scenes[i-1], next=pause.scenes[i];
  assert(Math.abs(next.start-prev.end-gap)<1e-6);
  const waiting=mixedProgress(pause,next.start-.01);
  assert(waiting.idle && Math.abs(waiting.local-lengths[prev.tier])<1e-6);
  assert(!mixedProgress(pause,next.start).idle);
}
const resume=pause.scenes.map(musician());
// The first butterfly has cadenced, yet a whale 1.2 s later still enters on its beat.
assert(resume[0].some(n=>n.part==='harp' && n.key===66 && near(n.at,3+5.12)));
assert(near(resume[1].find(n=>n.part==='cello' && n.key<=45).at,10.62));
assert.equal(resume[2].find(n=>n.part==='cello' && n.key<=45).at,pause.scenes[2].start+.12);
const shuffled=arranged(mixedShow,'shuffle');
assert.deepEqual(Array.from(shuffled.groups,g=>g.tier).sort(),[30,30,40,50,60]);
checkShow(shuffled);
// Two flowers in a row share one scene. Every other neighbour is joined by stardust.
assert(shuffled.scenes.slice(0,-1).every(s=>s.linked) && shuffled.scenes.every(s=>s.pages.length===1 || s.tier===30));
for(let i=0;i<200;i++){
  const any=arranged(mixedShow,'shuffle');
  assert(any.scenes.slice(0,-1).every(s=>s.linked) && any.groups.length===5);
}
assert.equal(mixedProgress(shuffled,shuffled.total).thanked,5);

if(process.argv.includes('--browser')){
  const driver=fileURLToPath(new URL('../desktop-pet/tools/cdp-eval.mjs',import.meta.url));
  const url=new URL('index.html#mix',import.meta.url).href;
  const sequence=sequenceOf([50,40,60,30,30]);
  const probe=`(async()=>{
    run(false);
    const check=(ok,msg)=>{if(!ok)throw Error(msg)};
    const tail=instruments.embers[0].bank;
    for(let side=0;side<2;side++){
      const samples=tail.getChannelData(side);
      check(samples.every(Number.isFinite) && samples.subarray(tail.sampleRate).some(v=>Math.abs(v)>.01),
        'missing crackle tail '+side);
    }
    // Two flowers after whale, butterflies and tree used to dip below -49 dBFS.
    const groups=${JSON.stringify(sequence)};
    const rateHz=24000, cut=groups.at(-1).start;
    const ctx=new OfflineAudioContext(2,rateHz*2,rateHz);
    concert(ctx,groups,{offset:cut-1}).advance(cut+1);
    const audio=await ctx.startRendering();
    for(let i=rateHz/2;i<rateHz*1.5;i+=rateHz/10){
      let power=0;
      for(let c=0;c<2;c++)for(const x of audio.getChannelData(c).subarray(i,i+rateHz/10))power+=x*x;
      check(power/(rateHz/5)>10**(-43/10),'quiet flower cut '+i);
    }
    // A flower opening a run 0.1 s after a tree's has ended plays its own first note 0.31 s in: until then the tree's last
    // bell, which would ring on for a second yet, is not heard again.
    const runs=arrange();
    runs.begin(60,['树']);runs.last();
    const later=runs.follow(30,['花'],.1).scene.start;
    runs.last();
    const quiet=new OfflineAudioContext(2,rateHz/4,rateHz);
    concert(quiet,runs.timeline.scenes,{offset:later}).advance(later);
    const opening=await quiet.startRendering();
    for(let c=0;c<2;c++)check(opening.getChannelData(c).every(x=>x===0),'the tree rings again in the flower after it');
    const rate=$('#frameRate');
    check(rate.value==='30','default fps');
    // Pausing, seeking and reaching the last frame must leave both loops asleep.
    const queued=new Map();
    let id=0;
    window.requestAnimationFrame=f=>{queued.set(++id,f);return id};
    window.cancelAnimationFrame=i=>queued.delete(i);
    const idle=()=>!playing && !queued.size && !PIXI.Ticker.system.started;
    check(idle(),'initial pause');
    run(true);run(true);
    check(PIXI.Ticker.system.started && [...queued.values()].filter(f=>f===tick).length===1,'duplicate playback loop');
    $('#seek').value=timeline.total-.1;
    $('#seek').oninput({target:$('#seek')});
    check(idle(),'seek while playing');
    run(true);
    tick(then+200);
    check(idle() && elapsed===timeline.total,'mixed completion');
    $('#replay').click();
    check(playing && elapsed===0 && [...queued.values()].includes(tick),'replay after completion');
    run(false);
    check(idle(),'manual pause');
    // A quick replay must cancel the pending suspension from the previous fade.
    const settleAudio=()=>new Promise(resolve=>setTimeout(resolve,150));
    $('#sound').click();
    run(true);run(false);run(true);
    await settleAudio();
    check(sound.state==='running' && band,'audio lost on replay');
    run(false);
    await settleAudio();
    check(sound.state==='suspended' && !band,'audio clock still running');
    run(true);
    await settleAudio();
    check(sound.state==='running' && band,'audio did not resume');
    $('#sound').click();
    run(false);
    // Drive a second at 120 Hz, counting actual renders and checking the playhead.
    window.requestAnimationFrame=()=>{};
    const render=paint;
    for(const target of [30,60]){
      let draws=0;
      paint=t=>{draws++;elapsed=t};
      rate.value=String(target);rate.onchange();
      run(true);then=1000;elapsed=0;
      for(let i=0;i<120;i++)tick(1000+i*1000/120);
      check(draws===target && Math.abs(elapsed-(1-1/target))<.001,'cadence '+target);
      run(false);
    }
    // A clock slightly faster than 60 Hz used to produce alternating 50/16 ms gaps.
    rate.value='30';rate.onchange();
    let previous;
    paint=t=>{if(previous)check(Math.abs(t-previous-1/30)<.001,'uneven frames');previous=elapsed=t};
    run(true);then=1000;elapsed=0;
    for(let i=0;i<1800;i++)tick(1000+Math.round(i*10000/60.002)/10);
    run(false);
    paint=render;
    const thumb=document.createElement('canvas');
    thumb.width=192;thumb.height=108;
    const g=thumb.getContext('2d',{willReadFrequently:true});
    const shot=at=>{
      paint(at);
      g.drawImage(canvas,0,0,192,108);
      check(!app.renderer.gl.getError(),'WebGL error at '+at);
      return thumb.toDataURL();
    };
    for(const [value,at] of [[30,2.84],[40,3.76],[50,5.33],[60,4.24],[60,4.96],[60,6.62],[60,7.23]]){
      choose(value,0);run(false);
      const first=shot(at);
      check(shot(at+.42)!==first && shot(at)===first,'frozen or stale effect '+value+' at '+at);
    }
    // The second page of names must not relight the lake or replay the explosion.
    const lake=at=>{
      shot(at);
      const pixels=g.getImageData(46,91,100,8).data;
      let red=0;
      for(let i=0;i<pixels.length;i+=4)red+=pixels[i];
      return red;
    };
    choose(60,100);run(false);
    const flash=lake(6.62);
    check(flash>1.5*lake(6.44) && flash>1.5*lake(9.12),'missing or repeated reflection');
    const curtain=scenes[60].layer.children.find(c=>c.shader?.resources?.sky);
    const glow=at=>{
      paint(at);
      return curtain.visible?curtain.shader.resources.sky.uniforms.uGlow:0;
    };
    const full=glow(4.85);
    check(full>0 && glow(6.3)===full,'aurora faded before the main burst');
    for(const at of [6.54,7.5])check(Math.abs(glow(at)/full-.3)<.001,'aurora during burst '+at);
    check(glow(8)===full && glow(timeline.total-1)===full && glow(timeline.total-.4)===0,
      'aurora must stay until the last page departs');
    choose(60,0);run(false);
    check(glow(8)===full && glow(8.3)<full && glow(8.3)>0 && glow(8.6)===0,'solo aurora exit');
    const snapshot=()=>[paper.toDataURL(),...nib,...perch].join();
    for(const value of [30,40,50,60]){
      choose(value,100);
      const first=snapshot(), next=timeline.groups[1].start;
      for(let i=0;i<16;i++)paint(1+i/30);
      check(upcoming.span>0 && snapshot()===first,'draft changed visible page '+value);
      paint(next);
      const second=snapshot();
      check(second!==first,'stale name '+value);
      paint(0);paint(next);
      check(snapshot()===second,'seek differs from prepared page '+value);
    }
    for(const value of [30,40,50,60]){
      choose(value,0);run(false);
      const at=reveals[value]+1.3, wide=shot(at);
      $('[data-view=tall]').click();
      check(canvas.width===1080 && canvas.height===1920 && elapsed===at && !playing,'portrait switch '+value);
      const tall=shot(at);
      check(tall!==wide && shot(at+.26)!==tall && shot(at)===tall,'portrait seek '+value);
      $('[data-view=wide]').click();
      check(canvas.width===1920 && canvas.height===1080 && shot(at)===wide,'landscape restore '+value);
    }
    // Isolate the two caption layers from the moving sky, including the blank between names.
    for(const tall of [false,true]){
      setView(tall);
      for(const value of [30,40,50,60])for(const count of [11,13]){
        choose(value,count);run(false);
        const next=timeline.groups[1], top=Math.round(pageBox[0]), height=pageBox[1];
        const bands=at=>{
          paint(at);
          scenes[value].layer.visible=false;
          caption.visible=false;
          app.render();
          const strip=(y,h)=>{
            g.clearRect(0,0,192,108);
            g.drawImage(canvas,0,top+y,canvas.width,h,0,0,192,54);
            // Compare glyph coverage independently of the travelling highlight.
            const pixels=g.getImageData(0,0,192,54).data;
            return pixels.filter((_,i)=>i%4===3).join();
          };
          const above=strip(39,50), below=strip(282+height,47);
          caption.visible=true;
          trim.visible=false;
          app.render();
          trim.visible=true;
          scenes[value].layer.visible=true;
          return [above,below,strip(110,154+height)];
        };
        const blank=bands(0), first=bands(next.start-.6);
        check(first.every((v,i)=>v!==blank[i]),'missing first caption '+value);
        for(const at of [next.start-.1,next.start,next.shown+.6]){
          const [above,below,names]=bands(at);
          check(above===first[0] && below===first[1],'trim changed '+[tall,value,count,at]);
          if(at===next.start)check(names===blank[2],'old names remained');
          if(at>next.shown)check(names!==first[2] && names!==blank[2],'missing replacement names');
        }
        check(bands(timeline.total).every((v,i)=>v===blank[i]),'caption remained at exit');
      }
    }
    choose(30,'mix');run(false);
    const show=timeline;
    paint(timeline.groups[0].shown+.15);
    $('[data-view=tall]').click();
    check(timeline===show && pageBox[1]===360,'lost mixed playback or five-row layout');
    const pixels=paper.getContext('2d').getImageData(0,0,paper.width,paper.height).data;
    for(let row=0;row<5;row++)for(const x of [504,976]){
      let visible=0;
      for(let y=157+90*row;y<223+90*row;y++)for(let col=x-160;col<x+160;col++)
        if(pixels[4*(y*paper.width+col)+3]>200)visible++;
      check(visible>300,'missing name '+row+' '+x);
    }
    for(const part of timeline.groups)shot(part.shown);
    check(group===timeline.groups.at(-1) && timeline===show,'portrait mixed scene');
    // Later batches are unknown while a page is lit: the fixed lines are rewritten only once a lone name is joined.
    $('#scenario').value='relay';choose(30,'mix');run(false);
    const fixed=trim.shader.resources.ink.uniforms;
    const turn=(scene,kept)=>{
      const [a,b]=scene.pages;
      shot(a.shown+.3);
      const before=trimKey;
      shot(b.start-.05);
      check(trim.visible && fixed.uFade===(kept?0:1),'banner fade '+scene.tier);
      shot(b.shown+.3);
      check((trimKey===before)===kept && fixed.uFade===0,'banner rewrite '+scene.tier);
    };
    turn(timeline.scenes[0],true);
    turn(timeline.scenes[3],false);
    return 'ok';
  })().catch(e=>e.stack)`;
  assert.equal(JSON.parse(execFileSync(process.execPath,[driver,url,'4000',probe,'','--autoplay-policy=no-user-gesture-required'],{encoding:'utf8'})),'ok');
}
