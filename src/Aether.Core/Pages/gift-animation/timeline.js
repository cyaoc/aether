// A run's timeline: its scenes, the 一批 each one lights, and where the run is at a moment. The gift animation page adds each
// batch as Core picks it; the design package's demo hands over its whole replay the same way before it plays. Loaded after
// ocean.js and before player.js; it touches no page, so check.mjs runs it in Node.
const lengths={30:5,40:6,50:8,60:9};
// Seconds a linked scene holds its names before the stardust takes over.
const extraTime={30:1.3,40:1,50:.5,60:0};
// Seconds the opening title takes to write, from the scene's reveal.
const titleTime=1.23;

// A scene of this tier from start, before its first batch.
function openScene(tier,start){
  const hold=reveals[tier]+titleTime;
  return {tier,start,hold,shown:start+hold,pages:[]};
}

// A later batch is lit 2.5 s after the one before: it turns in over the last 0.4 s, the names before it scattering into
// stardust over the 0.55 s before that.
const turnEvery=2.5, turnFor=.4, scatterFor=.55;

// The rows a batch of this many names takes in portrait: one each up to three, two columns from four.
const rowsOf=count=>count<=3?count:Math.ceil(count/2);

// The scene's next batch: the first is lit with the scene's title, each later one turnEvery after the one before. Later
// batches are unknown while one is lit, so the fixed lines over its names follow the batches so far, which each batch keeps as
// it is added, for no frame to go through them again: whether any has several names (joint), the most rows any takes in
// portrait, and the batch those lines were last rewritten with, as their wording changes (rewrote) and, in portrait, as their
// height does too (rewroteTall).
function addPage(scene,names){
  const first=scene.pages.reduce((n,p)=>n+p.names.length,0), before=scene.pages.at(-1);
  const shown=before?before.shown+turnEvery:scene.shown;
  const joint=names.length>1 || !!before?.joint, rows=Math.max(rowsOf(names.length),before?.rows??1);
  const page={tier:scene.tier,scene,first,shown,start:first?shown-turnFor:scene.start,names,index:scene.pages.length,joint,rows};
  page.rewrote=before?.joint===joint?before.rewrote:page;
  page.rewroteTall=before?.joint===joint && before.rows===rows?before.rewroteTall:page;
  scene.pages.push(page);
  return page;
}

// Ends the scene after its last batch, linked into the next scene's stardust or left to finish on its own, its names staying
// `tail` seconds longer than in the solo.
function closeScene(scene,linked,tail){
  const last=scene.pages.at(-1), people=last.first+last.names.length;
  scene.linked=linked;
  // A lone name leaves as in the solo. Several names stay as long as the last smart page.
  tail??=linked?extraTime[scene.tier]:people===1?0:last.names.length<=6?2:1.25;
  scene.extra=last.shown-scene.shown+tail;
  scene.end=scene.start+lengths[scene.tier]+scene.extra;
}

// A timeline arranged batch by batch, as Core tells the gift animation page each batch once the one before is lit, and the
// demo tells them in Core's place: the player draws what this arranges, and check.mjs reads it in Node. begin opens the run
// with its scene `at` seconds in; follow opens a later run `gap` seconds after the timeline's end; batch adds a later batch,
// turning the page in the scene of its 送礼档 or opening a scene of its own from the stardust, as a 星愿之树 always does; turn
// adds one to the scene playing whatever its 送礼档, for the demo's same-tier stress test; last says nothing follows, its names
// staying as Core's do or `tail` seconds longer than in the solo, as the stress test's whole scenes do none; drop takes back a
// run that failed to start from its first batch's page, with all added after it. A scene stays open while its last batch may
// not be the last, and each batch's page says when its names are lit. A run's first scene is marked as opening it: its music
// sounds nothing of the runs before (concert in score.js).
function arrange(){
  const timeline={scenes:[],groups:[],rounds:[],total:0};
  function open(tier,start){
    const scene=openScene(tier,start);
    timeline.scenes.push(scene);
    return scene;
  }
  function openRun(tier,start,names){
    const scene=open(tier,start);
    scene.opening=true;
    return light(scene,names);
  }
  function light(scene,names){
    const page=addPage(scene,names);
    closeScene(scene,false);
    scene.open=true;
    timeline.groups.push(page);
    timeline.total=scene.end;
    return page;
  }
  return {
    timeline,
    begin:(tier,names,at=0)=>openRun(tier,at,names),
    follow:(tier,names,gap)=>openRun(tier,timeline.total+gap,names),
    turn:names=>light(timeline.scenes.at(-1),names),
    batch(tier,names){
      const scene=timeline.scenes.at(-1);
      if(tier===scene.tier && tier!==60)return light(scene,names);
      closeScene(scene,true);
      scene.open=false;
      return light(open(tier,scene.end),names);
    },
    last(tail){
      const scene=timeline.scenes.at(-1);
      closeScene(scene,false,tail);
      scene.open=false;
      timeline.total=scene.end;
    },
    drop(page){
      timeline.scenes.splice(timeline.scenes.indexOf(page.scene));
      timeline.groups.splice(timeline.groups.indexOf(page));
      timeline.total=timeline.scenes.at(-1).end;
    },
  };
}

// How far a timeline plays for now. A scene still open has lit its last batch, or will, without Core's answer to it: it plays
// no further than where that batch's names are still lit, to where they would leave if nothing follows or to where the next
// batch would begin to scatter them, whichever is first. Once the scene is closed the timeline plays to its end.
function playable({scenes,total}){
  const scene=scenes.at(-1);
  if(!scene.open)return total;
  return Math.min(scene.start+scene.extra+departAt[scene.tier],scene.pages.at(-1).shown+turnEvery-turnFor-scatterFor);
}

function mixedProgress(timeline,at){
  const {scenes,rounds}=timeline;
  const i=Math.max(0,scenes.findLastIndex(s=>s.start<=at));
  const scene=scenes[i], age=at-scene.start;
  const k=Math.max(0,scene.pages.findLastIndex(p=>p.start<=at));
  const group=scene.pages[k], later=scene.pages[k+1];
  const drift=Math.min(scene.extra,Math.max(0,age-scene.hold));
  const local=Math.min(scene.end-scene.start,Math.max(0,age))-drift;
  let thanked=0,waiting=0,longest=0;
  for(const r of rounds){
    if(r.first>at) continue;
    if(at>=r.shown) thanked++;
    else if(at>=r.ready) waiting++;
    longest=Math.max(longest,Math.min(at,r.shown)-r.first);
  }
  // Only a scene picked while the last one was lit gathers from its stardust. Any other opens on its own.
  const phase=scene.linked && scene.end-at<1.7 ? at-scene.end : scenes[i-1]?.linked?age:10;
  const idle=at<scene.start || at>=scene.end && i+1<scenes.length;
  return {group,local,drift,phase,idle,thanked,waiting,longest,
    turn:k?at-group.start:10,until:later?later.start-at:Infinity};
}
