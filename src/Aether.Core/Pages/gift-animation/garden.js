// The same shaped petal surface is used for the camellia and the blossoms on the tree.
function petal(i) {
  const v=rand()*2-1;
  const u=i%13 ? Math.sqrt(rand()) : .994+rand()*.006;
  return [u*(1-.37*v*v-.057*Math.cos(5*v)), v*Math.sin(u*2.22)**.8, u];
}

function flowers(add) {
  // Spirals of pollen meet at the calyx and open out to either side.
  add(16700,i=>[rand()-.5,rand()-.5,rand(),i%2?1:-1,rand()],`
    float drop=smoothstep(.2,1.6,t), arc=4.8*f+2.5*t;
    vec2 trail=vec2(id*(172.+150.*f)*cos(arc),488.-920.*f);
    float spread=smoothstep(1.07,2.35,t);
    vec2 silk=vec2(id*(32.+895.*f),257.+193.*sin(f*6.1-1.25+live*.42)+69.*cos(f*10.));
    if(tall)silk=vec2(id*(52.+344.*f),170.+672.*f+109.*sin(f*6.1+live*.42));
    silk.y+=sin(f*6.+live)*63.*(z-.5);
    p=vec2(960.,385.)+mix(trail,silk,spread)+p*(4.+116.*s*s*s);
    distanceZ=id*(172.+150.*f)*sin(arc)*(1.-spread);
    a=(1.-.75*spread*(1.-smoothstep(.32,.54,f)))*smoothstep(f-.19,f+.03,drop)*(.6+.35*wave(17.*f+live*3.))*(.99-.76*f);
    a*=1.-smoothstep(3.88,4.49,t);
    size=1.9+3.4*z;
    color=mix(vec3(1.,.19,.42),gold,s);
    if(s>.99){star=1.;size=42.;}
  `);
  // Five whorls, each curling away from the bud about its own base.
  add(105000,i=>{
    const tier=i%5, count=10-tier, angle=tau*(Math.floor(i/5)%count)/count+2.41*tier;
    return [...petal(i),tier,angle];
  },`
    float w=id*.25, u=z;
    float arrive=smoothstep(.12+.28*s,.63+.42*s,t);
    float bloom=smoothstep(.61+w*.53,1.94+w*.57,t);
    float angle=f+.16*live+.13*u+.04*sin(2.*live+f);
    float pitch=mix(1.39-.22*w,.06+w*.86,bloom)+.32*(1.-u)-.13*sin(3.*u);
    float lengthScale=(363.-197.*w)*(1.+.074*sin(67.*f));
    float radius=lengthScale*(.13+p.x*cos(pitch)-.17*u*u*(1.-bloom));
    float lift=lengthScale*(p.x*sin(pitch)+.26*p.y*p.y+.035*sin(4.*p.y+f)*u);
    vec2 disk=spin(angle)*vec2(radius,p.y*(138.-49.*w)*(1.+.1*sin(f)));
    vec3 q=vec3(disk.x,-lift,disk.y);
    q.yz=spin(-.64-.062*sin(live*1.3))*q.yz;
    q.xy=spin(-.09+.05*sin(live))*q.xy;
    float lens=1050./(1150.-q.z*.61*(1.-uRight.w));
    distanceZ=q.z*arrive;
    vec2 flower=vec2(960.,393.-68.*bloom+8.*sin(2.*live))+q.xy*lens;
    vec2 from=vec2(960.+(1.-arrive)*695.*cos(43.*s+t*3.+f),738.-462.*z+103.*sin(97.*s+f));
    from+=vec2(52.*sin(f+8.*u),43.*cos(f+3.*s));
    p=mix(from,flower,arrive);
    float bloomWave=exp(-65.*pow(abs(u-1.55*beat+.26*w),2.));
    p+=(flower-vec2(960.,325.))*.11*bloomWave;
    float rim=smoothstep(.94,1.,u);
    color=mix(vec3(.93,.025,.18),vec3(1.,.37,.6),.29+.71*wave(angle+u*5.+t));
    color=mix(color,vec3(1.,.84,.74),rim*.9+.07*w+.39*bloomWave);
    float gleam=exp(-84.*pow(abs((t-1.09)*2.4-u+.25*w),2.));
    color=mix(color,gold,.62*gleam);
    a=(.21+.49*u+.39*rim)*(.57+.43*wave(113.*s+live*3.))*(.48+.52*arrive);
    a*= .69+.31*smoothstep(-.1,.6,q.z/390.);
    a*=smoothstep(.17,1.3,t)*(.09+.91*arrive)*(1.+.8*gleam);
    size=(2.85+3.7*s*s)*lens;
    if(s>.992){star=1.;size=9.+23.*wave(s*4211.+t*4.);color+=.32;}
    // Curl each petal into the nearest part of the heart, keeping its bright hem.
    if(t>3.72){
      float turn=smoothstep(3.72+.16*w+.1*s,4.3+.08*s,t);
      float theta=atan(disk.x,-disk.y), k=sin(theta);
      vec2 heart=vec2(16.*k*k*k,-13.*cos(theta)+5.*cos(2.*theta)+2.*cos(3.*theta)+cos(4.*theta));
      float pulse=exp(-226.*(t-4.49)*(t-4.49));
      float drift=smoothstep(4.58,5.,t);
      float fold=.046*sin(4.*theta+1.25*id+t*7.)-.062*w+.024*(s-.5);
      float radius=15.*(.43+.57*sqrt(u)+fold)*(1.+.15*pulse-.58*drift);
      vec2 centre=vec2(960.+82.*drift,323.-182.*drift);
      vec2 curl=spin(.47*sin(3.14159*turn)-.11*turn)*mix(p-centre,heart*radius,turn);
      p=centre+curl+vec2(cos(112.*s),sin(112.*s))*(16.*sin(3.14159*turn)+drift*drift*316.*fract(137.*s));
      color=mix(color,mix(vec3(1.,.045,.23),vec3(1.,.59,.45),rim),turn);
      a*=mix(1.,(.39+.37*rim)*(1.+pulse),turn);
      if(s>.996 && rim>.6){star=1.;size+=turn*44.;a*=1.+turn;}
      exitFade=1.-smoothstep(4.62,4.97,t);
    }
  `);
  add(4000,i=>[rand(),rand(),rand(),i%107,rand()],`
    float age=smoothstep(1.22,2.31,t), flight=smoothstep(2.04+2.4*z,4.86,t);
    float angle=id*2.4+live*.11;
    float r=(24.+77.*wave(id*49.))*sqrt(f)*age;
    p=vec2(960.+r*cos(angle),320.+r*.43*sin(angle)-f*73.*age);
    p+=flight*vec2(1250.*cos(angle)*z,-665.*s+300.*sin(angle));
    color=mix(gold,vec3(1.,.32,.075),z);size=f>.93?8.:3.;
    a=age*(.55+.43*wave(f*23.+live*4.));
    a*=1.-smoothstep(3.64,4.13,t);
    if(s>.968){star=1.;size=37.;}
    if(t<1.42){
      float at=t-.36*f, u=smoothstep(.06,1.21,at);
      float theta=5.35*u-2.1, span=213.*(1.-u);
      distanceZ=span*sin(theta);
      vec2 tip=vec2(960.+span*cos(theta),545.-231.*u);
      float scatter=smoothstep(1.1,1.42,t);
      p=mix(tip+(aPosition-.5)*(8.+104.*f*f),p,scatter);
      a+=smoothstep(.03,.22,at)*(1.-smoothstep(1.13,1.42,t))*(1.-f)*.63;
      if(f<.003){star=1.;size=mix(106.,size,scatter);}
    }
    ${shedInk(30,`
      float u=smoothstep(0.,.32-.08*f,age);
      p=mix(from,vec2(988.,523.),u);
      p.x+=sin(3.14159*u)*(140.*sin(6.283*f)+36.*cos(75.*s));
      color=mix(vec3(1.,.22,.43),gold,s);
      a*=1.-smoothstep(.72,1.,u);
    `)}
  `);
  driftingPetals(add,54,5);
  // Six sparks shoot out of the stamens. Each splits into five pairs of curved petal edges.
  add(6*50*36,i=>{
    const ray=Math.floor(i/36)%50, edge=ray%2?1:-1;
    return [Math.floor(ray/10)*tau/5,edge,Math.floor(ray%10/2)/4,Math.floor(i/1800),i%36/35];
  },`
    float side=mod(id,2.)*2.-1., row=floor(id*.5);
    float age=live-2.37-.16*row-.064*side;
    vec2 centre=vec2(960.+side*(398.+235.*sin(row*1.25)),131.+136.*row-21.*side);
    if(tall)centre=vec2(960.+side*(182.+82.*row),-62.+126.*row-17.*side);
    float angle=p.x+.35*side+.24*id, seed=wave(7.*angle+id);
    float dt=max(0.,age-.034*z-.026*seed);
    float u=(1.-exp(-10.*dt))*(1.-.94*f);
    float fall=max(0.,dt-.26-.12*seed);
    vec2 rim=vec2(u,p.y*sin(3.14159*u)*(.13+.23*z)*sqrt(u));
    rim*=(73.+38.*sin(row*1.48))*(.76+.22*z+.12*seed);
    rim.x+=fall*(117.+44.*z)*u;
    p=centre+spin(angle+.18*u+side*.65*fall)*rim;
    p+=vec2(cos(s*51.),sin(s*51.))*(.94+f*2.+fall*fall*86.*s);
    p.y+=fall*fall*(220.+104.*s);
    color=mix(vec3(1.,.13,.38),vec3(1.,.87,.46),.57*z+.43*u);
    color=mix(color,vec3(1.,.96,.81),1.-smoothstep(.025,.17,dt));
    a=smoothstep(0.,.056,dt)*(1.-smoothstep(.32,.68+.32*s+.09*seed,dt));
    a*=(.34+.84*wave(24.*live+71.*s))*(1.-.83*f);
    size=4.8+2.6*s;
    if(f==0. && z>.74){star=1.;size=15.+19.*s;a*=2.;}
    if(age<0.){
      float rise=sat(1.+(age-.21*f)/(.3+.08*row));
      p=mix(vec2(960.,263.),centre,rise)+vec2(0.,-94.*sin(3.14159*rise));
      p+=vec2(cos(s*63.),sin(s*63.))*(2.+f*f*24.);
      color=mix(gold,vec3(1.,.21,.4),f);size=3.+s*2.;
      a=.32*smoothstep(0.,.21,rise)*(1.-f);
      if(f==0. && s>.94){star=1.;size=49.;a*=3.;}
    }
  `,2,3.94);
}

// Slowly tumbling petals cross the focal plane in front of the stars.
function driftingPetals(add,count,end) {
  add(count*128,i=>[...petal(i),Math.floor(i/128),rand()],`
    float a0=id*7.19;
    float d=wave(id*51.), q=t/${end.toFixed(1)};
    float age=sat((q-.22-.42*wave(id*3.1))*2.5);
    if(uFlow.x>0.) age=mod(age+uFlow.x*(.13+.12*d),1.24);
    vec2 centre=vec2(960.+(411.+d*483.)*cos(a0),290.+295.*sin(a0));
    if(tall)centre=vec2(960.+(242.+d*139.)*cos(a0),-160.+228.*sin(a0)+516.*age);
    centre+=vec2(129.*sin(live*.94+a0),645.*age);
    distanceZ=255.*sin(a0);
    p=centre+spin(a0+live*1.53)*vec2(p.x-.5,p.y*.54*sin(live*2.+a0))*(13.+47.*d*d);
    color=mix(vec3(1.,.12,.39),vec3(1.,.73,.58),z);
    a=.49*smoothstep(.0,.29,age)*(.38+.62*d)*(1.-smoothstep(1.,1.24,age));
    size=2.+3.4*d;
  `);
}

// A vein is a ray from the thorax. Upper and lower wings have different scalloped outlines.
function wing(i) {
  const side=i%2?1:-1, upper=i%4<2;
  const along=i%7===0 ? (i%11)/10 : rand();
  const r=i%5===0 ? 1-rand()*.016 : Math.sqrt(rand());
  const theta=upper ? -1.27+along*1.28 : .008+along*1.31;
  const length=(upper ? .55+.54*Math.sin(along*2.86+.34)+.16*Math.cos(7*along)
    : .56+.18*Math.sin(along*3.2)+.34*Math.exp(-((along-.76)**2)*430))*(1-.036*Math.sin(33*along));
  let x=side*r*length*Math.cos(theta), y=r*length*Math.sin(theta);
  let edge=i%5===0 ? 1 : i%7===0 ? .88 : 0;
  const mark=Math.abs(r-.79-.052*Math.sin(25*along));
  if(mark<.038 || Math.abs(r-.47)<.012) edge=.72;
  if(i%23===0){x=side*.017*rand();y=rand()*.71-.32;edge=1.45;}
  if(i%37===0){x=side*.19*r*r;y=-.26-.29*r;edge=1.45;}
  return [x,y,edge,r];
}

const flapMotion=`
  float phase=sin(live*13.+wingId*2.7+.64*f);
  float bend=(.56+.42*phase)*abs(p.x)+.19*f*f;
  float depth=sin(bend)*abs(p.x);
  distanceZ+=depth*span*.71;
  p.x*=cos(bend);
  p.y+=depth*.36;
  p=centre+spin(tilt)*p*span*(1.+depth*.32);
`;
const flap=flapMotion+`
  color=mix(vec3(.08,.96,.79),vec3(.12,.24,1.),wave(9.*f+wingId));
  if(wingId==1.) color=mix(vec3(.56,.38,1.),vec3(.92,.96,1.),wave(f*10.));
  if(z>.7) color=mix(vec3(.46,1.,.94),gold,step(1.25,z));
  if(z>.71 && z<.78) color=gold;
  a*=.32+.65*z+.28*wave(7.*f+s*60.+live*3.);
  float glint=exp(-64.*pow(abs((t-.56-wingId*1.23)*2.33-f),2.));
  color=mix(color,mix(ice,vec3(1.,.64,.93),wingId),.68*glint);
  a*=1.+glint*1.8;
  size=1.8+2.2*s+.005*span;
  if(s>.987){star=1.;size=21.;}
`;

function moonlight(add) {
  // The perched butterfly joins its companion in the hollow of the moon.
  const escape=`
    float away=smoothstep(5.31,6.06,u);
    vec2 pair=vec2(764.+878.*away,302.+108.*sin(5.95*away)-131.*away);
    if(tall)pair=vec2(936.+520.*away,222.-483.*away+108.*sin(5.95*away));
    pair+=side*vec2(112.-48.*away,(64.-24.*away)*sin(6.28*away-.76));
  `;
  const chase=flight+escape+'centre=mix(centre,pair,join);';
  // Start and finish at the two intersections of the unit disk and its cutout.
  const offset=.47, radiusSq=.845, tip=Math.acos((1+offset**2-radiusSq)/(2*offset));
  // Where the moon's centre is, how wide it breathes and how far it rocks: its outline, and the tips the wings start from.
  const moonAt='tall?vec2(865.,266.):vec2(582.,344.)', moonSize='(286.+9.*sin(.83*live))', moonTurn='-.43+.07*sin(live)';
  add(38900,i=>{
    const u=rand(), a=tip+u*(tau-2*tip), r=i%5===0 ? .994+rand()*.006 : rand();
    const x=Math.cos(a), y=Math.sin(a);
    const inner=offset*x+Math.sqrt(radiusSq-(offset*y)**2);
    const k=inner+(1-inner)*r;
    return [x*k,y*k,r,i%5,u];
  },`
    p=spin(${moonTurn})*p*${moonSize};
    p+=${moonAt};
    color=mix(vec3(.055,.47,.81),vec3(.51,1.,.91),z);
    if(id==0.)color=vec3(.91,.98,1.);
    a=.16+.31*z+.34*wave(3.*live+s*171.);
    size=1.6+s*3.7;
    if(s>.994){size=37.;star=1.;}
    // Each point starts on the first butterfly's wake, then settles onto the moon.
    float spread=1.;
    if(t<2.5){
      float id=0., u=2.01-1.08*f;
      ${flight}
      spread=smoothstep(u+.12,2.5-.15*f,t);
      vec2 mote=vec2(cos(s*52.),sin(s*52.))*(2.+12.*z*z);
      p=mix(centre+mote,p,spread);
      a*=smoothstep(.02,.25,t-u)*(.16+.84*spread*spread);
    }
    distanceZ=(-281.+36.*z)*spread;
    if(t>5.04){
      float side=1.-2.*f, u=t-.24*s;
      ${escape}
      float turn=smoothstep(5.04+.18*f+.12*s,5.58+.18*s,t);
      vec2 arc=vec2(121.+43.*cos(6.28*f)+23.*sin(s*24.),-side*(133.+22.*z));
      p=mix(p,pair,turn)+sin(3.14159*turn)*arc;
      color=mix(color,side>0.?ice:mauve,turn);
      a*=(1.-.79*turn)*(1.-smoothstep(.82,1.,turn));
    }
  `);
  add(3700,i=>[rand(),rand(),rand(),i%7,rand()],`
    float x=348.+id*33., length=73.+119.*wave(id*8.9);
    float h=340.+sqrt(max(0.,282.*282.-(x-582.)*(x-582.)));
    float q=smoothstep(2.18,3.24,t)*length;
    p=vec2(x+f*10.*sin(2.*live+id),h+f*q);
    if(tall)p+=vec2(283.,-78.);
    distanceZ=-260.;
    size=2.1;a=.35*smoothstep(2.25,3.,t)*(1.-smoothstep(4.64,5.11,t));
    color=mix(ice,gold,z);
    if(f>.994){star=1.;size=55.;a*=2.;}
    else if(fract(f*4.)<.03) size=6.;
    ${shedInk(40,`
      float lift=smoothstep(0.,.35-.09*f,age);
      p=mix(from,tall?vec2(963.,229.):vec2(770.,316.),lift);
      p+=sin(3.14159*lift)*vec2(193.*sin(f*4.+lift)+37.*sin(s*62.),-127.*f);
      color=mix(ice,gold,z);
      a*=1.-smoothstep(.61,1.,lift);
    `)}
  `);
  add(14400,i=>[rand()-.5,rand()-.5,rand(),i%2,rand()],`
    float u=t-mix(.99,.42,smoothstep(4.77,5.37,t))*f;
    ${chase}
    p=centre+p*(5.+f*f*112.);
    color=mix(wingId<.5?ice:mauve,gold,z*z);
    size=1.7+3.*z;
    a=(1.-f)*smoothstep(0.,.8,u)*(.58-.54*land*(1.-join))*smoothstep(0.,.13,f);
    a*=mix(1.,smoothstep(1.31,1.72,u),id);
    if(id==0.)a*=1.-smoothstep(1.35,1.74,t)*smoothstep(.08,.37,t-u)*(1.-smoothstep(1.76,2.02,u));
    exitFade=1.-smoothstep(5.72,6.,t);
    if(s>.982){size=28.;star=1.;}
  `);
  add(26400,i=>{const [x,y,edge,r]=wing(i);return [x,y,edge,i%8<4?0:1,r];},`
    float u=t;
    ${chase}
    float tilt=.48*sin(3.*live+id*4.)+.26*id;
    tilt=mix(side*(-.97+1.75*smoothstep(.8,1.83,t)),tilt,smoothstep(1.91,2.65,t));
    float span=(id==0.?174.:135.)*(.96+.14*cos(live*2.9+id));
    span=mix(span,54.,land);
    span=mix(span,(104.-14.*id)*(1.-.73*away),join);
    tilt=mix(tilt,.42+side*.34*sin(12.*u)+.32*away,join);
    a=smoothstep(.04,.58,t)*mix(1.,smoothstep(1.31,1.72,t),id)*(1.-.7*land*(1.-join))*(1.-.68*away);
    p+=(1.-smoothstep(.04,.67,t))*vec2(sin(43.*s),cos(61.*s))*1.6;
    ${flap}
    exitFade=1.-smoothstep(5.78,6.,t);
  `);
  // Sparks on each wing split into six smaller butterflies. Keep some back
  // along the rays to trace the opening wings in light.
  const rays=Array.from({length:144},(_,j)=>wing(j*5));
  add(2*6*960,i=>{
    if(i%960<288){
      const [x,y]=rays[Math.floor(i/960)*12+Math.floor(i%960/24)];
      return [x,y,-1,Math.floor(i/960),i%24/23];
    }
    const [x,y,edge,r]=wing(i);
    return [x,y,edge,Math.floor(i/960),r];
  },`
    float right=step(6.,id), side=right*2.-1., k=mod(id,6.);
    float age=live-3.04-.35*right;
    vec2 origin=mix(vec2(160.,297.),vec2(782.,203.),right);
    if(tall)origin=mix(vec2(710.,-93.),vec2(1180.,89.),right);
    vec2 point=p;
    float dt=max(0.,age-(z<0.?.21*f:.042*s));
    float spread=1.-exp(-8.6*dt);
    float split=smoothstep(.47+.026*k,1.04+.026*k,age);
    float u=max(0.,age-.51);
    float angle=1.0472*k+.29*right;
    vec2 drift=vec2((66.+112.*u)*cos(angle)+54.*u,(72.+71.*u)*sin(angle)-43.*u);
    vec2 wing=point;
    if(z>=0.)wing.x=abs(wing.x)*sign(cos(angle));
    wing.x*=.67+.33*smoothstep(.02,.27,age)-.18*sin(12.*dt)*smoothstep(.23,.48,age);
    wing.y+=abs(point.x)*.13*sin(13.*dt);
    vec2 shell=origin+spin(side*.34+.17*spread)*wing*(124.+23.*right)*spread;
    shell.y+=69.*spread*spread*dt;
    vec2 centre=origin+drift+vec2(28.*sin(k+5.*u),16.*cos(k*3.+7.*u));
    float span=18.+16.*wave(k*13.), tilt=.64*cos(angle+4.*u), wingId=k;
    ${flapMotion}
    // Three butterflies peel off each wing before drifting away.
    vec2 patch=origin+spin(side*.34+.17)*vec2(79.*cos(angle),65.*sin(angle));
    p=mix(mix(shell,patch+point*26.,smoothstep(0.,.58,split)),p,split);
    p+=sin(3.14159*split)*vec2(6.*cos(42.*s),7.*sin(49.*s)-38.);
    color=mix(mix(ice,vec3(.85,.54,1.),right),gold,step(.95,z));
    size=3.+s*2.6;
    a=(.22+.83*z)*(.38+.86*wave(58.*s+live*14.))*(1.-smoothstep(1.24,1.79,age));
    a*=smoothstep(0.,.12,age)*(1.42-.23*sin(3.14159*split));
    if(s>.985){size=32.;star=1.;a*=1.6;}
    if(z<0.){
      p=shell+(shell-origin)*.37*dt+vec2(sin(57.*s),cos(61.*s))*(1.+4.*f);
      a=smoothstep(0.,.09,dt)*(1.-smoothstep(.19,.62,age))*(1.-f)*.85;
      color=mix(color,vec3(1.,.94,.73),1.-smoothstep(.08,.36,age));
      star=step(f,.01)*step(.7,s);size=4.5+star*24.;
    }
    if(age<.1){
      float rise=sat(1.+(age-.17*f)/.48);
      float theta=-side*${tip};
      vec2 tip=(${moonAt})+spin(theta${moonTurn})[0]*${moonSize};
      vec2 path=mix(tip,origin,rise)+vec2(-31.,side*123.)*sin(3.14159*rise)+point*(3.+27.*f*f);
      float flare=smoothstep(-.01,.1,age);
      p=mix(path,p,flare);
      a=mix(.27*(1.-f)*smoothstep(.0,.24,rise),a,flare);
      if(f<.037 && s>.94){size=49.;star=1.;a*=2.;}
      else {star=0.;size=3.5+1.6*s;}
    }
  `,2.55,5.19);
}

const flight=`
  float clock=u+uFlow.x;
  float wingId=id;
  float side=id==0.?1.:-1.;
  distanceZ=id*(-226.+452.*exp(-23.*(u-2.05)*(u-2.05)));
  float settle=smoothstep(1.79,3.18,u);
  float land=smoothstep(2.99,4.11,u)*id;
  float sweep=smoothstep(.87,1.46,u)*(1.-smoothstep(1.83,2.29,u));
  float arc=1.-smoothstep(1.52,1.94,u)*(1.-smoothstep(2.06,2.4,u));
  vec2 centre=vec2(960.+side*(723.-406.*sweep*id)*cos(2.42*u-.3),445.+mix(166.-55.*id,231.,arc)*sin(4.26*u+id*2.9));
  centre=mix(centre,vec2(1237.+141.*sin(clock*1.75+id*2.9)-id*443.,310.+70.*cos(clock*2.09+id*3.)),settle);
  if(tall)centre=mix(centre,vec2(1138.+89.*sin(clock*1.75+id*2.9)-id*338.,336.+134.*cos(clock*2.09+id*3.)),settle);
  centre=mix(centre,titlePoint(uPerch)+vec2(1.,-16.),land);
  float flutter=smoothstep(0.,.47,dust)+(1.-smoothstep(.03,1.35,beat));
  centre=mix(centre,vec2(781.+258.*sin(clock*3.7),315.+87.*cos(4.*clock)),flutter*id);
  float join=smoothstep(4.76+.08*id,5.31,u);
  centre+=sin(3.14159*join)*vec2(-66.*id,-149.+68.*id);
`;
