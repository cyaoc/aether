// Each whorl shares the same axis. Side shoots taper with the distance to the tip.
function canopy() {
  const fir=[], pendants=[];
  for(let row=0;row<8;row++){
    const count=11+row*3, offset=rand()*tau, width=110+row*62;
    for(let j=0;j<count;j++){
      const angle=offset+(j+rand()*.36)*tau/count;
      const reach=width*(.91+.11*rand()), drop=113+row*7+rand()*12;
      const fork=185+row*65+rand()*12;
      for(let k=0;k<=32;k++){
        const u=k/32, side=k%2?1:-1;
        const heading=angle+.16*u*u, r=u*reach;
        const y=fork+drop*(1-(1-u)**1.64)-24*u**6;
        const spread=(1-u)*(.25+.17*rand());
        const lift=rand()*30-23;
        for(let i=0;i<34;i++){
          const v=rand(), fuzz=rand()**2*(1-v);
          const radius=r+reach*spread*v+fuzz*22;
          const theta=heading+side*(spread*v*1.6+fuzz*.123);
          fir.push([theta,radius,y+lift*v+fuzz*15-7*v**4,u,rand()]);
        }
        if(k===32 && j%3===0) pendants.push([heading,r,y,22+rand()*52,rand()]);
      }
    }
  }
  return {fir,pendants};
}

// The gold tip is the second strand of the same helix the branches grow from.
function goldAt(t) {
  const u=Math.max(0,Math.min(1,(t-.54)/2.62));
  const r=560*(1-u)*ease(0,.13,u);
  return [-r*Math.cos(16*u),895-710*u,-r*Math.sin(16*u)];
}

function aimTree(t) {
  const turn=ease(.54,3.62,t), enter=ease(1.68,2.33,t), bend=ease(2.22,2.94,t);
  const meet=ease(2.82,3.32,t), lift=ease(3.17,3.50,t), crest=ease(3.25,3.86,t), pull=ease(4.13,4.85,t);
  const yaw=-.68+1.54*turn+.58*enter-1.87*bend+.29*crest+.14*pull;
  const pitch=-.05-.06*turn+.20*enter-.91*enter**3+.31*bend-.58*meet+crest+.17*pull;
  const roll=.19*Math.sin(Math.PI*enter)-.24*Math.sin(Math.PI*bend);
  const zoom=1+(1.78*enter*enter+1.67*crest)*(1-pull)**2;
  const d=(4400*Math.pow(233/4400,enter)-43*bend-51*lift+113*ease(3.46,3.91,t))*Math.pow(4400/252,pull);
  const [gx,gy,gz]=goldAt(t);
  const y=540+(gy+34-540)*enter-34*meet-49*lift+404*pull/zoom;
  aim(.67*enter*gx,y,.58*enter*gz,d,zoom,yaw,pitch,roll);
}

// Fold a translucent ribbon in the sky. Its lower hem glows green, fading to violet above.
function aurora(layer) {
  const uv=[];
  for(let i=0;i<=960;i++)uv.push(i/960,0,i/960,1);
  const geometry=new PIXI.Geometry({topology:'triangle-strip',attributes:{aPosition:uv}});
  const shader=PIXI.Shader.from({gl:{vertex:`
    precision highp float;
    attribute vec2 aPosition;
    uniform float uTime;
    varying vec2 veil;
    void main(){
      float u=aPosition.x, v=aPosition.y, t=uTime-4.15;
      float phase=u*17.+2.25*sin(8.*u+.49*t)+.64*t;
      float x=(u-.5)*2.34+.018*sin(phase*1.8);
      float hem=295.+82.*sin(9.*u+.4*t)+69.*sin(phase)+23.*sin(phase*3.2);
      float h=304.+78.*sin(phase*1.5)+42.*sin(44.*u-t);
      gl_Position=vec4(x*(1.+.12*v),1.-(hem-h*v)/540.,0.,1.);
      float folds=.7+.21*sin(1.8*phase+t)+.14*sin(69.*u+phase*3.)+.09*sin(253.*u-t)+.08*sin(734.*u+phase);
      veil=vec2(v,folds*smoothstep(.08,.52,abs(x)));
    }`,fragment:`
    precision highp float;
    varying vec2 veil;
    uniform float uGlow;
    void main(){
      float v=veil.x;
      float a=smoothstep(0.,.24,v)*(1.-smoothstep(.24,.97,v))*veil.y*uGlow;
      vec3 color=mix(vec3(.08,1.,.76),vec3(.32,.23,1.),smoothstep(.22,.75,v));
      gl_FragColor=vec4(color,1.)*a;
    }`},resources:{sky:{uTime:{value:0,type:'f32'},uGlow:{value:0,type:'f32'}}}});
  const mesh=layer.addChild(new PIXI.Mesh({geometry,shader}));
  mesh.blendMode='add';
  return (t,light,drift)=>{
    const sky=shader.resources.sky.uniforms;
    // Follow the fireworks through name changes, but wait for the tree to leave before fading.
    const live=t+drift;
    const dim=ease(6.3,6.54,live)*(1-ease(7.5,8,live));
    sky.uTime=live;
    sky.uGlow=ease(4.2,4.85,t)*(1-.7*dim)*(1-ease(8,8.6,t))*(light?.09:.32);
    mesh.visible=sky.uGlow>0;
  };
}

function wishingTree(batch) {
  const {fir,pendants}=canopy();
  function add(count,sample,motion) {
    batch(count,sample,`
      ${motion}
      ${projectCamera}
      a*=smoothstep(.44,.58,t);
    `);
  }

  add(36000,i=>[rand()-.5,rand(),rand(),i%8,rand()],`
    float r=fract((live-1.)*.32+id*.125);
    float theta=6.283*f;
    p=vec2(960.+(1030.*r+z*6.)*cos(theta),900.+(120.*r+z*4.)*sin(theta));
    p.y+=sin(p.x*.022+3.*live)*r*5.+aPosition.x*(23.*r+9.)+6.*sin(theta*5.+3.*live)*r;
    color=mix(blue,gold,z*z);
    a=smoothstep(0.,.15,t-.51-r*1.28)*smoothstep(0.,.074,r)*(1.-r)*(.26+.42*s);
    a*=(.4+.6*wave(theta*7.+id*17.+live))*(1.-smoothstep(7.4,8.6,t));
    size=1.8+2.6*s;
    if(s>.985){star=1.;size=22.;}
  `);

  // Both moving tips and the particles they leave behind share a 3-D path.
  const spiral=`
    float angle=16.*u+3.14159*lane;
    float radius=(1.-u)*560.*smoothstep(0.,.13,u);
    vec3 curl=vec3(960.+radius*cos(angle),895.-710.*u,radius*sin(angle));
  `;
  add(13600,i=>[rand()-.5,rand()-.5,rand(),i%2,rand()],`
    float rise=t-.54-.74*f;
    float u=sat(rise/2.62), lane=id;
    ${spiral}
    distanceZ=curl.z;
    p=curl.xy+p*(6.+(34.+133.*z*z)*f);
    color=mix(ice,vec3(1.,.57,.13),id);
    float chase=smoothstep(1.61,2.15,t)*(1.-smoothstep(2.72,3.1,t));
    size=(2.5+4.*s)*(1.+.37*id*chase);
    a=smoothstep(-.015,.134,rise)*(1.-smoothstep(.94,.997,u))*(1.-f)*.81;
    if(s>.99){size=22.+48.*z;star=1.;}
    if(f<.001){
      float lift=smoothstep(3.15,3.38,t);
      p.y-=49.*lift;
      a=smoothstep(-.015,.134,rise)*(1.-smoothstep(3.36,3.67,t));
      color=mix(color,vec3(1.,.89,.63),smoothstep(3.1,3.21,t));
      size=102.+54.*id*chase+49.*exp(-367.*(t-3.16)*(t-3.16));
      star=1.;
    }
  `);

  const project=`
    float theta=p.x+.26*live, r=p.y;
    float depth=-dot(vec2(cos(theta),sin(theta)),uForward.xz);
    distanceZ=r*sin(theta);
    p=vec2(960.+r*cos(theta),z);
  `;
  const dissolve=`
    float behind=(1.-smoothstep(260.,525.,abs(p.x-960.)))*smoothstep(456.,586.,p.y)*(1.-smoothstep(811.,905.,p.y));
    a*=1.-.86*behind*smoothstep(4.82,5.57,t);
    if(t>8.){
      float lift=sat((875.-p.y)/690.);
      float grain=fract(127.*s);
      float u=smoothstep(8.+.26*lift+.13*s,8.44+.12*s+.08*grain,t);
      float draw=smoothstep(.0,.34,u), side=sign(p.x-960.);
      p=mix(p,vec2(960.,136.),u);
      float v=sat((p.y-136.)/760.);
      float curl=4.8*(.65-v)+3.2*(t-8.33)+.19*sin(71.*f);
      float span=side*sqrt(v)*(662.+46.*cos(227.*s));
      p.x=mix(p.x,960.+span*cos(curl),draw);
      p+=sin(3.14159*u)*grain*grain*86.*vec2(cos(s*351.),sin(f*173.));
      distanceZ=mix(distanceZ,span*sin(curl),draw);
      color=mix(color,mix(ice,vec3(1.,.59,.14),step(0.,side)),draw);
      float lightTrail=(.12+.61*step(.97,f))*(1.-smoothstep(.64,1.,s));
      a=mix(a,lightTrail,draw)*(1.-smoothstep(.78,1.,u))*(1.-smoothstep(8.41,8.59,t));
      size*=1.-.22*u;
    }
  `;
  const branches=`
    ${project}
    float h=sat((895.-z)/710.);
    float age=t-.58-2.62*h-.17*id-.18*f;
    float light=smoothstep(1.15+2.44*h,1.67+2.44*h,t);
    float pulse=exp(-75.*pow(abs((t-4.11)*1.55-(1.-h)),2.));
    float rim=smoothstep(.68,.97,id);
    float inside=smoothstep(2.,2.32,t)*(1.-smoothstep(3.25,3.75,t));
    float frost=wave(17.*theta+z*.018);
    color=mix(vec3(.022,.32,.86),vec3(.22,.86,1.),f);
    color=mix(color,mauve,.52*frost);
    color=mix(color,vec3(.35,.83,1.),rim*.6);
    color=mix(color,vec3(1.,.46,.25),step(.87,f)*light);
    a=smoothstep(-.13,.05,age)*mix(.13+.87*smoothstep(-.27,.64,depth),.47+rim*1.55,inside);
    if(age<.34){
      float grown=smoothstep(-.12,.34,age);
      float u=min(h,sat((t-.54)/2.62)), lane=step(.5,s);
      ${spiral}
      distanceZ=mix(curl.z,distanceZ,grown);
      p=mix(curl.xy+32.*vec2(sin(s*51.),cos(f*39.)),p,grown);
      color=mix(mix(ice,gold,lane),color,grown);
    }
    color=mix(color,gold,.68*pulse);a*=1.+pulse;
    a*= (.22+.48*id+.64*rim+.25*light)*(.48+.52*wave(4.*live+s*94.));
    float sparkle=exp(-95.*pow(abs(1.-h-beat*1.21),2.));
    float dt=live-6.54;
    float response=exp(-49.*pow(abs(dt-.00051*length(p-vec2(960.,316.))),2.))*smoothstep(-.01,.06,dt);
    a*=1.-.41*smoothstep(-.34,-.04,dt)*(1.-smoothstep(0.,.08,dt))+.72*response;
    color=mix(color,vec3(1.,.69,.32),response*(.58+.39*rim));
    color=mix(color,gold,.63*sparkle);a*=1.+1.1*sparkle;
    size=2.1+s*3.8+rim*1.1;
    if(s>.996){star=1.;size=17.+30.*wave(5.*live+z);color=mix(ice,gold,f);}
    ${dissolve}
  `;
  add(fir.length,i=>fir[i],branches);
  add(28500,()=>fir[Math.floor(rand()*fir.length)],branches+`
    distanceZ=0.;
    float ripple=(904.-p.y)*(tall?.36:.245);
    p=vec2(p.x+ripple*.17*sin(1.5*ripple+2.*live)+24.*s,905.+ripple+4.*cos(p.x*.021+t)+f*4.);
    size*=1.6;a*=.63*wave(ripple*43.+live*2.)*(1.-smoothstep(48.,192.,ripple));
  `);
  add(pendants.length*170,i=>{
    const [angle,r,y,len,key]=pendants[Math.floor(i/170)];
    const u=Math.min(1,(i%170)/166);
    return [angle,r,y+len*u,u,key];
  },`
    ${project}
    p.x+=5.*sin(live*2.+theta*11.);
    color=mix(gold,vec3(1.,.98,.91),f);
    size=2.2;
    float age=t-1.27-2.62*sat((895.-z)/710.)-.21*f;
    a=smoothstep(0.,.29,age)*smoothstep(-.1,.29,depth)*.41;
    if(id==1.){size=39.+40.*wave(4.*live+64.*f);star=1.;a*=1.62;}
    ${dissolve}
  `);

  // As the thread turns away, only the two outer arcs remain visible.
  add(24300,i=>[(rand()-.5)**3,(rand()-.5)**3,rand(),i%3,rand()],`
    float angle=21.*f+.51*live+.042*id;
    float radius=(1.-f)*(575.+13.*id)+12.;
    float face=sin(angle);
    distanceZ=radius*face;
    float trail=(t-1.71)*.46-f;
    p=p*(16.+206.*z*z)+vec2(960.+radius*cos(angle),833.-652.*f+id*6.);
    size=2.3+3.55*s;
    color=mix(vec3(1.,.24,.03),vec3(1.,.72,.26),s);
    a=smoothstep(-.015,.018,trail)*(.69+.58*exp(-max(0.,trail)*6.))*(1.-.84*f);
    a*=(.28+1.27*abs(face))*mix(smoothstep(.81,.996,abs(cos(angle))),1.,smoothstep(-.19,.06,face));
    if(s>.979){size=17.+31.*wave(7.*live+f*17.);star=1.;a*=1.6;}
    ${dissolve}
  `);

  // Ten triangular facets meet at a raised centre. Light catches alternating bevels.
  const tips=Array.from({length:10},(_,i)=>{
    const r=i%2?36:87;
    return [r*Math.sin(i*tau/10),-r*Math.cos(i*tau/10)];
  });
  add(17900,i=>{
    const side=i%10, [x,y]=tips[side], [dx,dy]=tips[(side+1)%10];
    const r=i%7===0?1:Math.sqrt(rand()), u=i%9===0?0:rand();
    return [r*(x+(dx-x)*u),r*(y+(dy-y)*u),38*(1-r),side,r];
  },`
    float yaw=.4*sin(2.46*live)*smoothstep(4.12,4.91,t), flash=exp(-110.*(t-4.15)*(t-4.15));
    // Each stream feeds the two facets of its own point, starting at the joined spark.
    float spoke=6.283*floor((id+1.)*.5)/5.-1.571;
    float grow=smoothstep(3.52,3.92,t-.04*f);
    flash+=exp(-940.*(t-8.56)*(t-8.56));
    float gather=smoothstep(3.85,4.12,t)*(1.-smoothstep(4.12,4.18,t));
    float scale=grow*(1.-.12*gather+.12*smoothstep(8.31,8.51,t))*(1.-smoothstep(8.51,8.63,t));
    distanceZ=(z*cos(yaw)-p.x*sin(yaw))*scale;
    p.x=p.x*cos(yaw)+z*sin(yaw);
    if(tall)p.y*=uView.x/uView.y;
    vec2 path=spin(.29*(1.-s))*vec2(cos(spoke),sin(spoke));
    path=path*(94.+13.*f)*s+vec2(sin(f*417.),cos(s*98.))*(2.+6.*s);
    vec3 rays=(uRight.xyz*path.x+uDown.xyz*path.y)*smoothstep(3.29,3.62,t)*(1.-grow);
    distanceZ+=rays.z;
    p=vec2(960.,185.-49.*smoothstep(3.15,3.38,t))+p*scale*(1.+.07*flash)+rays.xy;
    color=mix(vec3(1.,.32,.03),vec3(1.,.98,.73),wave(id*3.14+yaw*4.));
    a=smoothstep(3.34,3.61,t)*(.36+.47*wave(id*3.14+.85+yaw*2.3)+.33*flash+.35*step(.99,f));
    a*=mix(.17+.55*s,1.,grow)*(1.-.43*gather);
    if(t>8.51)a*=scale*scale;
    size=1.8+.8*grow+1.7*s+1.1*flash;
    color+=vec3(.44,.34,.27)*wave(5.*live+.1*p.x+.09*p.y)*(.6+.4*sin(29.*f));
    if(s>.999){star=1.;size=74.+95.*flash;}
  `);

  // The lens pulls back during the shock wave. Keep the advancing rim in screen space.
  batch(5600,()=>[rand()*tau,rand(),rand(),0,rand()],`
    float age=t-4.15, u=sat(age/.58);
    float radius=181.+1120.*u*(2.-u);
    float lag=f*f*(.06+.46*z);
    vec2 centre=vec2(960.,540.-404.*smoothstep(4.13,4.85,t));
    p=centre+radius*(1.-lag)*vec2(cos(p.x),.77*sin(p.x));
    a=smoothstep(0.,.045,age)*(1.-smoothstep(.1,.56,age))*(.24+.84*s)*(1.-.72*f);
    size=3.+5.*s;color=mix(vec3(1.,.54,.12),vec3(1.,.97,.85),1.-f);
    if(s>.977){star=1.;size=23.+28.*z;}
  `,4.15,4.72);
  fireworks(batch);
  wishPen(batch);
  add(2100,()=>[rand()*2150-120,rand()*1200,rand(),rand(),rand()],`
    distanceZ=1270.*z-544.;
    p+=vec2(72.*sin(live*.73+f*47.),(24.+69.*z)*live);
    p.y=mod(p.y,1200.)-60.;
    color=mix(ice,vec3(.98,.96,1.),f);
    size=2.+8.*z*z;
    a=(.16+.48*wave(s*52.+live*3.))*.63;
    if(s>.965){star=1.;size=18.+45.*f;}
    ${dissolve}
  `);

  // The same spark lands at the lake and leaves from the crown above the next transition.
  batch(5200,()=>[rand()-.5,rand()-.5,rand(),rand(),rand()],`
    if(t>8.5){
      blend=0.;
      exitFade=1.-smoothstep(8.84,9.,t);
      float age=t-8.57-.235*f;
      float u=pow(sat(age/.37),1.36);
      vec2 path=vec2(960.+923.*u,136.+127.*sin(3.14159*u)-106.*u);
      if(tall)path=vec2(960.+492.*u,136.+63.*sin(3.14159*u)-221.*u);
      p=path+p*(5.+94.*f*f)+vec2(0.,(z-.5)*sin(f*9.)*36.*f);
      color=mix(vec3(1.,.53,.17),vec3(1.,.97,.76),s);
      if(z<.19){color=ice;p.y+=35.*f;}
      a=smoothstep(-.015,.026,age)*(1.-smoothstep(.32,.38,age))*(1.-f)*.79;
      size=2.4+4.2*s;
      if(s>.976){star=1.;size=22.+23.*z;}
      if(f<.002){star=1.;size=191.-124.*u;}
    }else{
      float age=t-.31*f;
      float u=pow(sat(age/.54),1.31);
      vec2 trail=vec2(960.-613.*(1.-u)*(1.-u)+76.*sin(6.283*u),92.+795.*u);
      if(tall)trail.x+=203.*(1.-u)*(1.-u);
      float ripple=sat((age-.54)/.36);
      p=trail+p*(6.+78.*f*f)+ripple*(2.-ripple)*391.*vec2(cos(z*6.283),.14*sin(z*6.283));
      color=mix(vec3(1.,.49,.14),vec3(1.,.98,.83),s);
      a=smoothstep(0.,.09,age)*(1.-smoothstep(.54,.9,age))*(1.-f)*.74;
      size=2.2+4.*s;
      if(f<.002){star=1.-smoothstep(.54,.61,age);size+=star*(131.+66.*u);}
    }
  `);

  // Build each foreground bough in the camera basis at the time we pass it.
  // Its needles and hanging star then stay in tree space as we fly by.
  const boughs=[[2.18,290,-1],[2.55,187,1],[3.38,118,-1]].map(([at,dist,side],i)=>{
    aimTree(at);
    const axes=[0,1,2].map(k=>[eye[k]+dist*forward[k],right[k],down[k],forward[k]]);
    return (u,dx,dy,dz)=>{
      const x=side*((i===2?2.32:1.96)-1.67*u+dx);
      const y=-.74+.44*Math.sin(2.05*u)+.065*u+dy, z=.8*(u-.68)+dz;
      return [...axes.map(([origin,r,d,f])=>origin+dist*(r*x+d*y+f*z)),at];
    };
  });
  add(7800*boughs.length,i=>{
    const n=Math.floor(i/7800), k=i%7800;
    const u=k<600?rand():Math.floor((k-600)/72)/100;
    const v=k<600?0:((k-600)%72+rand())/72;
    const angle=Math.floor((k-600)/72)*2.4;
    const len=(.60-.39*u)*(.87+.13*Math.sin(5*angle))*v;
    const needle=boughs[n](u,-len*.87,len*(Math.sin(angle)-.28*v)+.003*(rand()-.5),len*.52*Math.cos(angle));
    return [...needle,.68*u+.32*v];
  },`
    float age=t-id;
    float grow=smoothstep(-.46,-.21,age-.17*f);
    p.x+=960.;distanceZ=z;
    p+=(1.-grow)*vec2(76.*sin(s*53.),-46.-68.*s);
    a=grow*(1.-smoothstep(.14,.39,age))*(.67+.47*s);
    color=mix(vec3(.035,.36,.75),ice,s*s)+.17*wave(9.*live+42.*f);
    size=3.1+2.6*s;
    if(s>.997){star=1.;size=23.+28.*f;color=gold;}
  `);
  add(6000,i=>{
    const n=Math.floor(i/3000);
    const [x,y]=tips[i%10], [X,Y]=tips[(i+1)%10], u=rand();
    const r=i%3?Math.sqrt(rand()):1, string=i%3000<370;
    const span=n ? .00155 : .0023;
    const dx=string?0:r*(x+u*(X-x))*span, dy=string?u*.21:.21+span*(87+r*(y+u*(Y-y)));
    return [...boughs[n](n ? .56 : .68,dx,dy,-.18*dy+.05*dx),string?0:r];
  },`
    p.x+=960.;distanceZ=z;
    float age=t-id;
    a=smoothstep(-.31,-.09,age)*(1.-smoothstep(.11,.35,age))*(.27+.72*f);
    color=mix(ice,gold,step(2.4,id))+.33*wave(z*.37+live*11.);
    size=2.1+1.6*s;
    if(s>.995 && f>.94){star=1.;size=21.+36.*wave(19.*t+s*81.);a*=2.;}
  `);
}

// Each streak samples the same moving ember at successively earlier times.
// The main shell opens in pairs. Every third trail belongs to the delayed inner crown.
const shells=[
  // burst time, x, y, glow
  [4.98,367,321,0xfcb284],[5.16,1627,362,0x7a97ff],
  [5.33,1392,202,0xd992ff],[5.57,770,248,0x83c5ff],
  [6.54,960,316,0xffb553]
];
function fireworks(add) {
  const paths=[], tips=[];
  for(let id=0;id<shells.length;id++){
    const big=id===4, count=big?288:72;
    for(let i=0;i<count;i++){
      const inner=big && i%3===0, group=Math.floor(i/3);
      const angle=big?group*2.4+.056*rand()+(inner?.85:0):i*2.4;
      const depth=2*rand()-1, r=Math.sqrt(1-depth*depth)*(.83+.17*rand());
      const dx=big?(inner?607:1030):[196,158,119,92][id];
      const dy=big?(inner?278:455):dx;
      const x=dx*r*Math.cos(angle),y=dy*r*Math.sin(angle)-(big?(inner?84:97):0);
      const delay=(inner?.225:0)+.028*rand();
      const at=shells[id][0]+delay;
      paths.push([x,y,at,id]);
      if(big && !inner && Math.abs(x)>460 && y>-410 && y<12)tips.push([x,y,at]);
    }
  }
  // Use the same ballistic path to release the smaller bursts from the moving tips.
  const flight=`
    float spread=1.-exp(-elapsed*(willow?5.15:6.8));
    float gravity=willow?242.+135.*key:144.;
    if(tall)p.x*=.62;
    p=centre+p*spread+elapsed*elapsed*vec2(33.+46.*key,gravity);
    if(willow)p.x+=9.*sin(17.*elapsed+32.*key)*smoothstep(.32,.94,elapsed);
  `;
  const samples=82;
  const clearName='a*=1.-smoothstep(493.,652.,p.y)*(1.-smoothstep(635.,805.,abs(p.x-960.)));';
  add(paths.length*samples,i=>[...paths[Math.floor(i/samples)],i%samples/(samples-1)],`
    vec2 centre=vec2(0.);
    ${shells.map(([,x,y],i)=>`if(id==${i}.)centre=vec2(${x}.,${y}.);`).join('\n')}
    if(tall)centre.x=960.+(centre.x-960.)*.57;
    float age=live-z;
    if((age<0. || age>2.26) && uBridge.x==0.){
      gl_Position=vec4(2.,2.,0.,1.);gl_PointSize=1.;tint=vec4(0.);return;
    }
    bool willow=id==4.;
    bool mirror=s<.077;
    float key=fract(z*326.7), heat=wave(312.*z+12.*live);
    float trail=willow?.42+.37*key:.24;
    float lag=f*min(trail,max(0.,age)*.96);
    float elapsed=max(0.,age-lag);
    ${flight}
    vec2 jitter=vec2(cos(376.*s),sin(376.*s));
    p+=jitter*(.44+f*f*6.+elapsed*elapsed*2.9);
    float ember=wave(s*120.+live*17.);
    float end=willow?1.09+.67*key:.53+.46*key;
    float fade=(1.-smoothstep(end-.43,end+.17*s,age))*smoothstep(0.,.04,age);
    color=mix(vec3(1.,.34,.035),vec3(1.,.78,.32),pow(1.-f,2.));
    if(id==1. || id==3.)color=mix(blue,vec3(.69,1.,1.),1.-f);
    if(id==2.)color=mix(mauve,vec3(1.,.79,.93),1.-f);
    a=fade*(1.-.92*f)*(.22+1.15*ember)*(.55+.45*heat);
    size=(willow?5.8:4.7)+2.3*s;
    if(willow){
      if(z>6.7)color=mix(vec3(1.,.41,.06),vec3(1.,.89,.56),1.-f);
      color=mix(color,vec3(1.,.97,.81),.72*(1.-smoothstep(.0,.15,elapsed)));
      float shower=smoothstep(.32,.94,elapsed);
      a*=1.-.59*(1.-smoothstep(0.,.13,age));
      p.y+=lag*lag*119.*smoothstep(.22,.58,age);
      p.x+=shower*6.*jitter.x*f*f;
      p.y+=shower*f*f*18.*s;
      a*=(1.68-.28*shower)*(.69+.6*key);
      a*=mix(1.,step(.38,ember)*1.52,shower);
      size+=shower*3.*ember;
    }else{a*=.57;}
    if(f==0.){
      size=9.+s*6.;a*=1.9;
      if(key>.88){star=1.;size=23.+19.*heat;}
    }
    if(f>.98 && willow){
      p=centre+jitter*(18.+age*149.);
      a=fade*(1.-smoothstep(.0,.23,age))*.12;
      size=age<.23?18.+25.*s:1.;
    }
    // Keep the centre dark enough for a long name or two rows of names.
    ${clearName}
    a*=mix(1.,smoothstep(22.,168.,abs(p.x-960.)),smoothstep(.08,.34,age));
    if(mirror){
      float ripple=(904.-p.y)*.19;
      p=vec2(p.x+47.*sin(ripple*2.3+live*4.)+64.*s,905.+ripple+4.*sin(p.x*.12+live*2.));
      star=0.;size=7.;a*=.53*wave(p.y*1.63+live*4.);
    }
  `,shells[0][0],8.8);

  tips.sort((a,b)=>a[0]-b[0]);
  add(9600,i=>{
    const id=i%16, tip=tips[Math.floor((id+.5)*tips.length/16)];
    return [...tip,id,rand()];
  },`
    bool willow=true;
    vec2 centre=vec2(960.,316.);
    float key=fract(z*326.7), elapsed=.35+.26*wave(29.*id);
    float age=live-z-elapsed, u=max(0.,age);
    ${flight}
    z=fract(317.*s);
    float spoke=floor(f*19.)*(6.283/19.)+id;
    float radius=(68.+99.*wave(id*5.))*(1.-exp(-9.*u))*(.95-.81*z)*(.49+.51*wave(spoke*15.));
    float angle=spoke+.13*(s-.5)+.29*z;
    p+=vec2(cos(angle),sin(angle))*radius+vec2(0.,286.*u*u);
    color=mix(vec3(1.,.49,.18),vec3(1.,.98,.81),s);
    a=smoothstep(0.,.067,age)*(1.-smoothstep(.24,.73,age))*(.26+.74*wave(16.*live+s*44.));
    size=3.+4.*f;a*=(1.-z)*1.5;
    if(s>.982){star=1.;size=22.;}
    ${clearName}
    ${shedInk(60,`
      float rise=smoothstep(0.,.19-.07*f,age);
      p=mix(from,vec2(960.,136.),rise);
      p.x+=sin(3.14159*rise)*(112.*sin(6.283*f+2.6*rise)+33.*sin(37.*s));
      color=mix(vec3(1.,.52,.08),vec3(1.,.95,.63),s);
      star=step(15.,id)*step(.46,z);size=5.+3.*z+star*31.;
      a*=1.-smoothstep(.72,1.,rise);
    `)}
  `);
}

// The spark follows the moving ink mask, then lifts off the last visible glyph.
function wishPen(add) {
  add(3400,()=>[rand()-.5,rand()-.5,rand(),rand(),rand()],`
    float at=live-.145*f;
    float write=smoothstep(5.30,6.08,at);
    float sweep=(write-.5)*(uPerch.x+270.)+960.;
    vec2 tip;
    if(sweep<uNib.x){
      float u=smoothstep(4.82,5.4,at);
      tip=mix(vec2(960.,136.),titlePoint(uNib.xy),u)+vec2(-238.,-54.)*sin(3.14159*u);
    }else if(at<6.06){
      float y=mix(uNib.y,uNib.w,write);
      tip=titlePoint(vec2(min(sweep,uNib.z),mix(y,705.+uPage.y*.5+42.*sin(17.*write),sin(3.14159*write))));
    }else{
      float u=smoothstep(6.06,6.54,at);
      tip=mix(titlePoint(uNib.zw),vec2(960.,316.),u)+vec2(202.,-151.)*sin(3.14159*u);
    }
    p=tip+p*(4.+62.*f*f);
    size=2.+3.*s;
    color=mix(vec3(1.,.42,.04),vec3(1.,.96,.78),1.-f);
    a=smoothstep(4.8,4.98,at)*(1.-smoothstep(6.54,6.61,at))*(1.-f)*.55;
    if(f<.002){size=92.+76.*s;star=1.;}
  `);
}
