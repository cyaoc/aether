const $ = s => document.querySelector(s);
const canvas = $('canvas'), screenBox = $('#screen');
const app = new PIXI.Application();
const scenes = {}, perch = new Float32Array(2);
const lengths={30:5,40:6,50:8,60:9};
const reveals={30:1.91,40:2.54,50:3.97,60:4.85};
let tier, duration, frames, test, group, elapsed=0;
let time = 0, playing = false, then, bg, caption, sound, buffer, node;
const nickname = () => $('#name').value.trim() || '月落星河';

const paper=document.createElement('canvas');
paper.width=1480;paper.height=360;
function lettering() {
  const g=paper.getContext('2d');
  g.resetTransform();g.clearRect(0,0,1480,360);
  const names=group?.names ?? [nickname()];
  const n=names.length, joint=n>1;
  const columns=n<=3?n:Math.ceil(n/2);
  const spacing=Math.min(550,1325/columns);
  g.translate(740,0);
  g.textAlign='center';
  g.textBaseline='middle';
  g.lineJoin='round';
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
  g.save();
  const font=n===1?154:n===2?110:n===3?92:n<=6?64:n<=8?59:53;
  g.font=font+'px WenKai, KaiTi, serif';
  if ('letterSpacing' in g) g.letterSpacing=joint?'2px':'9px';
  const w=joint?spacing*(columns-1)+font*4+8:g.measureText(names[0]).width, scale=Math.min(1,1320/w);
  g.translate(0,190);g.scale(scale,scale);
  if(!joint) g.transform(1,-.024,-.12,1,0,0);
  const ink=g.createLinearGradient(0,-85,0,87);
  const colors=pale?['#654929','#9f5731','#32275a','#72484b']:
    tier===30 ? ['#ffbfda','#fffdf4','#ffe8ef','#ff90ba'] :
    tier===40 ? ['#8efafa','#feffff','#e1fff7','#a9d1ff'] : ['#ffe4ac','#fffef9','#fff9e8','#f2c480'];
  colors.forEach((v,i)=>ink.addColorStop([0,.25,.59,1][i],v));
  g.strokeStyle=pale?'#fff8ed':'#1b1a49';
  names.forEach((name,i)=>{
    g.save();
    if(joint){
      const row=Math.floor(i/columns), width=row?n-columns:columns;
      g.translate((i%columns-(width-1)/2)*spacing,n<=3?0:row?40:-39);
    }
    g.lineWidth=7;g.strokeText(name,0,0);
    g.fillStyle=g.strokeStyle=ink;g.lineWidth=joint?1:2.3;
    g.shadowBlur=17;g.shadowColor=pale?'#ffead0':'#ffca8066';
    g.strokeText(name,0,0);g.fillText(name,0,0);
    g.restore();
  });
  g.restore();
  if(tier===40){
    // Perch on the topmost stroke in the last glyph instead of its bounding box.
    const right=Math.round(740+w*scale/2);
    const span=Math.round(Math.min(w,144)*scale);
    const ink=g.getImageData(right-span,81,span+14,212);
    const top=ink.data.findIndex((v,i)=>i%4===3 && v>210)>>2;
    perch[0]=960+right-span-740+top%ink.width;
    perch[1]=515+81+Math.floor(top/ink.width);
  }
  if(tier===60){
    g.fillStyle=pale?'#684422':'#ffe4bb';
    g.font='34px WenKai, KaiTi, serif';
    Array.from('愿世间所有的美好，都向你奔赴').forEach((ch,i)=>g.fillText(ch,(i-6.5)*46,310));
    jewel(-360,310,14);jewel(360,310,14);
    return w*scale;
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
  return w*scale;
}

function setName() {
  caption.shader.resources.ink.uniforms.uSpan=Math.max(lettering(),615);
  caption.texture.source.update();
}

function makeTitle() {
  const geometry=new PIXI.Geometry({attributes:{
    aPosition:[0,0,1,0,1,1,0,1]
  },indexBuffer:[0,1,2,0,2,3]});
  const shader=PIXI.Shader.from({gl:{vertex:`
    attribute vec2 aPosition;
    varying vec2 vUV;
    void main(){
      vUV=aPosition;
      gl_Position=vec4((aPosition.x-.5)*1480./960.,1.-(515.+650.*aPosition.y)/540.,0.,1.);
    }`,fragment:`
    precision highp float;
    varying vec2 vUV;
    uniform sampler2D uInk;
    uniform float uTime, uSpan, uFade, uWater;
    void main(){
      vec2 uv=vec2(vUV.x,vUV.y*650./360.);
      float mirror=uv.y-.93;
      if(mirror>0.){
        float ripples=sin(146.*mirror+3.9*uTime)+.41*sin(357.*mirror+uTime);
        uv.y=.93-.9*mirror+.019*ripples;
        uv.x+=.019*ripples*(.25+mirror)+.013*sin(430.*mirror-uTime*4.1);
      }
      float fade=uFade;
      float travel=smoothstep(4.12,5.20,uTime);
      uv.y+=.12*fade-.06*(1.-travel);
      float x=(uv.x-.5)*1480.;
      float field=uv.y<.315?630.:uSpan;
      float head=uv.y<.315?smoothstep(3.99,4.65,uTime):travel;
      float pen=(head-.5)*(field+270.)-x+25.*sin(10.*uv.y);
      vec4 ink=texture2D(uInk,uv);
      ink*=smoothstep(3.97,4.13,uTime)*smoothstep(-68.,38.,pen)*(1.-smoothstep(0.,1.,fade));
      float shine=exp(-abs(x-(uTime-5.52)*1120.+150.*(uv.y-.6))*.012);
      ink.rgb+=ink.a*vec3(.9,.64,.42)*(shine+.86*exp(-abs(pen)*.016));
      if(mirror>0.) ink*=uWater*.24*(1.-smoothstep(.0,.76,mirror))*(.6+.4*sin(245.*mirror+uTime*4.));
      // A moving glint catches the lower flourish as the final letter settles.
      vec2 flare=vec2(x,(uv.y-.81)*360.);
      flare.x-=165.*sin((uTime-5.42)*3.6);
      flare.y+=6.*sin(flare.x*.05+uTime*11.);
      float light=exp(-length(flare)*.072)*.47+exp(-abs(flare.x)*.84-abs(flare.y)*.053)
        +exp(-abs(flare.y)*.78-abs(flare.x)*.039);
      light*=smoothstep(4.9,5.38,uTime)*(1.-smoothstep(5.51,5.97,uTime))*step(mirror,0.);
      gl_FragColor=ink+vec4(1.,.85,.54,1.)*light;
    }`},resources:{uInk:PIXI.Texture.EMPTY.source,ink:{uTime:{value:0,type:'f32'},uSpan:{value:0,type:'f32'},uFade:{value:0,type:'f32'},uWater:{value:0,type:'f32'}}}});
  caption=app.stage.addChild(new PIXI.Mesh({geometry,shader}));
  caption.texture=PIXI.Texture.from(paper);
  caption.shader.resources.uInk=caption.texture.source;
}

// Low-frequency light behind the point clouds also gives the transparent version contrast.
function falloffTexture() {
  const c=document.createElement('canvas');c.width=c.height=256;
  const ctx=c.getContext('2d'), falloff=ctx.createRadialGradient(128,128,0,128,128,128);
  for (const [r,a] of [[0,1],[.33,.72],[.65,.23],[1,0]]) falloff.addColorStop(r,'rgba(255,255,255,'+a+')');
  ctx.fillStyle=falloff;ctx.fillRect(0,0,256,256);
  return PIXI.Texture.from(c);
}
let halo, sharedSky, mixedTrack;
function lightPass(layer) {
  const tex=halo??=falloffTexture();
  const lights=[0x101935,0x0a1030,0x126aff,0x5936e2,0x27dcfc,0x1b0b3b].map(tint=>{
    const sprite=layer.addChild(new PIXI.Sprite(tex));sprite.anchor.set(.5);sprite.tint=tint;
    return sprite;
  });
  return (t,light)=>{
    const stage=ease(0,.68,t)*(1-ease(duration-.92,duration,t))*(light ? .36 : 1);
    const rise=ease(1.18,3.82,t), glide=ease(3.35,6.94,t);
    const x=153+643*rise+237*glide+49*t,y=930-571*rise-65*glide;
    function glow(i,x,y,w,h,a,r=0) {
      const sprite=lights[i];
      sprite.position.set(x,y);sprite.width=w;sprite.height=h;sprite.rotation=r;sprite.alpha=stage*a;
    }
    const overlay=screenBox.className==='clear'?1:0;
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
        const flash=.28+.38*Math.exp(-19*(t-4.95)**2);
        glow(4,960,136,470,356,ease(4.48,4.92,t)*flash*(1-ease(7.99,8.39,t)));
      }
      else glow(4,moon?744:960,moon?407:366,540,340,.32*bloom);
      glow(5,960,675,1800,580,.68*bloom);
      return;
    }
    glow(0,955,917,3100,715,.76*overlay);
    glow(1,x,y,2120,1130,.91*overlay,-.22);
    glow(2,x-265,y+37,1450,480,.35,-.2);
    glow(3,x+199,y-3,1030,525,.41,-.25);
    glow(4,490+rise*210,821,1100,275,.54*Math.exp(-2*(t-2.33)**2));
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
    updateMixed(test,at,at<state.group.start?null:state.group);
  }
  time=state ? state.local : at;
  const changed=group!==state?.group;
  if(changed){group=state?.group;setName();}
  const t=time;
  const dissolve=state ? ease(0,.55,.55-state.until) : 0;
  const phase=state?.phase??10;
  const bridge=mix ? 1-ease(.08,phase<0?1.7:1.85,Math.abs(phase)) : 0;
  const intro=mix && at<group.start;
  const weight=intro ? ease(0,.9,at) : bridge;
  for(const frame of frames) frame(t,screenBox.className==='light',state?.drift??0,state?.turn??10,dissolve,weight,phase);
  bg.alpha=ease(0,.67,t)*(1-ease(duration-.87,duration,t))*(1-weight);
  sharedSky.visible=!!mix && bg.visible && weight>0;
  if(sharedSky.visible) sharedSky.alpha=ease(0,.7,at)*.76;
  const start=reveals[tier];
  // Keep the handwritten reveal and glint at the same speed for every hold length.
  const ink=caption.shader.resources.ink.uniforms;
  ink.uTime=t-start+3.97;
  if(test?.smart){
    const age=at-group.shown;
    ink.uTime=5.20+age*(group.first && age<0 ? 1.23/.4 : 1);
  }
  ink.uFade=ease(duration-1.36,duration-.32,t+(tier===60 ? .38 : 0));
  ink.uFade=Math.max(ink.uFade,Math.min(1,dissolve*1.7));
  ink.uWater=tier===50||tier===60?1:0;
  app.render();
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
  if(changed && playing && !test.smart && !mix) resync();
}

function resync() {
  node?.stop();node=null;
  const offset=test?.smart || test?.mixed ? elapsed : time;
  const track=test?.mixed ? test.track : buffer;
  if(playing && sound && $('#sound').ariaPressed==='true' && offset<track.duration) {
    node=sound.createBufferSource();
    node.buffer=track;node.playbackRate.value=Number($('#speed').value);
    node.connect(sound.destination);node.start(0,offset);
  }
}
function run(on) {
  if(on && elapsed>=(test?.total??duration)) paint(0);
  playing=on;then=performance.now();sampleAt=samples=cpu=0;
  $('#fps').textContent=$('#cost').textContent='—';
  $('#play').textContent=on?'暂停':'播放';
  resync();
}
function tick(now) {
  if(playing) {
    const next=elapsed+Math.max(0,now-then)*.001*Number($('#speed').value);
    then=now;
    if(test){
      paint(Math.min(next,test.total));
      if(next>=test.total) run(false);
    }else if(next>=duration){paint(next%duration);resync();}
    else paint(next);
  }
  requestAnimationFrame(tick);
}

function preload(value) {
  tier=value;duration=lengths[tier];seed=6199;
  const layer=app.stage.addChild(new PIXI.Container());
  layer.visible=false;
  const bg=layer.addChild(new PIXI.Sprite(PIXI.Texture.from(night())));
  const frames=[lightPass(layer)];
  let points=0;
  const add=(count,sample,motion)=>{
    points+=count;
    frames.push(cloud(layer,count,sample,motion));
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
  }
  const pcm=soundtrack();
  const buffer=new AudioBuffer({length:pcm.length,sampleRate:44100,numberOfChannels:1});
  buffer.copyToChannel(pcm,0);
  scenes[tier]={layer,bg,frames,buffer,points};
}

function activate(value) {
  tier=value;duration=lengths[tier];
  for(const scene of Object.values(scenes)) scene.layer.visible=scene===scenes[tier];
  ({bg,frames,buffer}=scenes[tier]);
  bg.visible=!screenBox.className;
  group=undefined;
}

function choose(value,count=test?.mixed ? 0 : test?.count) {
  run(false);
  activate(value);
  const mode=$('[data-mode][aria-pressed=true]').dataset.mode;
  const mix=count==='mix';
  test=mix ? mixedShow(lengths,reveals) : count ? simulation(count,mode,duration,reveals[tier]) : null;
  $('main').classList.toggle('mixing',mix);
  $('#mix').ariaPressed=String(mix);
  if(mix){
    test.track=mixedTrack;
    setupMixed(test);
  }
  if(test?.extra) buffer=sustain(buffer,test);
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

async function init() {
  await app.init({canvas,width:1920,height:1080,preference:'webgl',backgroundAlpha:0,autoStart:false,resolution:1});
  await document.fonts.load('154px WenKai').catch(()=>{});
  const tiers=Object.keys(lengths).map(Number);
  for(const value of tiers){
    $('#status').textContent='正在准备 '+value+' 档…';
    await new Promise(requestAnimationFrame);
    preload(value);
  }
  mixedTrack=mixedScore(mixedShow(lengths,reveals),scenes);
  sharedSky=app.stage.addChildAt(new PIXI.Sprite(scenes[50].bg.texture),0);
  makeTitle();
  // Draw under the loading cover so shader compilation and uploads happen before the first gift.
  for(const value of tiers){
    activate(value);setName();paint(duration*.67);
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
  $('#mix').onclick=()=>choose(30,'mix');
  if(location.hash==='#mix') choose(30,'mix');
  else choose(Number(location.hash.slice(1)) in lengths ? Number(location.hash.slice(1)) : 30);
  $('#status').remove();
  $('#play').onclick=canvas.onclick=()=>run(!playing);
  $('#replay').onclick=()=>{paint(0);run(true);};
  $('#speed').onchange=()=>{then=performance.now();resync();};
  $('#seek').oninput=e=>{run(false);paint(+e.target.value);};
  $('#name').oninput=()=>{setName();paint(elapsed);};
  $('#sound').onclick=()=>{
    if(!sound){
      sound=new AudioContext();
    }
    sound.resume();
    const on=$('#sound').ariaPressed!=='true';
    $('#sound').ariaPressed=String(on);$('#sound').textContent=on?'声音开':'声音关';
    resync();
  };
  $('#full').onclick=()=>document.fullscreenElement?document.exitFullscreen():screenBox.requestFullscreen();
  document.querySelectorAll('[data-bg]').forEach(b=>b.onclick=()=>{
    screenBox.className=b.dataset.bg;bg.visible=!screenBox.className;
    document.querySelectorAll('[data-bg]').forEach(x=>x.ariaPressed=String(x===b));
    setName();paint(elapsed);
  });
  document.addEventListener('keydown',e=>{
    if(e.target.matches('input,button,select'))return;
    if(e.code==='Space'){e.preventDefault();run(!playing);}
    if(['ArrowLeft','ArrowRight'].includes(e.code)){run(false);paint(Math.max(0,Math.min(test?.total??duration,elapsed+(e.code==='ArrowLeft'?-1:1)/30)));}
  });
  requestAnimationFrame(tick);
}
init().catch(e=>{$('#status').textContent='渲染失败 · '+e.message;console.error(e);});
