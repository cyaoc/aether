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

function wishingTree(add) {
  const {fir,pendants}=canopy();

  // The falling spark and the star's departing tail follow the same path as their heads.
  add(3400,i=>[rand()-.5,rand()-.5,rand(),i%2,rand()],`
    float d=sat(t-.35*f);d*=d;
    p=p*(5.+52.*f)+vec2(960.+(1.-d)*sin(5.*d)*177.,72.+823.*d);
    if(t>4.) p=aPosition*(5.+64.*f)+vec2(960.,136.)+vec2(1080.,-158.)*smoothstep(8.02,8.94,t-.43*f);
    a=(1.-f)*.45*(1.-smoothstep(1.02,1.52,t)+smoothstep(7.95,8.28,t));
    color=gold;size=2.+3.*s;
    if(f<.0025){star=1.;size=123.+66.*wave(15.*t);}
  `);
  add(36000,i=>[rand()-.5,rand(),rand(),i%8,rand()],`
    float r=fract((live-1.)*.32+id*.125);
    float theta=6.283*f;
    p=vec2(960.+(1030.*r+z*6.)*cos(theta),900.+(120.*r+z*4.)*sin(theta));
    p.y+=sin(p.x*.022+3.*live)*r*5.+aPosition.x*(23.*r+9.)+6.*sin(theta*5.+3.*live)*r;
    color=mix(blue,gold,z*z);
    a=smoothstep(0.,.17,t-.94-r*1.4)*smoothstep(0.,.074,r)*(1.-r)*(.26+.42*s);
    a*=(.4+.6*wave(theta*7.+id*17.+live))*(1.-smoothstep(7.4,8.6,t));
    size=1.8+2.6*s;
    if(s>.985){star=1.;size=22.;}
  `);

  add(13600,i=>[rand()-.5,rand()-.5,rand(),i%2,rand()],`
    float rise=t-1.-.66*f;
    float h=sat(rise*.56);
    float angle=h*16.+id*3.142;
    float r=540.*(1.-h)*smoothstep(0.,.12,h);
    p=p*(5.+(26.+134.*z)*f)+vec2(960.+r*cos(angle),895.-703.*h+.11*r*sin(angle));
    color=mix(ice,gold,id);
    size=2.+3.*s;
    a=smoothstep(-.02,.17,rise)*(1.-smoothstep(.72,1.,h))*(1.-f)*.56;
    if(s>.99){size=15.+42.*z;star=1.;}
  `);

  const project=`
    float theta=p.x+.26*live, r=p.y, depth=sin(theta);
    p=vec2(960.+r*cos(theta),z+.105*r*depth);
  `;
  const dissolve=`
    float behind=(1.-smoothstep(260.,525.,abs(p.x-960.)))*smoothstep(456.,586.,p.y)*(1.-smoothstep(811.,905.,p.y));
    a*=1.-.86*behind*smoothstep(4.82,5.57,t);
    float wind=smoothstep(6.88+.55*s+.0006*p.y,8.66,t);
    p+=wind*vec2(275.+470.*cos(s*47.+t),-165.-438.*wave(83.*s+t));
    a*=1.-wind;
  `;
  const branches=`
    ${project}
    float h=sat((875.-z)/691.);
    float age=t-1.04-1.56*h-.21*id-.22*f;
    float grown=smoothstep(-.18,.33,age);
    float angle=h*16.+step(.5,s)*3.142;
    vec2 stream=vec2(960.+cos(angle)*(1.-h)*540.,895.-h*703.+sin(angle)*(1.-h)*63.);
    p=mix(stream+vec2(sin(40.*s),cos(47.*f))*37.,p,grown);
    float light=smoothstep(2.91+.7*h,3.31+.7*h,t);
    float rim=smoothstep(.68,.97,id);
    float frost=wave(17.*theta+z*.018);
    color=mix(vec3(.022,.32,.86),vec3(.22,.86,1.),f);
    color=mix(color,mauve,.52*frost);
    color=mix(color,vec3(.35,.83,1.),rim*.6);
    color=mix(color,vec3(1.,.46,.25),step(.87,f)*light);
    a=smoothstep(-.21,.05,age)*(.13+.87*smoothstep(-.27,.64,depth));
    a*= (.22+.48*id+.64*rim+.25*light)*(.48+.52*wave(4.*live+s*94.));
    float sparkle=exp(-95.*pow(abs(1.-h-beat*1.21),2.));
    color=mix(color,gold,.63*sparkle);a*=1.+1.1*sparkle;
    size=2.1+s*3.8+rim*1.1;
    if(s>.996){star=1.;size=17.+30.*wave(5.*live+z);color=mix(ice,gold,f);}
    ${dissolve}
  `;
  add(fir.length,i=>fir[i],branches);
  add(28500,()=>fir[Math.floor(rand()*fir.length)],branches+`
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
    a=smoothstep(2.98+.69*f,3.45+.69*f,t)*smoothstep(-.1,.29,depth)*.41;
    if(id==1.){size=39.+40.*wave(4.*live+64.*f);star=1.;a*=1.62;}
    ${dissolve}
  `);

  // As the thread turns away, only the two outer arcs remain visible.
  add(24300,i=>[(rand()-.5)**3,(rand()-.5)**3,rand(),i%3,rand()],`
    float angle=21.*f+.51*live+.042*id;
    float radius=(1.-f)*(575.+13.*id)+12.;
    float face=sin(angle);
    float trail=(t-3.79)*.94-f;
    p=p*(16.+206.*z*z)+vec2(960.+radius*cos(angle),833.-652.*f+radius*.105*face+id*6.);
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
  add(9100,i=>{
    const side=i%10, [x,y]=tips[side], [dx,dy]=tips[(side+1)%10];
    const r=i%7===0?1:Math.sqrt(rand()), u=i%9===0?0:rand();
    return [r*(x+(dx-x)*u),r*(y+(dy-y)*u),38*(1-r),side,r];
  },`
    float yaw=.48*sin(2.46*live), flash=exp(-32.*(t-4.95)*(t-4.95));
    float flight=smoothstep(8.02,8.94,t);
    float grow=smoothstep(4.55,4.89,t-.08*f);
    p.x=p.x*cos(yaw)+z*sin(yaw);
    p=vec2(960.,136.)+vec2(1080.,-158.)*flight+spin(flight*4.)*p*grow*(1.+.13*flash-.85*flight);
    color=mix(vec3(1.,.32,.03),vec3(1.,.98,.73),wave(id*3.14+yaw*4.));
    a=grow*(.32+.54*wave(id*3.14+.85+yaw*2.3)+.35*step(.99,f));
    size=2.6+1.7*s;
    if(s>.999){star=1.;size=74.+95.*flash;}
  `);

  add(8100,i=>[rand(),rand(),rand(),i%2?1:-1,rand()],`
    float age=min(live-4.85,beat)-.62*z;
    float u=sat(age*.47);
    p=vec2(960.+id*(310.+630.*aPosition.x)*sin(1.55*u),136.+u*(1410.*u-676.+1190.*aPosition.y));
    a=smoothstep(.05,.32,age)*(1.-smoothstep(.59,1.,u))*(.22+.58*wave(live*6.+s*46.));
    color=mix(gold,vec3(1.,.46,.21),z);
    size=1.7+s*3.2;
    if(s>.967){star=1.;size=16.+f*35.;}
    ${dissolve}
  `);
  add(1350,()=>[rand()*2150-120,rand()*1200,rand(),rand(),rand()],`
    p+=vec2(72.*sin(live*.73+f*47.),(24.+69.*z)*live);
    p.y=mod(p.y,1200.)-60.;
    color=mix(ice,vec3(.98,.96,1.),f);
    size=2.+8.*z*z;
    a=(.16+.48*wave(s*52.+live*3.))*smoothstep(.81,2.55,t);
    if(s>.965){star=1.;size=18.+45.*f;}
    ${dissolve}
  `);
}
