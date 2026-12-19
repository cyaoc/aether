// All motion is evaluated at movie time, including spray, so a seek reproduces the same wave.
const tau = 2 * Math.PI;
function seeded(seed) {
  return () => ((seed = Math.imul(seed, 1664525) + 1013904223 >>> 0) / 4294967296);
}
let rand=seeded(6199);
const ease = (a,b,t) => { const u = Math.min(1,Math.max(0,(t-a)/(b-a))); return u*u*(3-2*u); };
const reveals={30:1.91,40:2.54,50:3.97,60:4.85};
const departAt={30:4.13,40:5.11,50:6.92,60:8.3};
const nib=new Float32Array(4);

// The focus point is in stage units. At the title cue we return to the flat overlay.
const eye=new Float32Array(4), right=new Float32Array(4), down=new Float32Array(4), forward=new Float32Array(4);
function aim(x,y,z,d,zoom,yaw,pitch,roll,depth=0) {
  const a=Math.cos(yaw), b=Math.sin(yaw), h=Math.cos(pitch), v=Math.sin(pitch), c=Math.cos(roll), s=Math.sin(roll);
  right.set([a*c+b*v*s,h*s,-b*c+a*v*s,depth]);
  down.set([b*v*c-a*s,h*c,a*v*c+b*s,0]);
  forward.set([-b*h,v,-a*h,d]);
  eye.set([x+b*h*d,y-v*d,z+a*h*d,d*zoom]);
}

function aimShot(value,t) {
  if(value===60)return aimTree(t);
  const cut=reveals[value], close=1-ease(cut-(value===50?1.06:.67),cut,t);
  if(!close)return aim(0,540,0,4400,1,0,0,0);
  function track(x,y,d,zoom,yaw,pitch,roll){
    aim((x-960)*close,540+(y-540)*close,0,d*(4400/d)**(1-close),1+(zoom-1)*close,
      yaw*close,pitch*close,roll*close,close);
  }
  if(value===30){
    const gather=ease(.12,1.06,t), open=ease(.58,1.74,t);
    track(838+134*gather,542-238*gather,524-174*gather,2.22+1.05*gather,
      1.08-1.64*open,.04+.73*open,-.17+.29*open);
  }else if(value===40){
    const bend=ease(.65,1.78,t), pass=ease(1.49,2.04,t);
    track(960+592*Math.cos(2.42*t-.3)*(1-pass)-85*(1-bend),445+192*Math.sin(4.26*t)*(1-pass),
      880-245*bend+204*pass,2.1+.24*bend-1.01*pass,-.45+.78*bend,.09-.08*bend,.24*Math.sin(3.48*t-.55));
  }else{
    const skim=ease(.04,1.43,t), breach=ease(1.27,2.72,t), cross=ease(2.31,3.46,t);
    track(1140-617*skim+323*breach-237*cross,848-65*skim-311*breach-25*cross,
      770-207*breach+128*cross,1.78+.92*breach-.52*cross,
      -.32+.92*skim-.98*cross,.12-.46*breach+.29*cross,-.1+.23*breach-.28*cross);
  }
}

const projectCamera=`
  vec3 delta=vec3(p.x-960.,p.y,distanceZ)-uEye.xyz;
  float dist=dot(delta,uForward.xyz);
  float mag=uEye.w/max(36.,dist);
  p=vec2(960.,540.)+vec2(dot(delta,uRight.xyz),dot(delta,uDown.xyz))*mag;
  float blur=smoothstep(.29,1.05,abs(dist-uForward.w)/uForward.w);
  size=min(165.,size*min(2.65,sqrt(mag))+blur*16.);
  a*=smoothstep(38.,112.,dist)/(1.+blur*7.);
`;

// Reuse spent particles from each scene, sampling the same ink as the caption.
function shedInk(value,motion) {
  return `
    if(t>${departAt[value]}){
      vec2 from=vec2(mix(uNib.x,uNib.z,f),618.+(174.+uPage.y)*z);
      float ink=texture2D(uNames,(from-vec2(220.,515.))/vec2(1480.,tall?720.:360.)).a;
      from=titlePoint(from);
      float age=t-${departAt[value]}-.09*f-.065*s;
      star=step(.966,fract(79.*s));size=5.+3.*z+star*30.;
      a=1.3*smoothstep(.56,.95,ink)*smoothstep(-.012,.012,age);
      ${motion}
    }
  `;
}

function cloud(stage, count, sample, motion, from=0, until=Infinity) {
  const xy = new Float32Array(count*2), extra = new Float32Array(count*4);
  for (let i=0; i<count; i++) {
    const [x,y,z,group,key] = sample(i);
    xy.set([x,y], i*2);
    extra.set([z,group,key,rand()], i*4);
  }
  const geometry = new PIXI.Geometry({topology:'point-list',attributes:{
    aPosition:{buffer:xy,format:'float32x2'}, aData:{buffer:extra,format:'float32x4'}
  }});
  const usesNames=motion.includes('uNames');
  const shader = PIXI.Shader.from({gl:{vertex:`
    precision highp float;
    attribute vec2 aPosition;
    attribute vec4 aData;
    uniform float uTime, uLight;
    uniform vec2 uPerch,uPage;
    uniform vec4 uView;
    uniform vec3 uFlow, uBridge;
    uniform vec4 uNib,uEye,uRight,uDown,uForward;
    ${usesNames?'uniform sampler2D uNames;':''}
    varying vec4 tint;
    varying float star;
    mat2 spin(float a){float s=sin(a),c=cos(a);return mat2(c,s,-s,c);}
    float sat(float x){return clamp(x,0.,1.);}
    float wave(float x){return .5+.5*sin(x);}
    const vec3 blue=vec3(.16,.53,1.), ice=vec3(.31,.98,1.), mauve=vec3(.79,.46,1.), gold=vec3(1.,.78,.46);
    // The pen, butterfly and dissolving ink use the same paper coordinates as the lettering.
    vec2 titlePoint(vec2 pt){
      if(uView.w==0.)return pt;
      return vec2(960.,540.)+(pt-vec2(960.,515.)+vec2(0.,uPage.x-960.-uView.z))/uView.xy;
    }
    void main(){
      bool tall=uView.w>0.;
      float t=uTime, s=aData.w, id=aData.y, f=aData.z, z=aData.x;
      // Scene time gates the entrance/exit. The live clock keeps flowing between names.
      float live=t+uFlow.x, beat=uFlow.y, dust=uFlow.z;
      vec2 p=aPosition;
      vec3 color=ice;
      float size=3., a=1., distanceZ=0.;
      float blend=uBridge.x, exitFade=1.-smoothstep(${duration.toFixed(1)}-.77,${duration.toFixed(1)},uTime);
      star=0.;
      ${motion}
      ${tier===60?'':motion===starlight?`
        p+=uRight.w*(.3+z)*vec2(321.*uForward.x-uEye.x*.16,237.*uForward.y-uEye.y*.11);
      `:`
        if(uRight.w>0.){
          distanceZ*=uRight.w;
          ${projectCamera}
        }
      `}
      if(tall){
        p=(p-vec2(960.,540.))*uView.xy+vec2(540.,960.+uView.z);
      }
      a*=smoothstep(0.,.48,uTime)*exitFade;
      // Both scenes pass through the same rotating spiral, using only their own points.
      if(blend>0.){
        float phase=uBridge.y;
        float side=fract(173.79*s), grain=fract(sin(s*6193.)*813.7);
        float scatter=fract(sin(s*15129.)*3571.1);
        float k=smoothstep(.65*scatter,.35+.65*scatter,blend);
        float angle=3.14159*floor(s*2.)+7.4*sqrt(side)+1.12*phase;
        float r=785.*side+(.5-grain)*(71.+143.*side);
        vec2 disk=vec2(r*cos(angle),.42*r*sin(angle)+(.5-scatter)*(29.+201.*side));
        vec2 path=vec2(960.,503.)+spin(-.27+.12*sin(phase))*disk;
        if(tall)path=vec2(540.,960.)+spin(-1.23+.12*sin(phase))*disk;
        p=mix(p,path,k);
        color=mix(color,mix(mix(ice,mauve,side),gold,smoothstep(.38,.84,grain)),k);
        float spark=step(.993,fract(s*11793.));
        star=mix(star,spark,k);
        size=mix(size,2.+3.65*grain+spark*46.,k);
        a=mix(a,(.25+.45*grain+spark*.32)*(.44+.56*wave(s*801.+phase*4.))*uBridge.z,k);
      }
      ${tier===60?`
        // The spent branches converge on one pixel. Cull only after the spiral can relight them.
        if(t>8.4 && a<=0.){
          gl_Position=vec4(2.,2.,0.,1.);gl_PointSize=1.;tint=vec4(0.);return;
        }
      `:''}
      gl_Position=vec4(p*(tall?vec2(1./540.,-1./960.):vec2(1./960.,-1./540.))+vec2(-1.,1.),0.,1.);
      gl_PointSize=size;
      color=mix(color,vec3(.08,.12,.36)+color*vec3(.35,.21,.36),uLight);
      tint=vec4(color,a);
    }`,
    fragment:`
    precision highp float;
    varying vec4 tint;
    varying float star;
    void main(){
      vec2 v=abs(gl_PointCoord*2.-1.);
      float d=dot(v,v);
      float light=exp(-d*6.)*.56 + exp(-d*22.)*.66;
      if(star>.0) light=mix(light,exp(-d*4.)*.12+exp(-d*100.)+exp(-min(v.x,v.y)*55.)*(1.-sqrt(min(1.,d)))*.65,star);
      gl_FragColor=vec4(tint.rgb,1.)*min(1.,light*tint.a);
    }`},resources:{
      ...(usesNames ? {uNames:PIXI.Texture.from(paper).source} : {}),
      clock:{
        uView:{value:view,type:'vec4<f32>'},uPage:{value:pageBox,type:'vec2<f32>'},
        uNib:{value:nib,type:'vec4<f32>'},
        uEye:{value:eye,type:'vec4<f32>'},uRight:{value:right,type:'vec4<f32>'},
        uDown:{value:down,type:'vec4<f32>'},uForward:{value:forward,type:'vec4<f32>'},
        uBridge:{value:new Float32Array(3),type:'vec3<f32>'},uFlow:{value:new Float32Array(3),type:'vec3<f32>'},uTime:{value:0,type:'f32'},uLight:{value:0,type:'f32'},uPerch:{value:perch,type:'vec2<f32>'}}}});
  if(usesNames)inkShaders.push(shader);
  const mesh = new PIXI.Mesh({geometry,shader});
  mesh.blendMode='add';
  stage.addChild(mesh);
  return (t,light,drift,turn,dissolve,weight,phase) => {
    // All clouds join a transition, even after their last spark is gone.
    mesh.visible=weight>0 || (t+drift>=from && t+drift<=until);
    if(!mesh.visible)return;
    const bridge=shader.resources.clock.uniforms.uBridge;
    bridge[0]=weight;bridge[1]=phase;bridge[2]=155000/scenes[tier].points;
    const flow=shader.resources.clock.uniforms.uFlow;
    flow[0]=drift;flow[1]=turn;flow[2]=dissolve;
    shader.resources.clock.uniforms.uTime=t;
    shader.resources.clock.uniforms.uPerch=perch;
    shader.resources.clock.uniforms.uLight=light?1:0;
    mesh.blendMode=light?'normal':'add';
  };
}

// Sample a smooth Blender ring mesh. The second coordinate follows a full turn around each station.
function surface(part,u,v) {
  const [cols,data]=whale[part], row=u*(data.length/3/cols-1), col=(v-Math.floor(v))*cols;
  const i=Math.min(Math.floor(row),data.length/3/cols-2), j=Math.floor(col);
  const k=(i*cols+j)*3, next=(i*cols+(j+1)%cols)*3;
  return [0,1,2].map(d => {
    const at = r => data[k+d+r]*(1-col+j) + data[next+d+r]*(col-j);
    return (at(0)*(1-row+i)+at(3*cols)*(row-i))*.0001;
  });
}

function sampleWhale(i) {
  let v=rand(), u=rand(), group=0;
  if (i < 56000) {
    // Pigment on the back, long parallel throat pleats and the narrow jaw line.
    if (i<8700) {
      const rib=i%20;
      u=.39+.585*u;
      v=.739+(rib-9.5)*.021*(1-.40*ease(.75,1,u)) + (rand()-.5)*.003;
      group=1;
    } else if (i<10500) {
      u=.67+.32*u;
      v=1-.041*Math.sin(Math.PI*(u-.67)/.32)+.014+rand()*.004;
      group=2;
    } else if (i<16500) {
      v=.103+.047*Math.sin(u*13+i%4*.16)+rand()**3*.12;
      group=3;
    }
    const p=surface('body',u,v);
    return [...p,group,v];
  }
  const side=i%2===0?1:-1;
  if (i<71000) {
    if (i<61000) v=.25+.24*Math.cos(Math.PI*(i%11)/10)+rand()*.004;
    const [x,y,z]=surface('flipper',u,v);
    return [x,y,z*side,4,u];
  }
  if (i<81600) {
    const [x,y,z]=surface('fluke',u,v);
    return [x,y,z*side,5,u];
  }
  if (i<83000) return [...surface('fin',u,v),6,u];
  return [...surface('body',.657,.988),7,u];
}

// Share the same 3D pose between the surface and older samples along the trailing ribbons.
const pose = `
  float clock=t+uFlow.x;
  float bank=-.16+.54*sin((clock-2.15)*1.27)+.17*smoothstep(4.3,5.48,t);
  // Settle the tail beat before banking so every hold length clears the top of frame.
  float coast=1.-smoothstep(5.34,6.45,t), dive=smoothstep(6.04,7.19,t);
  bank=mix(bank*coast,1.29,dive);
  float x=q.x, tail=(1.-smoothstep(-.54,.09,x))*(.28+.72*coast);
  q.y+=tail*(.098*sin(clock*3.05+x*5.)+.046) - .032*cos((x+.03)*5.+clock*1.8);
  q.z+=tail*.066*cos(clock*2.28+x*3.75);
  q.zy=spin(bank)*q.zy;
  q.xz=spin((.31*cos(clock*1.4+.9)-.055)*coast)*q.xz;
  float lift=smoothstep(1.18,3.82,t), glide=smoothstep(3.35,6.94,t);
  // One downstroke as the camera clears the flukes. The wake samples this same bend.
  float strike=smoothstep(3.14,3.97,t)*(1.-smoothstep(4.,4.71,t));
  float flex=.63*strike*(1.-smoothstep(-.5,.31,q.x));
  q.xy=spin(.13+.48*exp(-(t-2.48)*(t-2.48)*1.8225)-.15*glide-1.38*dive+flex)*q.xy;
  float leap=tall?smoothstep(1.72,3.96,t)*(1.-smoothstep(5.65,6.73,t)):0.;
  q.xy=spin(.62*leap)*q.xy;
  float lens=1./(1.-q.z*.68*(1.-uRight.w));
  float scale=(870.+417.*lift-408.*glide-127.*exp(-2.5*(t-4.98)*(t-4.98)))*lens;
  distanceZ=q.z*scale;
  vec2 centre=vec2(153.+643.*lift+237.*glide+49.*t,930.-571.*lift-65.*glide);
  centre.y+=76.*strike*(1.-smoothstep(4.02,4.39,t));
  centre+=coast*smoothstep(0.,1.,uFlow.x)*vec2(56.*sin(clock*1.15),21.*cos(clock*1.5));
  centre+=vec2(89.*dive,1110.*smoothstep(6.18,7.75,t)+340.*dive*(1.-dive));
  if(tall){
    centre.x=mix(centre.x,940.+128.*glide,smoothstep(2.6,3.97,t)) + 285.*dive;
    centre.y+=60.*leap+357.*smoothstep(5.99,6.62,t);
    scale*=1.-.14*leap;
  }
  p=centre+vec2(q.x,-q.y)*scale;
`;

const swim = `
  vec3 q=vec3(p,z);
  if(id==4.){
    float side=sign(q.z);
    float flap=-.38+.32*sin(live*2.4+.6+side*.65)+.44*smoothstep(3.48,4.88,t);
    flap+=.36*smoothstep(3.76,4.29,t)*(1.-smoothstep(4.29,4.96,t));
    vec2 fin=spin(flap)*vec2(abs(q.z)-.080,q.y+.05);
    q.y=fin.y-.05; q.z=side*(.08+fin.x); q.x+=.023*sin(live*2.4)*f;
  }
  ${pose}
  float arrive=smoothstep(.76+.54*s-.46*x,2.01+.67*s-.6*x,t);
  p=mix(p,vec2(p.x+cos(s*720.)*420.,838.+sin(s*918.)*125.),1.-arrive);
  p+=(1.-arrive)*vec2(92.*sin(s*117.+t*1.7),45.*cos(s*78.+t*1.5));
  float rim=pow(abs(sin(f*6.283+bank)),5.);
  color=mix(vec3(.13,.35,1.),vec3(.15,.92,1.),wave(8.*x+f*6.+t*.76));
  color=mix(color,mauve,wave(x*12.+f*9.-t*.8)*.66);
  float depth=smoothstep(-.08,.068,q.z);
  a=(.14+.45*depth+.24*rim)*(.38+.62*wave(s*63.+live*3.));
  size=(2.4+4.*s*s)*lens;
  if(id==0.){
    if(f>.51) {color=mix(color,vec3(.88,.85,1.),.65); a*=.64;}
    else {color+=.32*rim; a*=1.45;}
    if(x>.244 && f>.87 && f<.98) a*=.27;
  }
  if(id==1.) {a*=1.38;color=vec3(.71,.85,1.);size*=.79;}
  if(id==2.) {a=.57;color=mix(ice,gold,.55);size=2.6;}
  if(id==3.) {a*=1.29;color=mix(vec3(1.,.57,.79),ice,wave(t+x*9.));}
  if(id>=4. && id<7.) {a*=1.44;color=mix(blue,mix(ice,mauve,wave(3.*f+t)),f);size*=.87;}
  if(id==7.) {color=gold; size=57.+54.*exp(-84.*(t-2.55)*(t-2.55));star=1.;a=2.6;}
  if(id==0. && s<.12 && f<.44){
    color=mix(gold,vec3(1.,.88,.77),s*8.);
    a*=1.9;size+=2.;
  }
  if(s>.988 && id!=7.){star=1.;size=12.+28.*pow(wave(s*1700.+live*3.),6.);a*=1.1;color+=.4;}
  color=mix(color,ice,dive*smoothstep(686.,822.,p.y));
  float waterline=tall?357.*smoothstep(1.84,3.97,t):0.;
  a*=smoothstep(.74,1.85,t)*(1.-smoothstep(797.,929.,p.y-waterline))*(.45+.55*arrive);
  a*=1.-.89*strike*smoothstep(505.,569.,p.y)*smoothstep(4.09,4.31,t)*smoothstep(542.,675.,p.x);
  a*=1.-.84*dive*smoothstep(514.,643.,p.y)*(1.-smoothstep(1410.,1650.,p.x))*(1.-smoothstep(6.92,7.11,t));
  if(tall)a*=1.-.93*smoothstep(589.,722.,p.y)*(1.-smoothstep(307.,455.,abs(p.x-960.)));
`;

const water = `
  float d=p.y, x=p.x;
  float swell=sin(7.*x+9.*d-1.6*live)+.56*sin(12.*x-14.*d+live*2.2)+.20*cos(22.*x+25.*d+live*3.7);
  float ring=length(vec2((x+.27)*1.7,d-.27))-.65*(t-1.75);
  float wake=exp(-ring*ring*22.)*smoothstep(1.72,2.2,t);
  float crest=exp(-24.*pow(abs(x+.49-beat*.9),2.))*(1.-smoothstep(.6,1.5,beat));
  swell+=crest*sin(11.*d-beat*8.)*1.3;
  p=vec2(960.+x*1110.+d*22.*sin(live+9.*d),806.+305.*d*d+swell*(13.+43.*d)+wake*25.*sin(ring*42.));
  if(tall)p.y+=smoothstep(1.84,3.97,t)*(357.+370.*d*d);
  distanceZ=(d-.44)*1290.;
  p.x+=uRight.w*(530.*x-304.);
  float breaker=exp(-36.*(d-.41)*(d-.41)-7.*pow(abs(t-1.52-.19*x),2.));
  p.y-=breaker*(76.+21.*swell);
  distanceZ+=breaker*238.;
  float path=exp(-abs(x-.05+.07*swell)*7.);
  color=mix(blue,mauve,wave(5.*x+2.*d+t*.61));
  color=mix(color,ice,sat(.28+.35*swell))+path*.24+crest*.34;
  size=2.6+4.6*d+2.3*s;
  a=(.1+.34*pow(s,3.)+.44*path+.33*wake)*(.33+.67*wave(z*31.+live*3.));
  a+=.54*breaker;
  color+=ice*.57*breaker;
  if(t<2.45){
    float under=length(vec2((x+.95-.38*t)*1.7,(d-.31)*2.6));
    a+=.97*exp(-under*under*3.4)*sin(1.28*t);
    color+=ice*.71*exp(-under*under*3.);
  }
  if(id<.15){a*=1.6;color+=.23;size*=.81;}
  if(s>.997){star=1.;size=48.*d+15.;a=wave(z*92.+t*4.);}
  float wakeLight=exp(-.000012*pow(abs(p.x-1490.+(t-7.28)*760.),2.))*smoothstep(6.58,7.22,t);
  color+=ice*wakeLight;
  a=(a+.37*wakeLight)*(1.-smoothstep(7.36,7.99,t));
`;
const fountain = `
  float launch=1.56+f*.99, age=t-launch;
  float height=210.+z*475.;
  float x=440.+f*408.;
  p=vec2(x+p.x*age*570.,841.-height*age+338.*age*age+p.y*21.);
  distanceZ=565.*(s-.3);
  a=smoothstep(0.,.16,age)*(1.-smoothstep(740.,905.,p.y))*(1.-smoothstep(.55,2.2,age));
  size=2.3+5.9*s*s;
  color=mix(blue,ice,z);
  if(s>.97){star=1.;size=27.;color=vec3(.94,.83,1.);}
  if(t>3.98){
    float dt=t-3.98-.17*f, speed=195.+648.*z;
    p=vec2(296.+127.*aPosition.x+dt*1190.*aPosition.x,834.+dt*(868.*dt-speed));
    p.y+=17.*sin(37.*s);
    a=smoothstep(0.,.06,dt)*(1.-smoothstep(797.,869.,p.y));
    color=mix(ice,vec3(.94,.89,1.),z);
  }
  if(tall && t>3.98)p+=vec2(270.,357.);
  ${shedInk(50,`
    float sink=smoothstep(0.,.44-.16*f,age);
    p=mix(from,vec2((tall?1260.:1470.)+z*116.,(tall?1185.:828.)+32.*sin(63.*s)),sink);
    p.y+=sin(3.14159*sink)*(72.+48.*sin(29.*z));
    color=mix(gold,ice,sink);
    a*=1.-smoothstep(.79,1.,sink);
  `)}
`;

// Spray from the fluke rises in three arcs. Each ray curves into a falling star
// and the same trail opens into a ripple at its own point of contact.
const seaShells=[[4.59,234,312,0x418cff],[4.88,647,177,0x9053ff],[5.11,1046,128,0x6084ff]];
function starTide(add) {
  const rays=88, samples=72;
  const paths=seaShells.flatMap((_,id)=>Array.from({length:rays},(_,j)=>{
    const angle=tau*(j+rand()*.8)/rays;
    const r=j%4?.74+.26*rand():.32+.21*rand();
    return [Math.cos(angle)*r,Math.sin(angle)*r,rand(),id];
  }));
  add(paths.length*samples,i=>[...paths[Math.floor(i/samples)],i%samples/(samples-1)],`
    vec2 centre=vec2(0.);
    float age=live;
    ${seaShells.map(([at,x,y],i)=>`if(id==${i}.){centre=vec2(${x}.,${y}.);age-=${at};}`).join('\n')}
    if(tall)centre=vec2(657.+id*245.,68.-id*137.);
    float lag=f*(.28+.25*z);
    // The shorter, inner rays ignite just after the outer shell.
    float elapsed=max(0.,age-(length(p)<.6?.13:0.));
    p*=vec2(1.1+.43*id,1.)*(id==0.?202.:id==1.?153.:102.);
    float dt=elapsed-min(lag,elapsed*f*.91);
    float fall=1.29+.72*z;
    float u=sat(dt/fall);
    float open=1.-exp(-6.2*dt);
    vec2 scatter=vec2(cos(81.*s),sin(81.*s));
    vec2 ray=spin(.23*open)*p;
    float wind=52.+115.*z+165.*id;
    float landing=centre.x+ray.x-wind;
    float sea=(tall?1188.:831.)+105.*wave(129.*z);
    p=centre+ray*open;
    p.y+=(sea-centre.y-ray.y)*u*u*u;
    p.x-=wind*u*u;
    p+=scatter*(.5+4.*f*f+2.*u);
    p.x+=u*(1.-u)*36.*sin(6.*dt+21.*z);
    color=mix(mix(vec3(.03,.29,1.),vec3(.59,.08,1.),wave(id*3.+12.*z)),mix(ice,vec3(1.,.8,1.),z),.72*(1.-sqrt(f)));
    size=4.8+2.*s;
    color=mix(color,vec3(.89,.96,1.),1.-smoothstep(.018,.19,dt));
    a=smoothstep(0.,.068,dt)*(.36+.88*wave(31.*s+live*19.))*(1.-.93*f);
    a*=1.-.25*smoothstep(.44,.92,age);
    if(f==0.){star=step(.42,z);size=10.+star*(8.+22.*z);a*=1.7;}
    if(age<0.){
      float launch=sat(1.+(age-.44*f-.032*z)/(live-age-4.03));
      p=mix(tall?vec2(566.,1183.):vec2(296.,826.),centre,launch)+vec2(-98.+24.*z,-166.)*sin(3.14159*launch);
      p+=scatter*(2.+19.*f*f);
      color=mix(ice,mauve,.48*id*launch);
      a=.28*smoothstep(0.,.16,launch)*(1.-f);
      if(f==0. && z>.96){size=59.;a=1.35*smoothstep(.03,.21,launch);}
    }else if(dt>=fall){
      float splash=dt-fall, theta=6.283*fract(f*9.);
      p=vec2(landing,sea)+splash*vec2(294.*cos(theta),39.*sin(theta))+scatter*3.;
      a=.72*(1.-smoothstep(.0,.37,splash));
      color=mix(ice,vec3(.76,.61,1.),z);
      star=0.;size=6.+s*2.;
      if(f<.24){
        p=vec2(landing,sea)+vec2(129.*scatter.x,1150.*splash-186.-192.*s)*splash;
        a=(1.-smoothstep(.04,.29,splash))*(.6+.8*s);
        size=f==0.?28.:5.+s*4.;
      }
    }
    // Leave clear water around the title, even if two rows of names are held.
    a*=1.-.97*smoothstep(464.,581.,p.y)*(1.-smoothstep(774.,tall?1220.:850.,p.y))*(1.-smoothstep(603.,790.,abs(p.x-960.)));
    a*=1.-.79*smoothstep(284.,429.,p.x)*smoothstep(108.,235.,p.y)*(1.-smoothstep(455.,520.,p.y));
  `,4.03,8.03);
}
const starlight = `
  if(tall)p=vec2(960.,540.)+(p-vec2(960.,540.))*vec2(.75,1.98)/uView.xy;
  p+=vec2(22.*z*t+14.*sin(live+s*43.),-27.*t*z+9.*sin(f*41.+live));
  color=mix(mix(blue,ice,s),gold,step(.74,f));
  size=1.7+s*s*5.2;
  a=(.23+.77*wave(live*(1.+2.*s)+f*101.))*(.38+.6*z);
  if(id>.944){star=1.;size=14.+pow(s,4.)*56.;color+=.25;}
  if(id>.993){star=0.;size=32.+90.*s;a*=.28;}
  if(dust>0.){
    vec2 uv=vec2(.05+.9*id,.31+.44*f);
    if(tall)uv.y+=uPage.y*f/360.;
    float ink=texture2D(uNames,vec2(uv.x,tall?uv.y*.5:uv.y)).a;
    if(ink>.19){
      float u=smoothstep(s*.27,1.,dust);
      vec2 from=titlePoint(vec2(220.,515.)+uv*vec2(1480.,360.));
      p=mix(from,vec2(960.+385.*cos(z*38.),258.+130.*sin(f*29.)),u);
      p.x+=sin(u*3.142)*97.*sin(z*58.);
      color=mix(gold,vec3(1.,.97,.82),s);
      star=step(.89,z);size=5.+4.*s+star*26.;
      a=smoothstep(0.,.14,dust)*(1.-smoothstep(.64,1.,dust));
    }
  }
`;

// Two streams of dust shed by the flukes, suspended in the older poses of the wake.
const stream = `
  float u=f, now=t;
  t-=u*1.38;
  vec3 q=vec3(-.46,.011,id*.086);
  vec2 noise=p;
  ${pose}
  p+=vec2(-u*530.,(196.+id*74.)*u+80.*u*sin(9.*u+live*1.42));
  p+=(14.+99.*u)*noise;
  a=.74*(1.-u)*smoothstep(2.58,3.53,now)*(1.-smoothstep(6.,7.39,now))*(1.-smoothstep(730.,840.,p.y));
  a*=1.-smoothstep(6.13,6.88,now);
  color=mix(id<0.?vec3(.83,.08,.86):vec3(.08,.23,1.),vec3(.16,.81,1.),z*z);
  size=2.+4.9*s;
  if(s>.975){star=1.;size=32.;color=gold;}
  // A bow wave leads the lens over the crest before the whale surfaces.
  if(now<2.36){
    float v=id*f, at=now-.26*v, run=smoothstep(.05,1.88,at);
    float curl=sin(3.8*v+6.28*run);
    distanceZ=-260.+525.*sin(3.14*run)+v*180.;
    p=vec2(1200.-650.*run+v*690.,855.-88.*run+35.*curl+25.*v*v-16.*z);
    p+=noise*(12.+105.*f*f+50.*pow(s,6.));
    a=smoothstep(.01,.32,at)*(1.-smoothstep(1.42,2.14,now))*(1.-f)*(.37+.71*s);
    size=3.+4.*s+star*28.;
    color=mix(ice,vec3(.51,.44,1.),f);
    if(s>.975)color=gold;
  }
`;

const rain = `
  float age=f*1.85;
  t-=age;
  vec3 q=vec3(p.x,p.y,z);
  ${pose}
  p+=vec2(-105.*age+31.*age*sin(s*71.),205.*age*age);
  a=smoothstep(2.16,2.92,t)*(1.-smoothstep(3.78,4.42,t))*(1.-smoothstep(719.,850.,p.y));
  a*=sin(f*3.14159)*(.25+.52*wave(30.*f+s));
  color=mix(ice,gold,step(.71,s));size=2.8+3.1*s;
  if(s>.945){star=1.;size=25.;}
`;

// A thin gold and blue spiral curves behind the breach and passes in front of the waves.
const ribbon = `
  float u=f*5.1-1.4;
  float progress=smoothstep(.06,3.9,t);
  float arc=u+.47*t;
  vec2 drift=p;
  p=vec2(880.+915.*cos(arc),621.+229.*sin(arc)-.21*(915.*cos(arc)));
  p.y+=id*26.*cos(4.*u+t)+id*9.;
  p+=drift*(7.+22.*wave(u*3.));
  distanceZ=-189.+353.*sin(arc);
  float head=progress-f;
  a=smoothstep(0.,.04,head)*(1.-smoothstep(.11,.48,head))*(1.-smoothstep(3.65,4.95,t));
  a*=.28+.61*wave(t*3.+s*174.);
  size=1.5+3.*z;color=mix(ice,gold,step(0.,id));
  if(s>.968){star=1.;size=12.+38.*z;}
  // The nose breaks the surface first. The flukes send a second ring through the wake.
  if(t>6.57){
    float age=t-(id>0.?6.57:7.29), theta=f*6.283;
    float r=max(0.,age)*(id>0.?780.:1090.);
    vec2 splash=vec2(id>0.?1640.:1434.,837.);
    p=splash+r*vec2(cos(theta),.17*sin(theta))+drift*(5.+26.*s);
    p.y+=4.*sin(20.*theta+live*7.);
    color=mix(ice,gold,z);
    size=5.+4.*z+star*27.;
    a=smoothstep(0.,.09,age)*(1.-smoothstep(.25,1.03,age))*(.6+.96*s);
    if(z>.58){
      float dt=age-.14*fract(z*81.);
      float angle=sign(s-.5)*(.42+.74*fract(s*19.)+.1*sin(50.*f));
      float speed=290.+768.*f*f;
      p=splash+vec2(sin(angle)*(dt*speed+47.),dt*(1080.*dt-speed*cos(angle)));
      a=smoothstep(0.,.074,dt)*(1.-smoothstep(785.,858.,p.y));
      star=step(.968,f);size=4.+2.*s+star*28.;
      color=mix(ice,vec3(.98,.98,1.),s);
    }
    if(tall)p+=vec2(id>0.?-248.:-150.,357.);
    exitFade=1.-smoothstep(7.65,8.,t);
  }
`;

// Precompute a dark blue dust lane and long curtains of light, independent of the transparent overlay.
function night() {
  const canvas=document.createElement('canvas');
  canvas.width=1920;canvas.height=1080;
  const c=canvas.getContext('2d'), pixels=c.createImageData(1920,1080);
  const noise=Float32Array.from({length:65536},rand);
  const at=(x,y)=>noise[(x&255)+((y&255)<<8)];
  function field(x,y) {
    const i=Math.floor(x), j=Math.floor(y);
    const u=ease(0,1,x-i),v=ease(0,1,y-j);
    return (at(i,j)*(1-u)+at(i+1,j)*u)*(1-v)+(at(i,j+1)*(1-u)+at(i+1,j+1)*u)*v;
  }
  for(let y=0,k=0;y<1080;y++) for(let x=0;x<1920;x++) {
    const u=x/1920, v=y/1080;
    const warp=field(u*5,v*4);
    let nebula=0;
    for(let a=.54,n=5;a>.007;a*=.55,n*=2.13) nebula+=field(u*n+warp*1.8,v*n+warp)*a;
    const d=v-.69+.53*u+.094*Math.cos(u*5.3)+.19*(warp-.5);
    const dust=Math.exp(-Math.abs(d)*7)*(nebula**3)*3.5;
    const dawn=Math.exp(-((v-.758)**2)*52)*(1.25-Math.abs(u-.5));
    const mist=(.3+nebula)*Math.sin(v*Math.PI);
    const hue=.5+.5*Math.cos(7*u+1.4*nebula);
    const grain=rand()*2;
    const r=3+mist*9+dust*(10+37*hue)+dawn*19+grain;
    const g=6+mist*16+dust*(46-26*hue)+dawn*49+grain;
    const b=23+mist*42+dust*83+dawn*69+grain;
    pixels.data[k++]=tier===30 ? b*.75 : r;
    pixels.data[k++]=tier===30 ? r*.81 : tier===40 ? b*.64 : g;
    pixels.data[k++]=tier===30 ? b*.65+g*.31 : tier===40 ? b*.79 : b;
    pixels.data[k++]=255;
  }
  c.putImageData(pixels,0,0);
  c.globalCompositeOperation='lighter';
  for(let i=0;i<11900;i++){
    const u=rand(), x=u*1920, y=1080*(.69-.53*u-.094*Math.cos(u*5.3)+(rand()+rand()+rand()-1.5)*.34);
    c.fillStyle='rgba(182,219,255,'+(.12+rand()*.5)+')';
    const r=.35+rand()**6*1.34;
    c.fillRect(x,y,r,r);
  }
  return canvas;
}

// Thin, staggered star trails, each with a single bright leading point.
const meteors = `
  float age=live-.18-id*.689;
  if(uFlow.x>0.) age=mod(age+1.5,7.)-1.5;
  float u=sat(age*.78);
  float angle=.37+.12*sin(id*34.);
  float dist=840.*u-375.*f;
  vec2 head=vec2(1600.+810.*sin(id*15.31),-50.+166.*sin(id*1.55));
  if(tall)head.y-=289.;
  p=head+vec2(-1.,angle)*dist+(p-.5)*vec2(2.,1.+f*10.);
  distanceZ=-920.;
  color=mix(gold,ice,wave(id*29.));
  a=smoothstep(0.,.25,age)*(1.-smoothstep(.64,1.38,age))*(1.-f)*.69;
  size=2.1+1.45*z;
  if(f<.0025){star=1.;size=64.;a*=1.5;}
`;
