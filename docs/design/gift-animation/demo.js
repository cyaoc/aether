const $ = s => document.querySelector(s);
const canvas = $('canvas'), screenBox = $('#screen');
const app = new PIXI.Application();
const scenes = {}, perch = new Float32Array(2);
const lengths={30:5,40:6,50:8,60:9};
let tier, duration, frames, test, group, elapsed=0;
let time = 0, playing = false, then, bg, caption, sound, band, parts;
const nickname = () => $('#name').value.trim() || '月落星河';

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
// The pages sharing one scene with this page. A mixed run turns pages inside a scene as the smart test does.
const pagesOf=page=>page?.scene?.pages ?? (test?.smart ? test.groups : null);
const rotating=page=>pagesOf(page)?.length>1;
// Later batches are unknown while a page is lit, so the fixed lines follow the pages shown so far.
function banner(page){
  const run=pagesOf(page), seen=run.slice(0,run.indexOf(page)+1);
  return {joint:seen.some(p=>p.names.length>1),rows:Math.max(...seen.map(p=>rowSpace(p.names.length)))};
}
function sameBanner(a,b){
  const x=banner(a), y=banner(b);
  return x.joint===y.joint && x.rows===y.rows;
}

function drawTrim(g,tier,joint,extra) {
  function jewel(x,y,r) {
    g.save();g.translate(x,y);
    g.beginPath();
    for(let i=0;i<4;i++){
      g.moveTo(0,-r);g.quadraticCurveTo(1,-1,r,0);g.lineTo(0,0);g.closePath();g.rotate(Math.PI/2);
    }
    g.fill();g.restore();
  }
  const pale=screenBox.className==='light';
  g.shadowColor=pale?'#ffffff':'#0b1234';
  g.shadowBlur=13;
  g.font='46px WenKai, KaiTi, serif';
  g.fillStyle=pale?'#664124':'#ffebc7';
  const thanks=joint ? '谢谢你们的礼物' : '谢谢你的礼物';
  Array.from(thanks).forEach((ch,i)=>g.fillText(ch,(i-(thanks.length-1)/2)*(joint?54:61),65));
  for(const sign of [-1,1]){
    g.save();g.scale(sign,1);
    const line=g.createLinearGradient(197,0,368,0);
    line.addColorStop(0,'#ffdc9b00');line.addColorStop(.47,pale?'#98612f':'#fff2c9');line.addColorStop(1,'#ffdc9b00');
    g.fillStyle=line;g.fillRect(197,64,171,1.6);
    jewel(247,65,13);jewel(225,65,6);g.restore();
  }
  g.translate(0,extra);
  if(tier===60){
    g.fillStyle=pale?'#684422':'#ffe4bb';
    g.font='34px WenKai, KaiTi, serif';
    Array.from('愿世间所有的美好，都向你奔赴').forEach((ch,i)=>g.fillText(ch,(i-6.5)*46,310));
    jewel(-360,310,14);jewel(360,310,14);
    return;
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
}

function* lettering({page,tier,names,nib,perch,columns,extra,rowExtra}) {
  const g=draft.getContext('2d',{willReadFrequently:true});
  g.reset();
  const n=names.length, joint=n>1;
  const spacing=portrait?472:Math.min(550,1325/columns);
  const pale=screenBox.className==='light';
  g.translate(740,0);
  g.textAlign='center';
  g.textBaseline='middle';
  g.lineJoin='round';
  g.shadowColor=pale?'#ffffff':'#0b1234';
  g.shadowBlur=13;
  if(!rotating(page)){
    g.save();
    drawTrim(g,tier,joint,extra);
    g.restore();
  }
  yield;
  g.save();
  const font=n===1?154:portrait?(columns===1?92:72):n===2?110:n===3?92:n<=6?64:n<=8?59:53;
  g.font=font+'px WenKai, KaiTi, serif';
  if ('letterSpacing' in g) g.letterSpacing=joint?'2px':'9px';
  const limit=columns===1?910:spacing-30;
  const widths=portrait && joint?names.map(name=>g.measureText(name).width):null;
  const cell=widths?Math.min(limit,Math.max(...widths)):font*4+8;
  const w=joint?spacing*(columns-1)+cell:g.measureText(names[0]).width;
  const scale=Math.min(1,(portrait?924:1320)/w);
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
      if(portrait){
        const fit=Math.min(1,limit/widths[i]);
        g.scale(fit,fit);
      }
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
    const end=widths?spacing*(columns-1)+Math.min(limit,widths[columns-1]):w;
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

function rowSpace(count){
  return portrait?((count<=3?count:Math.ceil(count/2))-1)*90:0;
}

// Only one page ahead. Drawing the next name must not move the current butterfly or pen.
function draftTitle(page){
  const names=page?.names??[nickname()], n=names.length;
  const columns=portrait?(n<=3?1:2):n<=3?n:Math.ceil(n/2);
  const rowExtra=rowSpace(n);
  // Keep the tallest batch so far, including under a short final page.
  const extra=portrait && rotating(page)?banner(page).rows:rowExtra;
  const title={page,tier:page?.tier??tier,names,columns,extra,rowExtra,
    nib:new Float32Array(4),perch:new Float32Array(2)};
  title.steps=lettering(title);
  return title;
}

function setName() {
  const title=upcoming && upcoming.page===group ? upcoming : draftTitle(group);
  // A seek can skip a page or reach it before its last stroke has been drawn.
  while(title.span===undefined)title.span=title.steps.next().value;
  nib.set(title.nib);perch.set(title.perch);
  pageBox.set([portrait?1090-title.extra*.29:515,title.extra]);
  trim.visible=!!rotating(group);
  if(trim.visible){
    const {joint}=banner(group);
    const key=[tier,portrait,title.extra,joint,screenBox.className].join();
    if(trimKey!==key){
      const border=trimPaper.getContext('2d');
      border.reset();border.translate(740,0);
      border.textAlign='center';border.textBaseline='middle';
      drawTrim(border,tier,joint,title.extra);
      trim.texture.source.update();
      trimKey=key;
    }
  }
  const g=paper.getContext('2d');
  g.globalCompositeOperation='copy';
  g.drawImage(draft,0,0);
  caption.shader.resources.ink.uniforms.uSpan=Math.max(title.span,tier===60?1:615);
  caption.texture.source.update();
  const next=test?.groups[test.groups.indexOf(group)+1];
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
      float field=uv.y<.315?630.:uSpan;
      if(uWater>1.5 && uv.y>.74+extra)field=767.;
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
    }`},resources:{uInk:PIXI.Texture.EMPTY.source,ink:{uInkScale:{value:.5,type:'f32'},uGlint:{value:1,type:'f32'},uPage:{value:pageBox,type:'vec2<f32>'},uTime:{value:0,type:'f32'},uSpan:{value:0,type:'f32'},uFade:{value:0,type:'f32'},uWater:{value:0,type:'f32'},uDepart:{value:0,type:'f32'}}}});
  return app.stage.addChild(new PIXI.Mesh({geometry,shader}));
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
    const overlay=screenBox.className==='clear'?1:0;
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

let sampleAt=0, samples=0, cpu=0;
function paint(at) {
  const begin=performance.now();
  elapsed=at;
  const mix=test?.mixed;
  const state=mix ? mixedProgress(test,at) : test && progress(test,at);
  if(mix){
    if(tier!==state.group.tier) activate(state.group.tier);
    updateMixed(test,at,at<state.group.start || state.idle?null:state.group);
  }
  time=state ? state.local : at;
  const changed=group!==state?.group;
  if(changed){group=state?.group;setName();}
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
  const dissolve=state ? ease(0,.55,.55-state.until) : 0;
  const phase=state?.phase??10;
  // Finish the gesture before the next scene gathers into the spiral.
  const transition=phase<0 ? .38 : .48;
  const bridge=mix ? 1-ease(.08,transition,Math.abs(phase)) : 0;
  const weight=bridge;
  for(const frame of frames) frame(t,screenBox.className==='light',state?.drift??0,state?.turn??10,dissolve,weight,phase);
  bg.alpha=ease(0,.67,t)*(1-ease(duration-.87,duration,t))*(1-weight);
  sharedSky.visible=!!mix && bg.visible && weight>0;
  if(sharedSky.visible) sharedSky.alpha=ease(0,.7,at)*.76;
  const start=reveals[tier];
  // Keep the handwritten reveal and glint at the same speed for every hold length.
  const ink=caption.shader.resources.ink.uniforms;
  ink.uTime=t-start+3.97;
  if(rotating(group) || test?.smart){
    const age=at-group.shown;
    ink.uTime=5.20+age*(group.first && age<0 ? 1.23/.4 : 1);
  }
  ink.uDepart=Math.max(0,t-departAt[tier]);
  ink.uFade=Math.min(1,dissolve*1.7);
  ink.uWater=tier===60?2:tier===50?1:0;
  ink.uGlint=trim.visible?0:1;
  if(trim.visible){
    const fixed=trim.shader.resources.ink.uniforms;
    const run=pagesOf(group), k=run.indexOf(group);
    // The fixed lines are rewritten with the names only when their wording or height changes.
    let era=k;
    while(era && sameBanner(run[era-1],run[era]))era--;
    const since=at-run[era].shown;
    fixed.uTime=5.20+since*(era && since<0 ? 1.23/.4 : 1);
    fixed.uFade=run[k+1] && !sameBanner(group,run[k+1]) ? ink.uFade : 0;
    fixed.uSpan=615;
    fixed.uWater=ink.uWater;
    fixed.uDepart=ink.uDepart;
  }
  app.render();
  if(playing && upcoming && upcoming.span===undefined && at>group.start+.6)
    upcoming.span=upcoming.steps.next().value;
  const now=performance.now();
  if(playing){
    if(!sampleAt) sampleAt=now;
    else {samples++;cpu+=now-begin;}
    if(now-sampleAt>=500){
      $('#fps').textContent=(1000*samples/(now-sampleAt)).toFixed(1);
      $('#cost').textContent=(cpu/samples).toFixed(2)+' ms';
      sampleAt=now;samples=cpu=0;
    }
  }
  $('#seek').value=at;
  $('output').value=at.toFixed(2)+' / '+(test?.total??duration).toFixed(2);
  if(state){
    $('#done').textContent=state.thanked+' / '+test.count;
    $('#waiting').textContent=state.waiting+' 人';
    $('#wait').textContent=state.longest.toFixed(1)+' 秒';
    $('#wait').classList.toggle('late',state.longest>30);
  }
}

let suspendAudio;
function resync() {
  if(!sound)return;
  clearTimeout(suspendAudio);
  band?.stop();band=null;
  const total=test?.total??duration;
  if(playing && $('#sound').ariaPressed==='true' && elapsed<total){
    sound.resume();
    band=concert(sound,parts,total,elapsed,Number($('#speed').value));
  }else{
    // Let the 15 ms fade finish before suspending the audio clock.
    suspendAudio=setTimeout(()=>sound.suspend(),50);
  }
}
let playbackFrame;
function run(on) {
  if(on && elapsed>=(test?.total??duration)) paint(0);
  if(playing)cancelAnimationFrame(playbackFrame);
  playing=on;then=performance.now();nextFrame=sampleAt=samples=cpu=0;
  // This page owns its Pixi instance. autoStart:false still leaves the system ticker running.
  if(on){
    PIXI.Ticker.system.start();
    playbackFrame=requestAnimationFrame(tick);
  }else PIXI.Ticker.system.stop();
  $('#fps').textContent=$('#cost').textContent='—';
  $('#play').textContent=on?'暂停':'播放';
  resync();
}
let fps=30, nextFrame=0;
function tick(now) {
  const lag=now-nextFrame;
  if(playing && lag>=-.5) {
    const step=1000/fps;
    // Lock to near-aligned refreshes. Otherwise keep the fractional step on 90/144 Hz screens.
    nextFrame=(lag<1 || lag>=step?now:nextFrame)+step;
    const next=band ? band.time() : elapsed+Math.max(0,now-then)*.001*Number($('#speed').value);
    then=now;
    band?.advance(next);
    if(test){
      paint(Math.min(next,test.total));
      if(next>=test.total) run(false);
    }else if(next>=duration){paint(next%duration);resync();}
    else paint(next);
  }
  if(playing)playbackFrame=requestAnimationFrame(tick);
}

function preload(value) {
  tier=value;duration=lengths[tier];rand=seeded(6199);
  const layer=app.stage.addChild(new PIXI.Container());
  layer.visible=false;
  const bg=layer.addChild(new PIXI.Sprite(PIXI.Texture.from(night())));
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
  scenes[tier]={layer,bg,frames,points};
}

function activate(value) {
  tier=value;duration=lengths[tier];
  for(const scene of Object.values(scenes)) scene.layer.visible=scene===scenes[tier];
  ({bg,frames}=scenes[tier]);
  bg.visible=!screenBox.className;
  group=undefined;
}

function choose(value,count=test?.mixed ? 0 : test?.count) {
  run(false);
  activate(value);
  const mode=$('[data-mode][aria-pressed=true]').dataset.mode;
  const mix=count==='mix';
  test=mix ? mixedShow(lengths,reveals,$('#scenario').value) : count ? simulation(count,mode,duration,reveals[tier]) : null;
  $('main').classList.toggle('mixing',mix);
  $('#mix').ariaPressed=String(mix);
  if(mix){
    parts=test.scenes;
    $('#shuffle').hidden=$('#scenario').value!=='shuffle';
    setupMixed(test);
  }else if(test && !test.smart){
    parts=test.groups.map(({start,shown})=>({tier,start,shown,end:start+duration}));
  }else{
    parts=[{tier,start:0,shown:reveals[tier]+1.23,end:test?.total??duration,extra:test?.extra??0}];
  }
  $('#small').value=count && (count<10 || count===13) ? count : '';
  $('#seek').max=test?.total??duration;
  $('#name').hidden=!!test;$('#stop').disabled=!test;
  $('#who').textContent=test ? '模拟送礼人 · '+test.count+' 人' : '送礼人';
  $('#points').textContent=scenes[tier].points.toLocaleString('en-US');
  $('#done').textContent='—';$('#waiting').textContent='0 人';
  $('#wait').textContent='0.0 秒';$('#wait').classList.remove('late');
  const rhythm=test?.interval ? '，每 '+Math.round(test.interval*1000)+' ms 到达 1 人' : '同时到达';
  const plan=test && (test.smart ? '一场演出 · '+test.groups.length+' 批' : test.groups.length+' 场');
  const rhythmHint=mode==='smart' ? '按人数排版，多批时每 2.5 秒换一批' : mode==='joint' ? '每场最多 10 人' : '每场 1 人';
  $('#hint').textContent=mix ? '混送演示 · 30 / 40 / 50 / 60 档每批最多 10 / 6 / 3 / 1 人 · 排队仅计已结算，最长等待从首笔送礼算起 · 点击上方单档可退出' : (test ? count+' 人'+rhythm+' · '+plan : '选择人数，模拟当前档位送礼')+
    ' · '+rhythmHint+' · 测试保留全部昵称，等待超过 30 秒标橙';
  document.querySelectorAll('[data-tier]').forEach(b=>b.ariaPressed=String(+b.dataset.tier===tier));
  document.querySelectorAll('[data-count]').forEach(b=>b.ariaPressed=String(+b.dataset.count===count));
  if(!test) setName();
  paint(0);run(true);
}

function setView(tall) {
  portrait=tall;
  $('main').classList.toggle('portrait',tall);
  for(const b of document.querySelectorAll('[data-view]'))b.ariaPressed=String((b.dataset.view==='tall')===tall);
  app.renderer.resize(tall?1080:1920,tall?1920:1080);
  view.fill(0);
  sharedSky.position.x=tall?-420:0;
  sharedSky.height=canvas.height;
  paper=tall?tallPaper:widePaper;
  draft.height=paper.height;
  caption.texture=PIXI.Texture.from(paper);
  caption.shader.resources.uInk=caption.texture.source;
  caption.shader.resources.ink.uniforms.uInkScale=360/paper.height;
  for(const shader of inkShaders)shader.resources.uNames=caption.texture.source;
  upcoming=undefined;
  if(bg){setName();paint(elapsed);}
}

async function init() {
  await app.init({canvas,width:1920,height:1080,preference:'webgl',backgroundAlpha:0,autoStart:false,resolution:1});
  await document.fonts.load('154px WenKai').catch(()=>{});
  const tiers=Object.keys(lengths).map(Number);
  for(const value of tiers){
    $('#status').textContent='正在准备 '+value+' 档…';
    await new Promise(requestAnimationFrame);
    preload(value);
  }
  $('#status').textContent='正在准备乐器…';
  await loadInstruments();
  sharedSky=app.stage.addChildAt(new PIXI.Sprite(scenes[50].bg.texture),0);
  caption=makeTitle();
  trim=makeTitle();
  trim.texture=PIXI.Texture.from(trimPaper);
  trim.shader.resources.uInk=trim.texture.source;
  const orientation=matchMedia('(orientation: portrait)');
  setView(location.search==='?portrait' || orientation.matches);
  // Draw under the loading cover so shader compilation and uploads happen before the first gift.
  for(const value of tiers){
    activate(value);setName();
    if(tier===60)paint(4.32); // The crown wave ends before the first firework.
    paint(tier===60?5.25:duration*.67);
  }
  document.querySelectorAll('[data-mode]').forEach(b=>b.onclick=()=>{
    if(b.ariaPressed==='true')return;
    document.querySelectorAll('[data-mode]').forEach(x=>x.ariaPressed=String(x===b));
    choose(tier);
  });
  document.querySelectorAll('[data-count]').forEach(b=>b.onclick=()=>choose(tier,+b.dataset.count));
  $('#small').onchange=e=>choose(tier,+e.target.value);
  $('#stop').onclick=()=>choose(tier,0);
  document.querySelectorAll('[data-tier]').forEach(b=>b.onclick=()=>choose(+b.dataset.tier));
  $('#mix').onclick=$('#scenario').onchange=$('#shuffle').onclick=()=>choose(30,'mix');
  if(location.hash==='#mix') choose(30,'mix');
  else choose(Number(location.hash.slice(1)) in lengths ? Number(location.hash.slice(1)) : 60);
  orientation.onchange=()=>setView(orientation.matches);
  for(const b of document.querySelectorAll('[data-view]'))b.onclick=()=>{
    orientation.onchange=null;
    setView(b.dataset.view==='tall');
  };
  $('#status').remove();
  $('#play').onclick=canvas.onclick=()=>run(!playing);
  $('#replay').onclick=()=>{run(false);paint(0);run(true);};
  const rate=$('#frameRate');
  // A local file can still play when the browser blocks storage.
  try { if(localStorage.getItem('giftDemoFPS')==='60')fps=60; } catch {}
  rate.value=String(fps);
  rate.onchange=()=>{
    fps=Number(rate.value);
    nextFrame=sampleAt=samples=cpu=0;
    try { localStorage.setItem('giftDemoFPS',rate.value); } catch {}
  };
  $('#speed').onchange=()=>{then=performance.now();resync();};
  $('#seek').oninput=e=>{run(false);paint(+e.target.value);};
  $('#name').oninput=()=>{setName();paint(elapsed);};
  $('#sound').onclick=()=>{
    if(!sound){
      sound=new AudioContext();
    }
    const on=$('#sound').ariaPressed!=='true';
    $('#sound').ariaPressed=String(on);$('#sound').textContent=on?'声音开':'声音关';
    resync();
  };
  $('#full').onclick=()=>document.fullscreenElement?document.exitFullscreen():screenBox.requestFullscreen();
  document.querySelectorAll('[data-bg]').forEach(b=>b.onclick=()=>{
    screenBox.className=b.dataset.bg;bg.visible=!screenBox.className;
    document.querySelectorAll('[data-bg]').forEach(x=>x.ariaPressed=String(x===b));
    upcoming=undefined;setName();paint(elapsed);
  });
  document.addEventListener('keydown',e=>{
    if(e.target.matches('input,button,select'))return;
    if(e.code==='Space'){e.preventDefault();run(!playing);}
    if(['ArrowLeft','ArrowRight'].includes(e.code)){run(false);paint(Math.max(0,Math.min(test?.total??duration,elapsed+(e.code==='ArrowLeft'?-1:1)/fps)));}
  });
}
init().catch(e=>{$('#status').textContent='渲染失败 · '+e.message;console.error(e);});
