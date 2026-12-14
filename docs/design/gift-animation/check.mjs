// node docs/design/gift-animation/check.mjs
import assert from 'node:assert/strict';
import {readFileSync} from 'node:fs';
import {runInNewContext} from 'node:vm';

const source=['ocean','garden','tree','score'].map(name=>readFileSync(new URL(name+'.js',import.meta.url),'utf8')).join('\n');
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
for(const [tier,duration,scene] of [[30,5,'flowers'],[40,6,'moonlight'],[60,9,'wishingTree']]) {
  const add=(count,sample)=>{
    assert(count>0);
    for(let i=0;i<count;i++) {
      const point=sample(i);
      assert(point.length===5 && point.every(Number.isFinite),tier+' invalid particle '+i);
    }
  };
  const pcm=runInNewContext(source+'\n'+scene+'(add); soundtrack()', {tier,duration,add});
  assert.equal(pcm.length,44100*duration);
  assert(pcm.some(x=>Math.abs(x)>.01));
  assert(pcm.every(x=>Math.abs(x)<1));
}

const {simulation,progress}=runInNewContext(readFileSync(new URL('crowds.js',import.meta.url),'utf8')+'\n({simulation,progress})');
for(const [seconds,reveal] of [[5,1.91],[6,2.54],[8,3.97],[9,4.85]]) {
  for(const count of [10,50,100]) for(const joint of [false,true]){
    const test=simulation(count,joint?'joint':'single',seconds,reveal);
    assert.equal(test.total,seconds*count/(joint?10:1));
    assert.equal(new Set(test.groups.flatMap(g=>g.names)).size,count);
    let done=0,wait=0;
    for(const group of test.groups){
      assert((done+group.names.length-1)*test.interval<=group.shown-1.23);
      const before=progress(test,group.shown-.01);
      assert.equal(before.thanked,done);
      done+=group.names.length;
      const after=progress(test,group.shown);
      assert.equal(after.thanked,done);
      assert(after.longest>=wait && after.waiting>=0);
      wait=after.longest;
    }
    assert.equal(progress(test,test.total).waiting,0);
    assert.equal(progress(test,0).thanked,0);
  }
}

for(const [seconds,reveal] of [[5,1.91],[6,2.54],[8,3.97],[9,4.85]]) {
  for(const count of [1,2,3,4,5,6,10,13,50,100]){
    const test=simulation(count,'smart',seconds,reveal);
    assert.equal(new Set(test.groups.flatMap(g=>g.names)).size,count);
    assert.equal(test.groups.length,Math.ceil(count/10));
    assert(Math.abs(progress(test,test.total).local-seconds)<1e-6);
    if(count===1)assert.equal(test.total,seconds);
    let longest=0;
    for(const [i,g] of test.groups.entries()){
      assert((g.first+g.names.length-1)*test.interval<=g.start+(i?0:reveal));
      if(i){
        assert(Math.abs(g.shown-test.groups[i-1].shown-2.5)<1e-6);
        for(const at of [g.start-.01,g.start,g.shown]) {
          assert(Math.abs(progress(test,at).local-test.hold)<1e-6);
        }
      }
      const state=progress(test,g.shown);
      assert.equal(state.thanked,g.first+g.names.length);
      assert.equal(progress(test,g.shown-.01).thanked,g.first);
      assert(state.longest>=longest && state.longest<=25);
      longest=state.longest;
    }
    assert.equal(progress(test,test.total).waiting,0);
    assert.equal(progress(test,0).local,0);
  }
}

const sustain=runInNewContext(source+'\nsustain',{AudioBuffer:class {
  constructor({length}){this.pcm=new Float32Array(length);}
  getChannelData(){return this.pcm;}
}});
for(const [seconds,hold] of [[5,3.14],[6,3.77],[8,5.2],[9,6.08]]){
  const pcm=Float32Array.from({length:seconds*1000},(_,i)=>Math.sin(i*.031));
  for(const extra of [1.25,4.5,23.75]) {
    const out=sustain({sampleRate:1000,getChannelData:()=>pcm},{hold,extra}).pcm;
    assert.equal(out.length,(seconds+extra)*1000);
    assert(out.every((v,i)=>Number.isFinite(v)&&(!i||Math.abs(v-out[i-1])<.04)));
    assert.equal(out.at(-1),pcm.at(-1));
  }
}

const {settle,mixedShow,mixedProgress}=runInNewContext(readFileSync(new URL('mixed.js',import.meta.url),'utf8')+
  '\n({settle,mixedShow,mixedProgress})');
const mix=mixedShow({30:5,40:6,50:8,60:9},{30:1.91,40:2.54,50:3.97,60:4.85});
const byName=name=>mix.rounds.find(r=>r.name===name);
assert.equal(byName('栗子').spend,100);
assert.equal(byName('栗子').ready,5);
assert.equal(byName('南风').spend,500);
assert.equal(byName('云海').tier,50);
assert.deepEqual(Array.from(mix.groups,g=>g.tier),[30,60,50,30,40]);
assert.equal(mix.groups[3].reason,'久候优先');
assert.equal(mix.groups[1].names[0],'月落星河');
assert.equal(new Set(mix.groups.flatMap(g=>g.names)).size,mix.count);
for(const g of mix.groups){
  assert(g.names.length<={30:10,40:6,50:3,60:1}[g.tier]);
  assert(g.names.every(n=>byName(n).tier===g.tier && byName(n).ready<=g.start));
  assert.equal(mixedProgress(mix,g.start).group,g);
  assert.equal(mixedProgress(mix,g.end-.01).group,g);
}
assert.equal(mixedProgress(mix,2.99).waiting,0);
assert.equal(mixedProgress(mix,mix.total).thanked,mix.count);
assert.equal(mixedProgress(mix,mix.total).waiting,0);
assert.equal(mixedProgress(mix,0).thanked,0);
const item={uid:1,name:'同名',spend:100,at:0};
const split=settle([{...item,tid:1},{...item,tid:1,at:1},{...item,uid:2},{...item,at:3},{...item,uid:3,spend:99}]);
assert.deepEqual(Array.from(split,r=>[r.uid,r.spend]),[[1,100],[2,100],[1,100]]);
