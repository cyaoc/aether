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
    silk.y+=sin(f*6.+live)*63.*(z-.5);
    p=vec2(960.,385.)+mix(trail,silk,spread)+p*(4.+116.*s*s*s);
    a=(1.-.75*spread*(1.-smoothstep(.32,.54,f)))*smoothstep(f-.19,f+.03,drop)*(.6+.35*wave(17.*f+live*3.))*(.99-.76*f);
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
    float release=smoothstep(3.65+.16*w+.27*wave(36.*f),4.99,t);
    float arrive=smoothstep(.22+.46*s,.95+.45*s,t);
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
    float lens=1050./(1150.-q.z*.61);
    vec2 flower=vec2(960.,393.-68.*bloom+8.*sin(2.*live))+q.xy*lens;
    vec2 from=vec2(960.+(1.-arrive)*695.*cos(43.*s+t*3.+f),738.-462.*z+103.*sin(97.*s+f));
    from+=vec2(52.*sin(f+8.*u),43.*cos(f+3.*s));
    p=mix(from,flower,arrive);
    p+=release*vec2(937.*cos(f)+155.*sin(t+24.*s),-335.+450.*sin(f)+184.*cos(s*92.));
    float bloomWave=exp(-65.*pow(abs(u-1.55*beat+.26*w),2.));
    p+=(flower-vec2(960.,325.))*.11*bloomWave;
    float rim=smoothstep(.94,1.,u);
    color=mix(vec3(.93,.025,.18),vec3(1.,.37,.6),.29+.71*wave(angle+u*5.+t));
    color=mix(color,vec3(1.,.84,.74),rim*.9+.07*w+.39*bloomWave);
    a=(.21+.49*u+.39*rim)*(.57+.43*wave(113.*s+live*3.))*(.48+.52*arrive);
    a*= .69+.31*smoothstep(-.1,.6,q.z/390.);
    a*=smoothstep(.17,1.3,t)*(.09+.91*arrive)*(1.-release*.73);
    size=(2.85+3.7*s*s)*lens;
    if(s>.992){star=1.;size=9.+23.*wave(s*4211.+t*4.);color+=.32;}
  `);
  add(4000,i=>[rand(),rand(),rand(),i%107,rand()],`
    float age=smoothstep(1.22,2.31,t), flight=smoothstep(2.04+2.4*z,4.86,t);
    float angle=id*2.4+live*.11;
    float r=(24.+77.*wave(id*49.))*sqrt(f)*age;
    p=vec2(960.+r*cos(angle),320.+r*.43*sin(angle)-f*73.*age);
    p+=flight*vec2(1250.*cos(angle)*z,-665.*s+300.*sin(angle));
    color=mix(gold,vec3(1.,.32,.075),z);size=f>.93?8.:3.;
    a=age*(.55+.43*wave(f*23.+live*4.));
    if(s>.968){star=1.;size=37.;}
  `);
  driftingPetals(add,54,5);
}

// Slowly tumbling petals cross the focal plane in front of the stars.
function driftingPetals(add,count,end) {
  add(count*128,i=>[...petal(i),Math.floor(i/128),rand()],`
    float a0=id*7.19;
    float d=wave(id*51.), q=t/${end.toFixed(1)};
    float age=sat((q-.22-.42*wave(id*3.1))*2.5);
    if(uFlow.x>0.) age=mod(age+uFlow.x*(.13+.12*d),1.24);
    vec2 centre=vec2(960.+(411.+d*483.)*cos(a0),290.+295.*sin(a0));
    centre+=vec2(129.*sin(live*.94+a0),645.*age);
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

const flap=`
  float phase=sin(live*13.+wingId*2.7+.64*f);
  float bend=(.56+.42*phase)*abs(p.x)+.19*f*f;
  float depth=sin(bend)*abs(p.x);
  p.x*=cos(bend);
  p.y+=depth*.36;
  p=centre+spin(tilt)*p*span*(1.+depth*.32);
  color=mix(vec3(.08,.96,.79),vec3(.12,.24,1.),wave(9.*f+wingId));
  if(wingId==1.) color=mix(vec3(.56,.38,1.),vec3(.92,.96,1.),wave(f*10.));
  if(z>.7) color=mix(vec3(.46,1.,.94),gold,step(1.25,z));
  if(z>.71 && z<.78) color=gold;
  a*=.32+.65*z+.28*wave(7.*f+s*60.+live*3.);
  size=1.8+2.2*s+.005*span;
  if(s>.987){star=1.;size=21.;}
`;

function moonlight(add) {
  // Crescent between two circular arcs, with a wider illuminated outer lip.
  add(38900,i=>{
    const u=rand(), a=1.16+u*3.8, r=i%5===0 ? .994+rand()*.006 : rand();
    const x=Math.cos(a), y=Math.sin(a);
    const inner=.47*x+Math.sqrt(1-.47**2+.47*x*(.47*x)-.155);
    const k=inner+(1-inner)*r;
    return [x*k,y*k,r,i%5,u];
  },`
    float rise=smoothstep(1.15+f*.98,2.37+f*.44,t);
    float leave=smoothstep(4.94+.27*z,6.,t);
    p=spin(-.43+.07*sin(live))*p*(286.+9.*sin(.83*live));
    p+=vec2(582.,344.);
    p+=(1.-rise)*vec2(760.*sin(6.*s+t),280.*cos(21.*s));
    p+=leave*vec2(620.*(1.+s),-573.*s);
    color=mix(vec3(.055,.47,.81),vec3(.51,1.,.91),z);
    if(id==0.)color=vec3(.91,.98,1.);
    a=rise*(.16+.31*z+.34*wave(3.*live+s*171.))*(1.-leave);
    size=1.6+s*3.7;
    if(s>.994){size=37.;star=1.;}
  `);
  add(3700,i=>[rand(),rand(),rand(),i%7,rand()],`
    float x=348.+id*33., length=73.+119.*wave(id*8.9);
    float h=340.+sqrt(max(0.,282.*282.-(x-582.)*(x-582.)));
    float q=smoothstep(2.18,3.24,t)*length;
    p=vec2(x+f*10.*sin(2.*live+id),h+f*q);
    size=2.1;a=.35*smoothstep(2.25,3.,t)*(1.-smoothstep(4.64,5.5,t));
    color=mix(ice,gold,z);
    if(f>.994){star=1.;size=55.;a*=2.;}
    else if(fract(f*4.)<.03) size=6.;
  `);
  add(14400,i=>[rand()-.5,rand()-.5,rand(),i%2,rand()],`
    float u=t-.99*f;
    ${flight}
    p=centre+p*(5.+f*f*112.);
    color=mix(wingId<.5?ice:mauve,gold,z*z);
    size=1.7+3.*z;
    a=(1.-f)*smoothstep(0.,.8,u)*(.58-.54*land)*smoothstep(0.,.13,f);
    if(s>.982){size=28.;star=1.;}
  `);
  add(26400,i=>{const [x,y,edge,r]=wing(i);return [x,y,edge,i%8<4?0:1,r];},`
    float u=t;
    ${flight}
    float tilt=.48*sin(3.*live+id*4.)+.26*id;
    float span=(id==0.?174.:135.)*(.96+.14*cos(live*2.9+id));
    span=mix(span,54.,land);
    a=smoothstep(.13,.99,t)*(1.-.7*land);
    p+=(1.-smoothstep(.1,.98,t))*vec2(sin(43.*s),cos(61.*s))*1.6;
    ${flap}
  `);
}

const flight=`
  float clock=u+uFlow.x;
  float wingId=id;
  float side=id==0.?1.:-1.;
  float settle=smoothstep(1.79,3.18,u);
  float land=smoothstep(2.99,4.11,u)*id;
  vec2 centre=vec2(960.+side*723.*cos(2.42*u-.3),445.+231.*sin(4.26*u+id*2.9));
  centre=mix(centre,vec2(1237.+141.*sin(clock*1.75+id*2.9)-id*443.,310.+70.*cos(clock*2.09+id*3.)),settle);
  centre=mix(centre,uPerch+vec2(1.,-16.),land);
  float flutter=smoothstep(0.,.47,dust)+(1.-smoothstep(.03,1.35,beat));
  centre=mix(centre,vec2(781.+258.*sin(clock*3.7),315.+87.*cos(4.*clock)),flutter*id);
  centre+=smoothstep(4.97,6.15,u)*vec2(711.,-599.+id*227.);
`;
