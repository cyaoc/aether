// 96 BPM. Keep the pulse across arbitrary cuts. Each row voices one bar from the bass up.
const beat=.625;
// Seconds of silence after which the next scene starts a phrase of its own instead of keeping the beat.
const rest=3;
const tonic=[38,57,66,69];
const chords=[
  [38,57,64,66],[35,54,62,69],[43,59,66,69],[42,57,62,64],
  [40,55,62,66],[38,57,64,69],[43,59,62,66],[45,57,64,71],
  [42,57,64,69],[35,54,62,66],[43,55,62,71],tonic,
  [40,59,62,67],[42,57,64,69],[43,59,66,74],[45,57,62,64]
];

function musician(total=Infinity){
  let origin, end=-Infinity, lastPeak=-Infinity, lastTheme=-Infinity, warmth=0, before;
  return ({tier,start,shown,extra=0,end:until,linked=until<total})=>{
    // A scene played again as it grows starts from where the scene before it left the music.
    if(before?.start===start)[origin,end,lastPeak,lastTheme,warmth]=before.state;
    else before={start,state:[origin,end,lastPeak,lastTheme,warmth]};
    // Only a scene with nothing picked behind it cadences.
    const fresh=start-end>rest, closing=!linked;
    if(fresh){
      origin=start+.12;
      lastTheme=-Infinity;
      warmth=0;
    }
    const notes=[];
    const peak=tier===60 && start-lastPeak>=20;
    if(peak)lastPeak=start;
    function add(at,part,key,gain,length=3.3,pan=0){
      // Leave the harp ringing through the pause and clear a space for the departing star.
      if(peak && at<start+3)length=Math.min(length,start+3.97-at);
      if(closing && tier===60 && part!=='bell')length=Math.min(length,until-at);
      notes.push({at,part,key,gain,length,pan});
    }
    const cue=(t,...args)=>add(start+t,...args);
    const theme=shown-lastTheme>=10;
    if(theme)lastTheme=shown;
    const phrase=origin+Math.round((shown-origin)*2/beat)*beat/2;
    const sing=(step,...args)=>add(phrase+step*beat,...args);

    if(tier===30){
      // One piano phrase opens out, then folds back into the heart.
      cue(.31,'halo',74,.066,2.1,.12);
      sing(-4,'key',theme?69:76,.27);
      sing(-3.5,'harp',theme?71:74,.132,1.94,.2);
      sing(-2.5,'key',74,.28);
      sing(-2,'harp',theme?76:71,.164,2.4,.24);
      sing(-1.5,'harp',81,theme?.088:.05,1.63,-.19);
      if(theme)sing(-1,'key',78,.184,2.12,.1);
      sing(-.5,'harp',theme?76:69,.125,1.84,-.24);
      sing(0,'key',theme?74:69,theme?.34:.23);
      sing(.035,'key',66,.133,3.16,-.16);
      sing(1.5,'harp',theme?69:66,.184,2.25,.26);
      if(closing)cue(4.19+extra,'key',62,.16,1.5,-.12);
    }else if(tier===40){
      // Two wings answer from opposite sides, climbing towards the moon.
      cue(1.28,'silk',62,.008,1.5,-.39);
      sing(-5,'harp',66,.17,2.5,.32);
      sing(-4.5,'harp',69,.212,2.1,.18);
      sing(-4,'harp',74,.235,2.6,-.14);
      sing(-3,'harp',71,.22,2.2,-.44);
      sing(-2.5,'harp',74,.175,2.2,-.22);
      sing(-2,'harp',76,.206,2.4,.12);
      cue(2.68,'silk',66,.013,1.17,-.64);
      cue(2.98,'silk',64,.011,1.27,.18);
      sing(-1,'harp',theme?81:76,.178,2.13,.42);
      sing(-.5,'harp',theme?78:74,.146,1.94,.22);
      sing(0,'harp',theme?76:71,.29,2.76,-.17);
      sing(.5,'harp',74,.206,2.2,-.38);
      sing(1.5,'harp',69,.178,2.18,.31);
      if(closing)cue(5.12+extra,'harp',66,.15,1.7,.46);
    }else if(tier===50){
      // The cello crests with the whale. Let the high notes fall back into the sea.
      cue(.08,'tide',60,.058,3.35,-.15);
      cue(.14,'cello',50,.17,2.83,-.18);
      cue(1.58,'cello',57,.22,2.98,.12);
      cue(1.62,'halo',81,.074,2.35,.28);
      sing(-4,'string',74,.103,3.32,.16);
      sing(-3,'cello',59,.174,2.74,-.12);
      sing(-2,'key',theme?76:71,.206);
      cue(3.42,'silk',54,.031,1.52,-.55);
      sing(-1,'bell',81,theme?.073:.043,2.47,-.48);
      sing(-.5,'harp',86,.087,2.12,-.14);
      sing(0,'key',69,.268,3.4,.12);
      // Rings on into a scene that follows: the page holds it until it hears whether one does.
      sing(.035,'cello',50,.141,linked?4.45:2.63,-.14);
      notes.at(-1).answer=true;
      sing(1.5,'key',66,.19,2.7,-.16);
      sing(2,'harp',64,.149,2.15,.23);
      cue(5.7+extra,'tide',63,.047,2.27,.17);
      if(closing)cue(6.92+extra,'key',62,.173,2.1);
    }else{
      cue(.54,'harp',62,.17,2.3,-.19);
      cue(1.67,'silk',55,.009,2.45,.18);
      if(peak){
        cue(1.25,'string',69,.12,2.88,-.13);
        sing(-7,'harp',66,.14,2.55,-.32);
        sing(-6,'harp',69,.18,2.25,.24);
        cue(3.15,'harp',74,.195,1.72,-.14);
        cue(4.15,'bell',81,.094,2.5,.16);
        cue(4.15,'key',62,.235,3.1,-.1);
        cue(4.18,'cello',50,.15,3.25,.16);
        cue(4.15,'string',74,.128,3.31,-.23);
        cue(6.02,'silk',63,.048,.93,.18);
        cue(6.57,'burst',58,.18,1.88);
        cue(6.79,'embers',60,.14,1.86);
      }else{
        sing(-6,'harp',69,.147,2.31,.27);
        cue(4.15,'harp',74,.16,2.32,-.25);
      }
      if(theme)sing(-1.5,'key',76,.23);
      sing(-1,'harp',78,peak?.187:.12,2.4,.24);
      sing(0,'key',peak?81:74,peak?.33:.218,3.4);
      sing(.04,'harp',69,.197,3.16,-.16);
      if(peak)sing(1.5,'key',78,.194,2.8,-.13);
      sing(2,'harp',76,.156,2.4,.23);
      // Let the star bridge to the next entrance even if its first note falls off the downbeat.
      cue(8.56+extra,'bell',74,peak?.125:.063,1.78,.21);
    }

    // A single left hand carries the beat through cuts. Only the final scene cadences.
    const accents=notes.filter(n=>['harp','key','bell'].includes(n.part));
    const target=peak?1:tier===60?.65:tier===50?.57:tier===40?.27:.15;
    warmth*=Math.exp(-Math.max(0,start-end)/3);
    for(let i=Math.ceil((start-origin)/beat);origin+i*beat<until;i++){
      const at=origin+i*beat, b=Math.floor(i/4), step=i%4;
      const remaining=until-at;
      const bridge=(!closing && remaining<=2.5) || (!fresh && at-start<1.25);
      const handoff=(linked && remaining<=2.5) || (start-end<.001 && at-start<1.25);
      let chord=chords[b%chords.length];
      if(b===0 && tier===30)chord=chords[2]; // Gmaj9 opens into D.
      if(b===0 && tier===40)chord=chords[1]; // Moonlight starts in B minor.
      if(closing && remaining+step*beat<=2.5)chord=tonic;
      const [bass,mid,high,top]=chord;
      const intensity=at>shown+1.5?.18:target;
      warmth+=(intensity-warmth)*(intensity>warmth?.54:.16);
      if((closing && remaining<1) || (peak && at-start>2.94 && at-start<4.52))continue;
      // Keep the bass pulse, but let a nearby solo attack take the plucked beat.
      const attack=step===1?at+.018:at;
      const crowded=handoff && accents.some(n=>{
        const gap=Math.abs(n.at-attack);
        return gap>.025 && gap<.13;
      });
      if(step===0){
        if(i===0 && tier===30)add(at,'key',62,.205,2.95,-.11);
        if(i===0 && tier===40)add(at,'harp',74,.152,2.8,.4);
        if(i>0 && !crowded)add(at,'key',bass+12,bridge?.147:.179,3.24,-.12);
        add(at,'cello',bass,.031+.112*warmth,3.85,.18);
        add(at+.03,'string',high,.039+.098*warmth,4.18,-.21);
        const clash=handoff && accents.some(n=>Math.abs(n.key-top)===1 && n.at>=at && n.at<at+2*beat);
        if(warmth>.4 && !clash)add(at+.06,'string',top,.069*warmth,3.74,.26);
      }
      if(bridge){
        if(step===1)add(attack,'key',mid,crowded?.042:.137,2.8,-.19);
        if(step===2)add(at,'harp',b%2?top:high,crowded?.05:.162,2.7,.23);
        if(step===3)add(at,'key',b%2?high:mid,crowded?.042:.138,2.65,-.08);
        continue;
      }
      if(step===1 && b%3!==1 && mid!==bass+12)add(at+.018,'key',mid,.118,2.8,-.19);
      if(at<phrase+2.65*beat || until-at<1.15)continue;
      if(step===2 && b%2===1)add(at,'harp',top,.165,3.18,.25);
      if(step===3 && b%4===2)add(at,'key',high+12,.138);
      if(step===1 && b%4===0){
        add(at,'key',74,.184);
        add(at+.48*beat,'harp',76,.116,2.6,.22);
      }
    }
    end=until;
    return notes;
  };
}

// The offline atlas contains five seconds per key, including each instrument's room tail.
const instruments={};
async function loadInstruments(){
  const bytes=Uint8Array.from(atob(instrumentAudio),c=>c.charCodeAt(0));
  const bank=await new OfflineAudioContext(2,1,44100).decodeAudioData(bytes.buffer);
  let offset=0;
  for(const [part,keys] of Object.entries(instrumentKeys)){
    instruments[part]=keys.map(key=>{
      const sample={bank,key,offset};
      offset+=5;
      return sample;
    });
  }
  // Bake the scattered crackles and two distant reflections once, so seeking replays the same tail.
  const rate=bank.sampleRate, tail=new AudioBuffer({numberOfChannels:2,length:rate*2,sampleRate:rate});
  const noise=seeded(319);
  for(let side=0;side<2;side++){
    const out=tail.getChannelData(side);
    const boom=bank.getChannelData(side).subarray(Math.round(instruments.burst[0].offset*rate));
    for(const [delay,gain] of [[.038*side,.42],[.37-.06*side,.19]]){
      const start=Math.round(rate*delay);
      for(let i=start;i<out.length;i++)out[i]+=boom[i-start]*gain;
    }
    for(let j=0;j<94;j++){
      const start=Math.floor(rate*(.09+1.43*noise())), gain=.09+.32*noise()**3;
      const decay=.982+.015*noise();
      let low=0;
      for(let i=0,a=gain;a>.001;i++,a*=decay){
        low+=.41*(noise()-.5-low);
        out[start+i]+=a*low;
      }
    }
  }
  instruments.embers=[{bank:tail,key:60,offset:0}];
}

// What tells a note from the others of its scene, whatever its length.
const noteId=n=>[n.at,n.part,n.key,n.gain,n.pan].join();

// The notes of `after` begun before `heard` that ring for another length than the same notes of `before`.
function regrown(before,after,heard){
  const was=new Map(before.map(n=>[noteId(n),n.length]));
  return after.filter(n=>n.at<heard && was.has(noteId(n)) && was.get(noteId(n))!==n.length);
}

// Start sources on the audio clock. Seeking into a note resumes its decay, never its attack. A note handed over again while it
// sounds keeps its source and rings to the end of its new length instead (the last stop() is the one that counts).
function perform(ctx,output,notes,zero,speed,offset,voices){
  for(const note of notes){
    const {at,part,key,gain,length}=note;
    const age=Math.max(0,offset-at);
    if(age>=length)continue;
    const sample=instruments[part].reduce((a,b)=>Math.abs(a.key-key)<Math.abs(b.key-key)?a:b);
    const pitch=2**((key-sample.key)/12), span=Math.min(length,4.94/pitch);
    if(age>=span)continue;
    const when=zero+Math.max(offset,at)/speed, end=zero+(at+span)/speed;
    const release=Math.min(span*.57,1.32), id=noteId(note);
    if(!voices.has(id)){
      const sounding=voice(ctx,output,note.pan);
      sounding.source.buffer=sample.bank;
      sounding.source.playbackRate.value=pitch*speed;
      sounding.source.start(when,sample.offset+age*pitch);
      sounding.source.onended=()=>voices.delete(id);
      voices.set(id,sounding);
    }
    const {source,volume}=voices.get(id);
    volume.gain.cancelScheduledValues(when);
    volume.gain.setValueAtTime(gain*Math.min(1,(span-age)/release),when);
    if(end-release/speed>when)volume.gain.setValueAtTime(gain,end-release/speed);
    volume.gain.linearRampToValueAtTime(0,end);
    source.stop(end);
  }
}

// A source through its own gain, and panned unless it plays in the middle, into the output.
function voice(ctx,output,pan){
  const source=ctx.createBufferSource(), volume=ctx.createGain();
  source.connect(volume);
  if(pan){
    const position=ctx.createStereoPanner();
    position.pan.value=pan;
    volume.connect(position).connect(output);
  }else volume.connect(output);
  return {source,volume};
}

// A seek rebuilds musical state, but only schedules notes still ringing at the cursor. A scene still open, its last batch
// not known to be the last, is played up to where that batch is lit and again from there as it grows (#450). The runs before
// the one at the cursor have ended, and their music with them: their scenes only rebuild the state, and no note of theirs is
// scheduled, however long it would ring.
function concert(ctx,groups,{offset=0,speed=1,destination=ctx.destination}={}){
  const output=ctx.createGain(), voices=new Map(), enter=musician();
  const now=ctx.currentTime, zero=now-offset/speed;
  const first=groups.findLastIndex(group=>group.opening && group.start<=offset);
  let finish=zero+groups.at(-1).end/speed, fadeAt;
  output.connect(destination);
  output.gain.setValueAtTime(0,now);
  const level=Math.min(1,(finish-now)*speed/.74), attackEnd=Math.min(now+.014,(now+finish)/2);
  output.gain.linearRampToValueAtTime(level,attackEnd);
  // shortcut: a run growing in its last .74 s keeps its fade; Core answers each lit batch long before that.
  function fadeOut(){
    finish=zero+groups.at(-1).end/speed;
    fadeAt=Math.max(now,finish-.74/speed);
    if(fadeAt>attackEnd)output.gain.setValueAtTime(1,fadeAt);
    output.gain.linearRampToValueAtTime(0,finish);
  }
  fadeOut();
  let index=-1, notes, shape, heard;
  // Queue attacks just ahead of the next frame, still on the original audio clock.
  function advance(at){
    if(zero+groups.at(-1).end/speed!==finish){
      output.gain.cancelScheduledValues(fadeAt);
      fadeOut();
    }
    const ahead=at+.15*speed;
    for(let i=Math.max(index,0);i<groups.length && groups[i].start<=ahead;i++){
      const group=groups[i], cursor=Math.max(offset,(ctx.currentTime-zero)*speed);
      // A scene changes shape as it grows, or as it links to the next one, which a 星愿之树 does without growing.
      const form=group.end+(group.linked?' linked':'');
      if(i!==index || form!==shape){
        const before=i===index?notes:[];
        if(i!==index)heard=-Infinity;
        index=i;shape=form;
        notes=enter({...group,linked:group.linked??groups[i+1]?.start-group.end<.001});
        // The notes begun before the answer, which a 星愿之树 linked to the next scene lets ring past its end, ring to their new length.
        perform(ctx,output,regrown(before,notes,heard),zero,speed,cursor,voices);
      }
      if(i<first)continue;
      // What follows the batch lit last is known once the page is answered: until then an open scene plays as if it closes, up to
      // the lit moment, and the note shaped by the answer to its first batch waits.
      const asked=group.open && group.pages.length===1 ? notes.find(n=>n.answer)?.at??Infinity : Infinity;
      const until=group.open?Math.min(asked,group.pages.at(-1).shown):Infinity;
      perform(ctx,output,notes.filter(n=>n.at>=heard && n.at<until),zero,speed,cursor,voices);
      heard=until;
    }
  }
  advance(offset);
  return {
    advance,
    stop(){
      const t=ctx.currentTime;
      output.gain.cancelAndHoldAtTime(t);
      output.gain.linearRampToValueAtTime(0,t+.015);
      for(const {source} of voices.values())source.stop(t+.016);
    }
  };
}
