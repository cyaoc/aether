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
    float response=exp(-9.*(live-6.85)*(live-6.85));
    color=mix(color,vec3(1.,.74,.38),response*rim*.59);
    color=mix(color,gold,.63*sparkle);a*=1.+1.1*sparkle;
    size=2.1+s*3.8+rim*1.1;
    if(s>.996){star=1.;size=17.+30.*wave(5.*live+z);color=mix(ice,gold,f);}
    ${dissolve}
  `;
  add(fir.length,i=>fir[i],branches);
  add(28500,()=>fir[Math.floor(rand()*fir.length)],branches+`
    distanceZ=0.;
    float ripple=(904.-p.y)*.245;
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
    float scale=grow*(1.+.12*smoothstep(8.31,8.51,t))*(1.-smoothstep(8.51,8.63,t));
    distanceZ=(z*cos(yaw)-p.x*sin(yaw))*scale;
    p.x=p.x*cos(yaw)+z*sin(yaw);
    vec2 path=spin(.29*(1.-s))*vec2(cos(spoke),sin(spoke));
    path=path*(94.+13.*f)*s+vec2(sin(f*417.),cos(s*98.))*(2.+6.*s);
    vec3 rays=(uRight.xyz*path.x+uDown.xyz*path.y)*smoothstep(3.29,3.62,t)*(1.-grow);
    distanceZ+=rays.z;
    p=vec2(960.,185.-49.*smoothstep(3.15,3.38,t))+p*scale*(1.+.07*flash)+rays.xy;
    color=mix(vec3(1.,.32,.03),vec3(1.,.98,.73),wave(id*3.14+yaw*4.));
    a=smoothstep(3.34,3.61,t)*(.36+.47*wave(id*3.14+.85+yaw*2.3)+.33*flash+.35*step(.99,f));
    a*=mix(.17+.55*s,1.,grow);
    if(t>8.51)a*=scale*scale;
    size=1.8+.8*grow+1.7*s+1.1*flash;
    color+=vec3(.44,.34,.27)*wave(5.*live+.1*p.x+.09*p.y)*(.6+.4*sin(29.*f));
    if(s>.999){star=1.;size=74.+95.*flash;}
  `);

  add(5600,()=>[rand()*tau,rand(),rand(),0,rand()],`
    float age=t-4.14, u=sat(age/.68);
    float radius=(1.-(1.-u)*(1.-u))*(790.+51.*z*z);
    p=vec2(960.,136.)+radius*vec2(cos(p.x),sin(p.x)*.73)*(1.-.18*f*f*f);
    a=smoothstep(0.,.08,age)*(1.-smoothstep(.08,.66,age))*(.16+.54*s);
    size=2.+3.*s;color=mix(gold,vec3(1.,.97,.85),f);
    if(s>.977){star=1.;size=32.;}
  `);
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
// The last shell fans out behind the tree, leaving a gap around the star and the name.
const shells=[
  // burst time, x, y, glow
  [4.98,367,321,0xfcb284],[5.16,1627,362,0x7a97ff],
  [5.33,1392,202,0xd992ff],[6.76,240,398,0x54caff],
  [6.54,960,316,0xffad48]
];
function fireworks(add) {
  const rays=128, samples=56, last=4*rays*samples;
  const paths=shells.map((_,i)=>Array.from({length:rays},(_,j)=>{
    const angle=tau*(j+rand()*.66)/rays;
    if(i===4){
      const side=j%2?1:-1, arc=.035+1.49*rand(), span=.68+.32*rand();
      // A second, lower crown catches the falling light inside the wide willow.
      const inner=j%6<2;
      return [side*(87+(inner?852:1190)*Math.cos(arc)*span),-19-(inner?289:436)*Math.sin(arc)*span];
    }
    const ring=i===3 && j%3!==0;
    const r=ring?218+rand()*8:[203,147,108,136][i]*(.36+.64*Math.sqrt(rand()));
    const x=r*Math.cos(angle), y=r*Math.sin(angle);
    return ring?[x*.86+y*.29,y*.58-.5*x]:[x,y];
  }));
  // The willow spans almost the whole frame, so sample its longer trails more densely.
  add(last+rays*144,i=>{
    const n=i<last?samples:144, j=i<last?i:i-last;
    const ray=Math.floor(j/n), shell=i<last?Math.floor(ray/rays):4, k=j%n;
    const [x,y]=paths[shell][ray%rays];
    const delay=shell===4 && ray%6<2 ? .26 : 0;
    return [x,y,shells[shell][0]+delay,shell,k<2?0:(k-1)/(n-2)];
  },`
    vec2 centre=vec2(0.);
    ${shells.map(([,x,y],i)=>`if(id==${i}.)centre=vec2(${x}.,${y}.);`).join('\n')}
    float age=live-z;
    if((age<-.56 || age>2.26) && uBridge.x==0.){
      gl_Position=vec4(2.,2.,0.,1.);gl_PointSize=1.;tint=vec4(0.);return;
    }
    bool willow=id==4.;
    bool mirror=s<.12;
    float trail=willow?1.07:.46;
    float elapsed=max(0.,age-f*min(trail,max(age,0.)*.94));
    float spread=1.-exp(-elapsed*(willow?2.1:3.6));
    float gravity=willow?268.:99.;
    vec2 jitter=vec2(cos(376.*s),sin(376.*s));
    p=centre+p*spread+vec2(0.,gravity*elapsed*elapsed);
    p+=jitter*(.3+f*f*4.+elapsed*elapsed*1.7);
    float ember=wave(s*120.+live*17.);
    float end=willow?1.78:1.22;
    float fade=1.-smoothstep(end-.73,end+.22*s,age);
    color=mix(vec3(1.,.25,.035),vec3(1.,.85,.51),1.-f);
    if(id==1. || id==3.)color=mix(blue,vec3(.69,1.,1.),1.-f);
    if(id==2.)color=mix(mauve,vec3(1.,.79,.93),1.-f);
    a=fade*(1.-.83*f)*(.36+.9*ember)*(.065+.935*smoothstep(0.,.17,age));
    size=(willow?6.2:4.9)+1.6*s;
    if(willow){
      color=mix(vec3(1.,.35,.035),vec3(1.,.77,.31),ember*(1.-f));
      if(z>6.6)color=mix(gold,vec3(1.,.97,.78),ember);
      float shower=smoothstep(.51,1.23,elapsed);
      float bead=pow(wave(41.*elapsed+31.*aPosition.y+live*9.),9.);
      p.y+=shower*124.*elapsed;
      size+=shower*bead*7.;
      a*=1.53+shower*bead*2.8;
    }
    if(id<3.){size+=2.8;a*=.32;}
    if(f==0.){size=7.+s*4.;a*=1.84;if(s>.87){star=1.;size=27.+s*19.;}}
    if(age<0.){
      float launch=sat(1.+(age-f*.32)/.56);
      p=centre+vec2((960.-centre.x)*.22,861.-centre.y)*(1.-launch)*(1.-.68*launch);
      p+=jitter*(2.+12.*f*f);
      size=3.+2.*s;
      a=step(.93,s)*smoothstep(.03,.48,launch)*(1.-f);
      if(willow || id<3.)a=0.;
    }
    // Keep the centre dark enough for a long name or two rows of names.
    a*=1.-smoothstep(493.,652.,p.y)*(1.-smoothstep(635.,805.,abs(p.x-960.)));
    a*=smoothstep(51.,209.,abs(p.x-960.));
    if(mirror){
      float ripple=(904.-p.y)*.19;
      p=vec2(p.x+47.*sin(ripple*2.3+live*4.)+64.*s,905.+ripple+4.*sin(p.x*.12+live*2.));
      star=0.;size=7.;a*=.53*wave(p.y*1.63+live*4.);
    }
  `,4.98,8.8);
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
      tip=mix(vec2(960.,136.),uNib.xy,u)+vec2(-238.,-54.)*sin(3.14159*u);
    }else if(at<6.06){
      float y=mix(uNib.y,uNib.w,write);
      tip=vec2(min(sweep,uNib.z),mix(y,705.+42.*sin(17.*write),sin(3.14159*write)));
    }else{
      float u=smoothstep(6.06,6.54,at);
      tip=mix(uNib.zw,vec2(960.,316.),u)+vec2(202.,-151.)*sin(3.14159*u);
    }
    p=tip+p*(4.+62.*f*f);
    size=2.+3.*s;
    color=mix(vec3(1.,.42,.04),vec3(1.,.96,.78),1.-f);
    a=smoothstep(4.8,4.98,at)*(1.-smoothstep(6.54,6.61,at))*(1.-f)*.55;
    if(f<.002){size=92.+76.*s;star=1.;}
  `);
  // A second bloom at the end of selected willow trails, with a delayed shower of pearls.
  add(9600,i=>[rand()*tau,rand(),rand(),i%16,rand()],`
    float phase=floor(id*.5)/7.;
    float age=live-6.98-.26*phase-.05*sin(29.*id);
    float u=max(0.,age),side=mod(id,2.)*2.-1.;
    float arc=.33+phase*.88;
    vec2 root=vec2(960.+side*(139.+734.*cos(arc)),443.-318.*sin(arc)+66.*sin(7.6*id));
    float radius=(53.+82.*wave(id*5.))*(1.-exp(-5.*u))*sqrt(z);
    p=root+vec2(cos(p.x),sin(p.x))*radius+vec2(0.,188.*u*u);
    color=mix(vec3(1.,.49,.18),vec3(1.,.98,.81),s);
    a=smoothstep(0.,.067,age)*(1.-smoothstep(.24,.73,age))*(.26+.74*wave(16.*live+s*44.));
    size=2.6+2.2*f;
    if(s>.982){star=1.;size=22.;}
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
