// The gift animation player: scenes, lettering, halo, drawing a frame, the frame-rate loop, sound, preloading and
// orientation. The gift animation page and the design package's demo load it after pixi.js, the scene scripts and the
// timeline, and drive it only through giftPlayer at the end of this file.
const app = new PIXI.Application();
const scenes = {}, perch = new Float32Array(2);
let tier, duration, frames, timeline, group, elapsed=0;
let time = 0, playing = false, then, bg, caption, sound, master, band;
// Set through giftPlayer: what the player reports to, how the timeline is arranged, and what lies behind the scene.
let host, arranged, backdrop='clear', audible=false, speed=1;

let portrait=false;
const view=new Float32Array(4), pageBox=new Float32Array(2), inkShaders=[];
const widePaper=document.createElement('canvas');
widePaper.width=1480;widePaper.height=360;
const tallPaper=widePaper.cloneNode();
tallPaper.height=720;
let paper=widePaper;
const draft=paper.cloneNode();
const trimPaper=tallPaper.cloneNode();
let upcoming, trim, trimKey;
// The 感谢文字 over the names, for one and for several, and the 祝福 under 星愿之树's; any left out keep the design's wording.
let words;
function setWords({thanksSingle='谢谢你的礼物',thanksJoint='谢谢你们的礼物',blessing='愿世间所有的美好，都向你奔赴'}={}){
  words={thanksSingle,thanksJoint,blessing};
  trimKey=undefined;
}
setWords();
// What the eye counts as one character, an emoji of several code points too.
const graphemes=text=>Array.from(new Intl.Segmenter().segment(text),({segment})=>segment);
// A line wider than the text area shrinks to fit it: about 1320 px across, 924 in portrait. A name does to fit its cell.
const fit=(width,limit=portrait?924:1320)=>Math.min(1,limit/width);
// How far the pen sweeps the design's 感谢文字 and 祝福, lines 736 and 748 px wide with their flourishes.
const designSweep=[630,767];
// The pages sharing one scene with this page. A mixed run turns pages inside a scene as the smart test does.
const pagesOf=page=>page.scene.pages;
const rotating=page=>pagesOf(page).length>1;
// The page whose names the fixed lines over this page's were last rewritten with (addPage in timeline.js).
const rewritten=page=>portrait?page.rewroteTall:page.rewrote;

// The flourishes make way for wording wider than the design's, and a line too wide shrinks whole about its middle. Returns how
// far the pen sweeps the 感谢文字 and the 祝福 to write them all: the design's sweep, longer by as much as the line is wider.
function drawTrim(g,tier,joint,extra) {
  function jewel(x,y,r) {
    g.save();g.translate(x,y);
    g.beginPath();
    for(let i=0;i<4;i++){
      g.moveTo(0,-r);g.quadraticCurveTo(1,-1,r,0);g.lineTo(0,0);g.closePath();g.rotate(Math.PI/2);
    }
    g.fill();g.restore();
  }
  function shrink(width,y) {
    const scale=fit(width);
    g.translate(0,y);g.scale(scale,scale);g.translate(0,-y);
    return width*scale;
  }
  const pale=backdrop==='light';
  g.shadowColor=pale?'#ffffff':'#0b1234';
  g.shadowBlur=13;
  g.font='46px WenKai, KaiTi, serif';
  g.fillStyle=pale?'#664124':'#ffebc7';
  const thanks=graphemes(joint ? words.thanksJoint : words.thanksSingle), step=joint?54:61;
  // 12 px past half a glyph, the gap the design leaves after its line for several.
  const edge=Math.max(197,(thanks.length-1)/2*step+23+12);
  g.save();
  const sweep=[designSweep[0]+Math.max(0,shrink(2*(edge+171),65)-736),designSweep[1]];
  thanks.forEach((ch,i)=>g.fillText(ch,(i-(thanks.length-1)/2)*step,65));
  for(const sign of [-1,1]){
    g.save();g.scale(sign,1);
    const line=g.createLinearGradient(edge,0,edge+171,0);
    line.addColorStop(0,'#ffdc9b00');line.addColorStop(.47,pale?'#98612f':'#fff2c9');line.addColorStop(1,'#ffdc9b00');
    g.fillStyle=line;g.fillRect(edge,64,171,1.6);
    jewel(edge+50,65,13);jewel(edge+28,65,6);g.restore();
  }
  g.restore();
  g.translate(0,extra);
  if(tier===60){
    g.fillStyle=pale?'#684422':'#ffe4bb';
    g.font='34px WenKai, KaiTi, serif';
    const blessing=graphemes(words.blessing), side=Math.max(360,(blessing.length-1)/2*46+17+44);
    sweep[1]+=Math.max(0,shrink(2*(side+14),310)-748);
    blessing.forEach((ch,i)=>g.fillText(ch,(i-(blessing.length-1)/2)*46,310));
    jewel(-side,310,14);jewel(side,310,14);
    return sweep;
  }
  g.shadowBlur=5;
  g.fillStyle=g.strokeStyle=pale?'#996935':'#ffe4a7';
  g.lineWidth=1.5;
  for(const dir of [-1,1]) {
    g.save();g.scale(dir,1);
    g.beginPath();g.moveTo(22,307);g.bezierCurveTo(73,263,117,330,200,291);
    g.bezierCurveTo(146,303,186,323,260,283);g.stroke();
    jewel(73,294,6);jewel(143,306,4);g.restore();
  }
  jewel(0,303,19);
  return sweep;
}

function* lettering({page,tier,names,nib,perch,sweep,columns,extra,rowExtra}) {
  const g=draft.getContext('2d',{willReadFrequently:true});
  g.reset();
  const n=names.length, joint=n>1;
  const spacing=portrait?472:Math.min(550,1325/columns);
  const pale=backdrop==='light';
  g.translate(740,0);
  g.textAlign='center';
  g.textBaseline='middle';
  g.lineJoin='round';
  g.shadowColor=pale?'#ffffff':'#0b1234';
  g.shadowBlur=13;
  if(!rotating(page)){
    g.save();
    sweep.set(drawTrim(g,tier,joint,extra));
    g.restore();
  }
  yield;
  g.save();
  const font=n===1?154:portrait?(columns===1?92:72):n===2?110:n===3?92:n<=6?64:n<=8?59:53;
  g.font=font+'px WenKai, KaiTi, serif';
  if ('letterSpacing' in g) g.letterSpacing=joint?'2px':'9px';
  // Each of several names shrinks to its own cell. Portrait also sizes its row by the names as they are; landscape keeps the
  // row of the design, sized for names of four characters.
  const limit=columns===1?910:spacing-30;
  const widths=joint?names.map(name=>g.measureText(name).width):null;
  const cell=joint && portrait?Math.min(limit,Math.max(...widths)):font*4+8;
  const w=joint?spacing*(columns-1)+cell:g.measureText(names[0]).width;
  const scale=fit(w);
  g.translate(0,190+extra/2);g.scale(scale,scale);
  if(!joint) g.transform(1,-.024,-.12,1,0,0);
  const ink=g.createLinearGradient(0,-85,0,87);
  const colors=pale?['#654929','#9f5731','#32275a','#72484b']:
    tier===30 ? ['#ffbfda','#fffdf4','#ffe8ef','#ff90ba'] :
    tier===40 ? ['#8efafa','#feffff','#e1fff7','#a9d1ff'] : ['#ffe4ac','#fffef9','#fff9e8','#f2c480'];
  colors.forEach((v,i)=>ink.addColorStop([0,.25,.59,1][i],v));
  g.strokeStyle=pale?'#fff8ed':'#1b1a49';
  for(const [i,name] of names.entries()){
    g.save();
    if(joint){
      const row=Math.floor(i/columns), width=Math.min(columns,n-row*columns);
      g.translate((i%columns-(width-1)/2)*spacing,portrait?row*90-rowExtra/2:n<=3?0:row?40:-39);
      const own=fit(widths[i],limit);
      g.scale(own,own);
    }
    g.lineWidth=7;g.strokeText(name,0,0);
    g.fillStyle=g.strokeStyle=ink;g.lineWidth=joint?1:2.3;
    g.shadowBlur=17;g.shadowColor=pale?'#ffead0':'#ffca8066';
    g.strokeText(name,0,0);g.fillText(name,0,0);
    g.restore();
    yield;
  }
  g.restore();
  nib[0]=960-w*scale/2;nib[2]=960+w*scale/2;
  if(tier===40){
    // Perch on the topmost stroke in the last glyph instead of its bounding box.
    const end=joint && portrait?spacing*(columns-1)+Math.min(limit,widths[columns-1]):w;
    const right=Math.round(740+end*scale/2);
    const span=Math.round(Math.min(w,144)*scale);
    const y=81+(extra-rowExtra)/2;
    const ink=g.getImageData(right-span,y,span+14,212);
    const top=ink.data.findIndex((v,i)=>i%4===3 && v>210)>>2;
    perch[0]=960+right-span-740+top%ink.width;
    perch[1]=515+y+Math.floor(top/ink.width);
  }
  if(tier===60){
    // Find real ink at both edges, including short names, slant and fallback glyphs.
    const row=g.getImageData(0,103,1480,174+extra).data;
    for(const dir of [1,-1]){
      const slot=dir===1?0:2;
      nib[slot+1]=705;
      outer:for(let x=dir===1?0:1479;x>=0 && x<1480;x+=dir){
        for(let y=0;y<174+extra;y++)if(row[4*(1480*y+x)+3]>220){
          nib[slot]=220+x;nib[slot+1]=618+y;break outer;
        }
      }
    }
    perch[0]=w*scale;
  }
  return w*scale;
}

function rowSpace(rows){
  return portrait?(rows-1)*90:0;
}

// Only one page ahead. Drawing the next name must not move the current butterfly or pen.
function draftTitle(page){
  const {names}=page, n=names.length;
  const columns=portrait?(n<=3?1:2):n<=3?n:Math.ceil(n/2);
  const rowExtra=rowSpace(rowsOf(n));
  // Keep the tallest batch so far, including under a short final page.
  const extra=portrait && rotating(page)?rowSpace(page.rows):rowExtra;
  const title={page,tier:page.tier,names,columns,extra,rowExtra,
    nib:new Float32Array(4),perch:new Float32Array(2),sweep:new Float32Array(designSweep)};
  title.steps=lettering(title);
  return title;
}

function setName() {
  const title=upcoming && upcoming.page===group ? upcoming : draftTitle(group);
  // A seek can skip a page or reach it before its last stroke has been drawn.
  while(title.span===undefined)title.span=title.steps.next().value;
  nib.set(title.nib);perch.set(title.perch);
  pageBox.set([portrait?1090-title.extra*.29:515,title.extra]);
  trim.visible=rotating(group);
  if(trim.visible){
    const {joint}=group;
    const key=[tier,portrait,title.extra,joint,backdrop].join();
    if(trimKey!==key){
      const border=trimPaper.getContext('2d');
      border.reset();border.translate(740,0);
      border.textAlign='center';border.textBaseline='middle';
      trim.shader.resources.ink.uniforms.uSweep.set(drawTrim(border,tier,joint,title.extra));
      trim.texture.source.update();
      trimKey=key;
    }
  }
  const g=paper.getContext('2d');
  g.globalCompositeOperation='copy';
  g.drawImage(draft,0,0);
  const ink=caption.shader.resources.ink.uniforms;
  ink.uSpan=Math.max(title.span,tier===60?1:615);
  ink.uSweep.set(title.sweep);
  caption.texture.source.update();
  const next=timeline.groups[timeline.groups.indexOf(group)+1];
  upcoming=next && draftTitle(next);
}

function makeTitle() {
  const geometry=new PIXI.Geometry({attributes:{
    aPosition:[0,0,1,0,1,1,0,1]
  },indexBuffer:[0,1,2,0,2,3]});
  const shader=PIXI.Shader.from({gl:{vertex:`
    attribute vec2 aPosition;
    varying vec2 vUV;
    uniform vec2 uPage;
    void main(){
      vUV=aPosition;
      if(uPage.x>515.){
        gl_Position=vec4((aPosition.x-.5)*1480./540.,1.-(uPage.x+(650.+uPage.y)*aPosition.y)/960.,0.,1.);
        return;
      }
      gl_Position=vec4((aPosition.x-.5)*1480./960.,1.-(515.+650.*aPosition.y)/540.,0.,1.);
    }`,fragment:`
    precision highp float;
    varying vec2 vUV;
    uniform sampler2D uInk;
    uniform vec2 uPage;
    uniform float uTime, uSpan, uFade, uWater, uDepart, uGlint, uInkScale;
    uniform vec2 uSweep;
    void main(){
      float extra=uPage.y/360.;
      vec2 uv=vec2(vUV.x,vUV.y*(650.+uPage.y)/360.);
      float mirror=uv.y-.93-extra;
      if(mirror>0.){
        float ripples=sin(146.*mirror+3.9*uTime)+.41*sin(357.*mirror+uTime);
        uv.y=.93+extra-.9*mirror+.019*ripples;
        uv.x+=.019*ripples*(.25+mirror)+.013*sin(430.*mirror-uTime*4.1);
      }
      float fade=uFade;
      float travel=smoothstep(uWater>1.5?4.42:4.12,5.20,uTime);
      uv.y+=.12*fade-.06*(1.-travel);
      float x=(uv.x-.5)*1480.;
      float field=uv.y<.315?uSweep.x:uSpan;
      if(uWater>1.5 && uv.y>.74+extra)field=uSweep.y;
      float head=uv.y<.315?smoothstep(3.99,4.65,uTime):travel;
      float pen=(head-.5)*(field+270.)-x+25.*sin(10.*uv.y);
      vec4 ink=texture2D(uInk,vec2(uv.x,uv.y*uInkScale));
      if(uDepart>0.){
        vec2 grain=floor(uv*vec2(493.,120.));
        float start=.09*clamp(x/uSpan+.5,0.,1.)+.065*fract(sin(dot(grain,vec2(13.1,71.7)))*43758.);
        float age=uDepart-start;
        ink.rgb=mix(ink.rgb,vec3(1.,.78,.32)*ink.a,smoothstep(-.03,0.,age));
        ink*=1.-smoothstep(0.,.032,age);
      }
      ink*=smoothstep(3.97,4.13,uTime)*smoothstep(-68.,38.,pen)*(1.-smoothstep(0.,1.,fade));
      float shine=exp(-abs(x-(uTime-5.52)*1120.+150.*(uv.y-.6))*.012);
      ink.rgb+=ink.a*vec3(.9,.64,.42)*(shine+.86*exp(-abs(pen)*.016));
      if(mirror>0.) ink*=min(1.,uWater)*.24*(1.-smoothstep(.0,.76,mirror))*(.6+.4*sin(245.*mirror+uTime*4.));
      // A moving glint catches the lower flourish as the final letter settles.
      vec2 flare=vec2(x,(uv.y-.81-extra)*360.);
      flare.x-=165.*sin((uTime-5.42)*3.6);
      flare.y+=6.*sin(flare.x*.05+uTime*11.);
      float light=exp(-length(flare)*.072)*.47+exp(-abs(flare.x)*.84-abs(flare.y)*.053)
        +exp(-abs(flare.y)*.78-abs(flare.x)*.039);
      light*=smoothstep(4.9,5.38,uTime)*(1.-smoothstep(5.51,5.97,uTime))*step(mirror,0.);
      gl_FragColor=ink+vec4(1.,.85,.54,1.)*light*uGlint;
    }`},resources:{uInk:PIXI.Texture.EMPTY.source,ink:{uInkScale:{value:.5,type:'f32'},uGlint:{value:1,type:'f32'},uPage:{value:pageBox,type:'vec2<f32>'},uTime:{value:0,type:'f32'},uSpan:{value:0,type:'f32'},uFade:{value:0,type:'f32'},uWater:{value:0,type:'f32'},uDepart:{value:0,type:'f32'},uSweep:{value:new Float32Array(designSweep),type:'vec2<f32>'}}}});
  // The shader goes with a title that breaks off as it mounts, and lets go of the empty texture it was made with.
  try{return app.stage.addChild(new PIXI.Mesh({geometry,shader}));}catch(error){shader.destroy();throw error;}
}

// Low-frequency light behind the point clouds also gives the transparent version contrast.
function falloffTexture() {
  const c=document.createElement('canvas');c.width=c.height=256;
  const ctx=c.getContext('2d'), falloff=ctx.createRadialGradient(128,128,0,128,128,128);
  for (const [r,a] of [[0,1],[.33,.72],[.65,.23],[1,0]]) falloff.addColorStop(r,'rgba(255,255,255,'+a+')');
  ctx.fillStyle=falloff;ctx.fillRect(0,0,256,256);
  return PIXI.Texture.from(c);
}
let halo, sharedSky;
function lightPass(layer) {
  const tex=halo??=falloffTexture();
  const colors=[0x101935,0x0a1030,0x126aff,0x5936e2,0x27dcfc,0x1b0b3b];
  const bursts=tier===60?shells:tier===50?seaShells:[];
  colors.push(...bursts.map(shell=>shell[3]));
  if(tier===60)colors.push(0xffdc94,0xffdd97,0xffbb5e);
  const lights=colors.map(tint=>{
    const sprite=layer.addChild(new PIXI.Sprite(tex));sprite.anchor.set(.5);sprite.tint=tint;
    return sprite;
  });
  return (t,light,drift)=>{
    const stage=ease(0,.68,t)*(1-ease(duration-.92,duration,t))*(light ? .36 : 1);
    const rise=ease(1.18,3.82,t), glide=ease(3.35,6.94,t);
    const x=153+643*rise+237*glide+49*t,y=930-571*rise-65*glide;
    function glow(i,x,y,w,h,a,r=0) {
      const sprite=lights[i];
      if(portrait){
        x=540+(x-960)*view[0];y=960+(y-540)*view[1]+view[2];
        if(i<2)h*=1.75;
      }
      sprite.position.set(x,y);sprite.width=w;sprite.height=h;sprite.rotation=r;sprite.alpha=stage*a;
    }
    const overlay=backdrop==='clear'?1:0;
    for(let i=0;i<bursts.length;i++){
      let [start,cx,cy]=bursts[i];
      if(portrait && tier===60)cx=960+(cx-960)*.57;
      if(portrait && tier===50){cx=657+i*245;cy=68-i*137;}
      const age=t+drift-start;
      const d=(i===4?1230:690)*(.32+.68*ease(0,.6,age));
      glow(i+6,cx,cy,d,d*.89,ease(-.08,.04,age)*(.48-.31*ease(.04,.33,age))*(1-ease(.34,1.48,age)));
    }
    if(tier!==50){
      const pink=tier===30, moon=tier===40;
      lights[2].tint=pink?0xec3b71:moon?0x078cbb:0x1259df;
      lights[3].tint=moon?0x1db6ae:pink?0xd64269:0x6231c9;
      lights[4].tint=moon?0x82fffb:0xffb13f;
      const bloom=ease(.3,pink?1.8:moon?2.2:3.85,t);
      glow(0,960,555,2640,1540,.94*overlay);
      glow(1,960,435,2040,1200,.91*overlay);
      glow(2,moon?780:960,350,1550,890,.41*bloom);
      glow(3,moon?1240:980,390,930,690,.26*bloom);
      if(tier===60) {
        const age=t+drift-6.54;
        const hold=ease(-.32,-.055,age)*(1-ease(0,.08,age));
        lights[2].alpha*=1-.8*hold;
        lights[3].alpha*=1-.8*hold;
        const zoom=eye[3]/forward[3], starY=540-404*ease(4.13,4.85,t);
        const flash=.26+.72*Math.exp(-128*(t-4.18)**2)+1.4*Math.exp(-283*(t-8.56)**2);
        glow(4,960,starY,370*zoom,296*zoom,ease(3.4,3.99,t)*flash*(1-ease(8.57,8.68,t)));
        const impact=t<1, j=6+shells.length;
        const burst=ease(-.02,.024,age)*(1-ease(.03,.22,age));
        const glint=.95*Math.exp(-16*Math.abs(t-(impact?.54:4.15)))+2*Math.exp(-710*(t-8.57)**2);
        glow(j,960,impact?887:burst>0?316:starY,impact?850:2210,impact?113:34,glint+burst);
        glow(j+1,960,316,1930,1040,.57*burst);
        glow(j+2,960,953,1930,189,.52*burst+.22*ease(0,.24,age)*(1-ease(.3,1.26,age)));
      }
      else glow(4,moon?744:960,moon?407:366,540,340,.32*bloom);
      glow(5,960,675,1800,580,.68*bloom);
      return;
    }
    glow(0,955,917,3100,715,.76*overlay);
    glow(1,x,y,2120,1130,.91*overlay,-.22);
    glow(2,x-265,y+37,1450,480,.35,-.2);
    glow(3,x+199,y-3,1030,525,.41,-.25);
    if(t<3.55) glow(4,490+rise*210,821,1100,275,.54*Math.exp(-2*(t-2.33)**2));
    else if(t<6) glow(4,296,833,860,215,.79*Math.exp(-33*(t-4.13)**2));
    else glow(4,1640-206*ease(6.58,7.29,t),833,990,182,.68*Math.exp(-58*(t-6.64)**2)+1.01*Math.exp(-52*(t-7.37)**2));
    glow(5,960,690,1570,464,ease(3.78,4.68,t)*(light ? 0 : .55));
  };
}

function paint(at) {
  const begin=performance.now();
  elapsed=at;
  const state=mixedProgress(timeline,at);
  if(tier!==state.group.tier) activate(state.group.tier);
  time=state.local;
  const changed=group!==state.group;
  if(changed){group=state.group;setName();}
  const t=time;
  aimShot(tier,t);
  // Project the close-up around the camera, then open up space below the subject for names.
  if(portrait){
    const wide=1-right[3];
    if(tier===30)view.set([.88+.36*wide,.88+.36*wide,0,1]);
    if(tier===40)view.set([.84+.26*wide,.84+.26*wide,-65*wide,1]);
    if(tier===50)view.set([.8+.16*wide,.8+.16*wide,-94*wide,1]);
    if(tier===60)view.set([.94,1+.52*(1-ease(1.68,2.33,t)+ease(4.13,4.85,t)),0,1]);
  }
  const pad=tier===60 ? .055*ease(.54,2.1,t)*(1-ease(4.13,4.85,t))+.045*(eye[3]/forward[3]-1) : .19*right[3];
  bg.scale.set(1+pad,(1+pad)*(portrait?1920/1080:1));
  bg.position.set((portrait?-420:0)-pad*(960+640*forward[0]),-pad*(540+450*forward[1])*(portrait?1920/1080:1));
  const dissolve=ease(0,scatterFor,scatterFor-state.until);
  const {phase}=state;
  // Finish the gesture before the next scene gathers into the spiral.
  const transition=phase<0 ? .38 : .48;
  const bridge=1-ease(.08,transition,Math.abs(phase));
  const weight=bridge;
  for(const frame of frames) frame(t,backdrop==='light',state.drift,state.turn,dissolve,weight,phase);
  bg.alpha=ease(0,.67,t)*(1-ease(duration-.87,duration,t))*(1-weight);
  sharedSky.visible=bg.visible && weight>0;
  if(sharedSky.visible) sharedSky.alpha=ease(0,.7,at)*.76;
  const start=reveals[tier];
  // Keep the handwritten reveal and glint at the same speed for every hold length.
  const ink=caption.shader.resources.ink.uniforms;
  ink.uTime=t-start+3.97;
  if(rotating(group) || timeline.smart){
    const age=at-group.shown;
    ink.uTime=5.20+age*(group.first && age<0 ? titleTime/turnFor : 1);
  }
  ink.uDepart=Math.max(0,t-departAt[tier]);
  ink.uFade=Math.min(1,dissolve*1.7);
  ink.uWater=tier===60?2:tier===50?1:0;
  ink.uGlint=trim.visible?0:1;
  if(trim.visible){
    const fixed=trim.shader.resources.ink.uniforms;
    // The fixed lines are rewritten with the names only when their wording or height changes.
    const era=rewritten(group), next=pagesOf(group)[group.index+1];
    const since=at-era.shown;
    fixed.uTime=5.20+since*(era.index && since<0 ? titleTime/turnFor : 1);
    fixed.uFade=next && rewritten(next)===next ? ink.uFade : 0;
    fixed.uSpan=615;
    fixed.uWater=ink.uWater;
    fixed.uDepart=ink.uDepart;
  }
  app.render();
  if(playing && upcoming && upcoming.span===undefined && at>group.start+.6)
    upcoming.span=upcoming.steps.next().value;
  host.frame(at,state,begin);
}

// Where the scene's clock would be by `now` with nothing to hold it, and how far the timeline plays for now.
const reading=now=>[elapsed+Math.max(0,now-then)*.001*speed,playable(timeline)];
let suspendAudio;
function resync() {
  if(!sound)return;
  clearTimeout(suspendAudio);
  band?.stop();band=null;
  // The scene keeps its own clock. The music joins it where it is by now, which no frame may have drawn yet: no further than
  // the clock goes for now, as after a pause with no frame longer than the scene, and not at all once that is the timeline's end.
  const joins=playing && audible, at=joins ? Math.min(...reading(performance.now())) : 0;
  if(joins && at<timeline.total){
    // Once the audio clock runs, which a streaming software blocking the sound never lets it: the audio's start resyncs
    // (setSound).
    if(sound.state==='running')band=concert(sound,timeline.scenes,{offset:at,speed,destination:master});
    else sound.resume().catch(()=>{});
  }else{
    // Let the 15 ms fade finish before suspending the audio clock.
    suspendAudio=setTimeout(()=>sound.suspend(),50);
  }
}
let playbackFrame;
function run(on) {
  if(on && elapsed>=timeline.total) paint(0);
  if(playing)cancelAnimationFrame(playbackFrame);
  playing=on;then=performance.now();nextFrame=refreshed=0;held=false;
  // This page owns its Pixi instance. autoStart:false still leaves the system ticker running.
  if(on){
    PIXI.Ticker.system.start();
    playbackFrame=requestAnimationFrame(tick);
  }else PIXI.Ticker.system.stop();
  host.run(on);
  resync();
}
let fps=30, nextFrame=0, refreshed=0, drawn=0, held=false;
// Where the scene's clock is by now. However late, a batch Core has not answered yet holds it where its names are still lit
// (playable in timeline.js), so no frame crosses its lit moment and the scene's end at once, and no answer finds the run past
// them. The time it holds is dropped, and held says so: the music plays on meanwhile, and joins the scene's clock again once
// it moves. A frame is handed the moment it began, which may be before an answer was handled: the clock counts on from the
// later of the two, never the time between them twice.
function clockAt(now) {
  const [next,limit]=reading(now);
  then=Math.max(then,now);
  held=limit<timeline.total && next>limit;
  return Math.min(next,limit);
}
function tick(now) {
  // The frames keep their own pace, a step apart, each drawn at the refresh nearest its moment, up to half a refresh early.
  const step=1000/fps, lag=now-nextFrame, early=Math.min(now-refreshed,step)/2;
  refreshed=now;
  if(playing && lag>=-early) {
    // A refresh a step after the last frame drawn and at this frame's moment, as near as a stamp of 0.1 ms and a screen a hair
    // fast can tell, or just late, sets the pace from there: on a screen at about a multiple of the frame rate the frames stay
    // so many refreshes apart, none a refresh sooner or later than the rest. Any other leaves the next frame due when it was,
    // so frames drawn early never add up to more than the frame rate: every third refresh of a 91 Hz screen would at 30 FPS,
    // and so would a refresh of a 103 or 271 Hz one that only happens to fall at a frame's moment. A frame a whole step late
    // or more starts the pace again from there.
    const onTime=late=>late>=-.2 && late<1;
    nextFrame=(onTime(lag) && onTime(now-drawn-step) || lag>=step?now:nextFrame)+step;
    drawn=now;
    const late=held, at=clockAt(now);
    band?.advance(at);
    paint(at);
    if(late && !held)resync();
    if(at>=timeline.total) run(false);
  }
  if(playing)playbackFrame=requestAnimationFrame(tick);
}

function preload(value) {
  tier=value;duration=lengths[tier];rand=seeded(6199);
  // On the stage only once it is whole, its sky kept out of Pixi's texture cache: a build that breaks off leaves neither behind.
  const layer=new PIXI.Container();
  layer.visible=false;
  const bg=layer.addChild(new PIXI.Sprite(PIXI.Texture.from(night(),true)));
  const frames=[lightPass(layer)];
  if(tier===60)frames.push(aurora(layer));
  let points=0;
  const add=(count,sample,motion,from,until)=>{
    points+=count;
    frames.push(cloud(layer,count,sample,motion,from,until));
  };
  add(2250,()=>[rand()*2270-320,rand()*1200,rand(),rand(),rand()],starlight);
  if(tier===30) flowers(add);
  if(tier===40) moonlight(add);
  if(tier===60) wishingTree(add);
  if(tier===50) {
    add(62000,i=>[rand()*2-1, i<9300?(i%31)/31+rand()*.003:rand(),rand(),i/62000,0],water);
    add(5100,()=>[rand()-.5,rand(),rand(),0,rand()],fountain);
    add(5400,i=>[(rand()-.5)**3*7,(rand()-.5)**3*7,rand(),i%2?1:-1,rand()],ribbon);
    add(4100,()=>[...surface('body',rand()*.86+.075,.62+rand()*.27),0,rand()],rain);
    add(10300,i=>[(rand()-.5)**3*6,(rand()-.5)**3*7,rand(),i%2?1:-1,rand()],stream);
    add(83001,sampleWhale,swim);
    add(5500,i=>[rand(),rand(),rand(),i%9,rand()],meteors);
    starTide(add);
  }
  app.stage.addChild(layer);
  scenes[tier]={layer,bg,frames,points};
}

function activate(value) {
  tier=value;duration=lengths[tier];
  for(const scene of Object.values(scenes)) scene.layer.visible=scene===scenes[tier];
  ({bg,frames}=scenes[tier]);
  bg.visible=!backdrop;
  group=undefined;
}

// Core has answered the batch lit: the run goes on from where it is. The clock has run no further than where that batch held it,
// however long the answer took and whether or not a frame was drawn meanwhile; held before the answer or only now, the music
// joins it at the next frame.
function settleClock() {
  if(!playing)return;
  const late=held;
  elapsed=clockAt(performance.now());
  held||=late;
}

// A batch added while the one before is lit: drafted ahead, but a scene's first turn also redraws the batch on screen, whose
// fixed lines move to a layer of their own.
function drafted(page) {
  if(page.scene.pages.length!==2)upcoming=draftTitle(page);
  // (none is on screen yet while the demo arranges a run ahead of its first frame)
  else if(group)setName();
  return page;
}

function setView(tall) {
  portrait=tall;
  app.renderer.resize(tall?1080:1920,tall?1920:1080);
  view.fill(0);
  sharedSky.position.x=tall?-420:0;
  sharedSky.height=app.canvas.height;
  paper=tall?tallPaper:widePaper;
  draft.height=paper.height;
  caption.texture=PIXI.Texture.from(paper);
  caption.shader.resources.uInk=caption.texture.source;
  caption.shader.resources.ink.uniforms.uInkScale=360/paper.height;
  for(const shader of inkShaders)shader.resources.uNames=caption.texture.source;
  upcoming=undefined;
  if(group){setName();paint(elapsed);}
}

// The scenes, the instruments and the lettering, on Pixi once it has started. What a load made stays, so the load after one
// that failed makes only what is still missing.
let started, tuned;
async function loadParts(tall) {
  // The demo's stylesheet names the font, which loads here, before a name is written; without it the demo writes on in the
  // next font. The gift animation page has loaded it by now, and fails its load without it (index.html).
  await document.fonts.load('154px WenKai').catch(()=>{});
  const tiers=Object.keys(lengths).map(Number);
  for(const value of tiers.filter(value=>!scenes[value])){
    host.step(value);
    await new Promise(requestAnimationFrame);
    // The shaders a build listed for the names' ink go with it when it breaks off, and let go of the paper they share. The rest
    // of the build was never drawn and nothing shared holds it.
    const inks=inkShaders.length;
    try{preload(value);}catch(error){for(const shader of inkShaders.splice(inks))shader.destroy();throw error;}
  }
  host.step();
  await (tuned??=loadInstruments().catch(error=>{tuned=undefined;throw error;}));
  sharedSky??=app.stage.addChildAt(new PIXI.Sprite(scenes[50].bg.texture),0);
  caption??=makeTitle();
  trim??=makeTitle();
  trim.texture=PIXI.Texture.from(trimPaper);
  trim.shader.resources.uInk=trim.texture.source;
  setView(tall);
  // Draw under the loading cover so shader compilation and uploads happen before the first gift.
  for(const value of tiers){
    giftPlayer.begin(value,['月落星河']);giftPlayer.last();
    if(tier===60)paint(4.32); // The crown wave ends before the first firework.
    paint(tier===60?5.25:duration*.67);
  }
}

// host gets step(tier) before each scene loads and step() before the instruments, frame(at,state,begin) after each frame,
// and run(on) when playback starts or stops.
const giftPlayer={
  async load(canvas,tall,owner) {
    host=owner;
    // Pixi starts once: the same application started again throws.
    started??=app.init({canvas,width:1920,height:1080,preference:'webgl',backgroundAlpha:0,autoStart:false,resolution:1});
    try{
      await started;
      await loadParts(tall);
    }finally{
      // Asleep until the first run, as after each, and after a load that failed, which left Pixi's ticker running.
      run(false);
    }
  },
  setPortrait:setView,
  setFps(value){fps=value;nextFrame=0;},
  setWords,
  setSpeed(value){speed=value;then=performance.now();resync();},
  setSound(on){
    if(!sound){
      sound=new AudioContext();master=sound.createGain();master.connect(sound.destination);
      sound.onstatechange=()=>{if(sound.state==='running')resync();};
    }
    audible=on;resync();
  },
  // 0 to 1, once setSound has made the audio; the demo leaves it at 1.
  setVolume(value){master.gain.value=value;},
  // '' draws the starry sky, which only the demo shows; 'light' and 'clear' leave the canvas transparent behind the scene.
  setBackground(name){backdrop=name;},
  // Redraws the current frame after a change of background, or of the names of the batch on screen.
  refresh(){bg.visible=!backdrop;upcoming=undefined;setName();paint(elapsed);},
  // A run arranged batch by batch, as Core picks them for the gift animation page and the demo picks them in its place (see
  // arrange in timeline.js), a single viewer's being a run of one batch: begin starts a timeline of its own, follow puts the
  // next run on it, batch adds each later batch, turn adds one to the scene playing, last says nothing follows, and drop takes
  // back a run that failed to start. Each batch's page says when its names are lit.
  begin(value,names,at) {
    run(false);
    activate(value);
    arranged=arrange();
    timeline=arranged.timeline;
    return arranged.begin(value,names,at);
  },
  follow:(value,names,gap)=>arranged.follow(value,names,gap),
  batch(value,names){settleClock();return drafted(arranged.batch(value,names));},
  turn(names){settleClock();return drafted(arranged.turn(names));},
  last(tail){settleClock();arranged.last(tail);},
  drop:page=>arranged.drop(page),
  paint,
  play:()=>run(true),
  stop:()=>run(false),
};
