#ifdef GL_FRAGMENT_PRECISION_HIGH
precision highp float;
#else
precision mediump float;
#endif
varying vec2 vUv;
uniform sampler2D uImage,uWater,uLightField;
uniform vec4 uCrop;
uniform vec2 uSize,uWaterTexel;
uniform vec3 uColor,uAccent;
uniform float uTime,uRainTime,uLevel,uIdle,uIntensity,uMix,uBloom,uReflections,uCity,uRain,uMist;
uniform float uGlass,uRefraction,uGlassBlur,uWind,uNeon,uNeonHaze,uNeonPulse;
uniform float uNeonMotion,uNeonBreath,uNeonPhase,uCityLevel;
uniform float uRoofChase,uStripChase,uChaseStrength,uChasePhase,uStripDirection;
uniform float uMistSpeed,uMistHeight,uMistBillow,uMistDirection;
uniform vec2 uFogFlow;
uniform float uFogPhase;
uniform float uFogDepth,uWet,uPuddleMotion;
float hash(vec2 p){return fract(sin(dot(p,vec2(127.1,311.7)))*43758.5453);}
float box(vec2 p,vec4 b,float s){return smoothstep(b.x,b.x+s,p.x)*(1.-smoothstep(b.z-s,b.z,p.x))*smoothstep(b.y,b.y+s,p.y)*(1.-smoothstep(b.w-s,b.w,p.y));}
float sideOf(vec2 p,vec2 a,vec2 b){return (b.x-a.x)*(p.y-a.y)-(b.y-a.y)*(p.x-a.x);}
float quadMask(vec2 p,vec2 a,vec2 b,vec2 c,vec2 d){
  float ab=sideOf(p,a,b)/max(length(b-a),.0001);
  float bc=sideOf(p,b,c)/max(length(c-b),.0001);
  float cd=sideOf(p,c,d)/max(length(d-c),.0001);
  float da=sideOf(p,d,a)/max(length(a-d),.0001);
  return smoothstep(-.003,.002,min(min(ab,bc),min(cd,da)));
}
vec2 artPoint(float x,float y);
float foregroundFogFade(vec2 p){
  // Continuous depth cue. No building-shaped holes in the city fog.
  return smoothstep(.35,.635,p.y)*.28;
}
float roomMask(vec2 p){
  // Three glass panels; metal mullions and exterior wall remain opaque.
  float a=quadMask(p,artPoint(1075.,319.),artPoint(1177.,310.),artPoint(1181.,585.),artPoint(1075.,583.));
  float b=quadMask(p,artPoint(1195.,309.),artPoint(1301.,305.),artPoint(1304.,590.),artPoint(1195.,587.));
  float c=quadMask(p,artPoint(1321.,305.),artPoint(1463.,302.),artPoint(1463.,595.),artPoint(1321.,592.));
  return clamp(max(a,max(b,c)),0.,1.);
}
float windowHalo(vec2 p,vec2 center){vec2 d=(p-center)/vec2(.035,.068);return exp(-dot(d,d)*2.4);}
vec3 sourceAt(vec2 p){return texture2D(uImage,vec2(p.x,1.-p.y)).rgb;}
float neonWeight(vec3 c){float maximum=max(c.r,max(c.g,c.b));float minimum=min(c.r,min(c.g,c.b));return smoothstep(.38,.82,maximum)*smoothstep(.16,.55,maximum-minimum);}
float neonMotion(vec2 p,vec3 c){
  // Static spatial phases and continuous sine waves: no timed random events.
  if(uNeonMotion<.001)return 1.;
  float group=floor(p.x*27.)+step(c.g,c.r)*43.;
  float seed=hash(vec2(group,7.3));
  float phase=seed*6.283185;
  float wave=sin(uNeonPhase+phase)*.7+sin(uNeonPhase*2.+phase*1.9)*.3;
  return 1.+wave*uNeonBreath*.18*uNeonMotion;
}
vec2 artPoint(float x,float y){return vec2(x/1672.,y/941.);}
vec2 edgeSample(vec2 p,vec2 a,vec2 b,float offset){
  vec2 aspect=vec2(1.776833,1.);p*=aspect;a*=aspect;b*=aspect;
  vec2 ab=b-a;float len=length(ab);float t=clamp(dot(p-a,ab)/dot(ab,ab),0.,1.);
  return vec2(offset+t*len,length(p-a-ab*t));
}
float trailingBand(float phase){
  float head=exp(-pow(sin(phase*.5)/.33,2.));
  float trail=exp(-pow(sin((phase+.70)*.5)/.62,2.));
  return min(1.,head*.72+trail*.38);
}
vec2 roofBand(vec2 p,vec2 a,vec2 b,vec2 c,vec2 d,float offset){
  vec2 aspect=vec2(1.776833,1.);
  float ab=length((b-a)*aspect),bc=length((c-b)*aspect),cd=length((d-c)*aspect),da=length((a-d)*aspect);
  vec2 hit=edgeSample(p,a,b,0.);
  vec2 next=edgeSample(p,b,c,ab);if(next.y<hit.y)hit=next;
  next=edgeSample(p,c,d,ab+bc);if(next.y<hit.y)hit=next;
  next=edgeSample(p,d,a,ab+bc+cd);if(next.y<hit.y)hit=next;
  float phase=hit.x/(ab+bc+cd+da)*6.283185-uChasePhase+offset;
  float band=trailingBand(phase);
  float coverage=exp(-pow(hit.y/.008,2.));
  return vec2(coverage,band*coverage);
}
float towerSweep(float y,float offset){
  float band;
  if(uStripDirection>1.5){
    float center=.5-.5*cos(uChasePhase+offset);
    band=exp(-pow((y-center)/.19,2.));
  }else{
    float direction=uStripDirection>.5?-1.:1.;
    band=trailingBand(y*6.283185-direction*uChasePhase+offset);
  }
  return band;
}
vec2 lineBand(vec2 p,vec2 a,vec2 b,float width,float offset){
  vec2 hit=edgeSample(p,a,b,0.);
  float lengthAB=length((b-a)*vec2(1.776833,1.));
  float phase=hit.x/lengthAB*6.283185-uChasePhase+offset;
  float coverage=exp(-pow(hit.y/width,2.));
  return vec2(coverage,coverage*trailingBand(phase));
}
vec2 stripBand(vec2 p){
  float cyan=exp(-pow((p.x-.2207)/.0035,2.))*box(p,vec4(.210,.020,.231,.341),.008);
  float pink=exp(-pow((p.x-.1885)/.0035,2.))*box(p,vec4(.178,.216,.199,.474),.008);
  return max(vec2(cyan,cyan*towerSweep((p.y-.02)/.321,1.2)),vec2(pink,pink*towerSweep((p.y-.216)/.258,3.8)));
}
vec2 chaseField(vec2 p,vec3 c){
  if(uNeonMotion<.001||uChaseStrength<.001||neonWeight(c)<.01)return vec2(0.);
  vec2 chase=vec2(0.);
  if(uRoofChase>.001){
    chase=lineBand(p,artPoint(-8.,856.),artPoint(1044.,594.),.005,0.)*uRoofChase;
  }
  if(uStripChase>.001){
    vec2 canopy=lineBand(p,artPoint(968.,293.),artPoint(1485.,255.),.0045,2.1);
    vec2 roof=roofBand(p,artPoint(321.,81.),artPoint(353.,70.),artPoint(370.,76.),artPoint(337.,87.),.7);
    chase=max(chase,max(canopy,max(roof,stripBand(p)))*uStripChase);
  }
  return chase;
}
vec3 chaseColor(vec3 base,vec3 original,vec2 chase){
  float maximum=max(original.r,max(original.g,original.b));
  vec3 hue=original/max(maximum,.001);
  float travel=chase.y/max(chase.x,.001);
  // Leave a lit base, but restore headroom so the traveling crest can be seen.
  vec3 target=hue*(.24+.68*travel);
  float mask=clamp(chase.x,0.,1.)*neonWeight(original)*uChaseStrength*uNeonMotion;
  return mix(base,target,mask);
}
vec3 neonAt(vec2 p){vec3 c=sourceAt(p);return chaseColor(c*neonMotion(p,c),c,chaseField(p,c))*neonWeight(c);}
float fogHash(vec2 q){q=mod(q,64.);q=fract(q*vec2(123.34,345.45));q+=dot(q,q+34.345);return fract(q.x*q.y);}
float fogNoise(vec2 q){
  vec2 i=floor(q),f=fract(q);f=f*f*(3.-2.*f);
  return mix(mix(fogHash(i),fogHash(i+vec2(1.,0.)),f.x),mix(fogHash(i+vec2(0.,1.)),fogHash(i+vec2(1.,1.)),f.x),f.y);
}
float fogField(vec2 q){
  float n=fogNoise(q)*.55;
  q=q*2.+17.3;n+=fogNoise(q)*.30;
  q=q*2.+9.1;n+=fogNoise(q)*.15;
  return n;
}
vec3 movingMist(vec3 col,vec2 p,vec3 light){
  if(uMist<.001)return col;
  float city=1.-smoothstep(.59,.64,p.x);
  if(city<.001)return col;
  vec2 q=p*vec2(5.5,9.)-uFogFlow;
  q+=vec2(sin(uFogPhase),cos(uFogPhase*2.))*.22;
  float broad=fogField(q);
  float detail=fogField(q*2.+vec2(9.2,31.3));
  float cloud=mix(broad,broad*.72+detail*.28,uMistBillow);
  float wisps=pow(smoothstep(.28,.70,cloud),1.25);
  float variation=mix(.55,.025+wisps*.975,.4+uMistBillow*.6);
  float top=.62-uMistHeight*.42;
  float range=.64-top;
  float centerA=top+range*.46+sin(p.x*10.+uFogPhase)*.035;
  float centerB=top+range*.86+sin(p.x*7.-uFogPhase*2.)*.025;
  float bankA=exp(-pow((p.y-centerA)/(.055+uMistHeight*.05),2.));
  float bankB=exp(-pow((p.y-centerB)/(.055+uMistHeight*.03),2.));
  float band=smoothstep(top,top+.10,p.y)*(.12+bankA*.90+bankB*.70);
  float density=uMist*variation*band*city*(1.-smoothstep(.55,.635,p.y))*2.5;
  float alpha=min(.84,1.-exp(-density*2.4));
  // Fog transmission belongs to the air and depth, never a neon-pixel cutout.
  alpha*=1.-foregroundFogFade(p)*uFogDepth;
  float pink=exp(-pow((p.x-.35)*3.,2.));
  float cyan=exp(-pow((p.x-.10)*4.,2.));
  vec3 scattered=vec3(.26,.28,.34)+vec3(.075,.008,.10)*pink+vec3(.005,.065,.095)*cyan;
  // Broad scattered light colors the mist without restoring sharp light edges.
  scattered+=light*(.16+uNeon*.28);
  return col*(1.-alpha)+scattered*alpha;
}
vec3 sceneAt(vec2 p){
  vec3 original=sourceAt(p);
  vec3 col=original*uCity;
  float shelter=roomMask(p);
  float lum=dot(original,vec3(.2126,.7152,.0722));
  vec3 tint=mix(uColor,uAccent,smoothstep(.64,.88,p.x)*.28);
  vec3 painted=mix(original,lum*tint*1.75,uMix*.72);
  float brightness=.34+uIdle*.91+uLevel*uIntensity*1.45;
  col=mix(col,painted*brightness,shelter);
  vec2 haloP=(p-vec2(.755,.48))/vec2(.19,.25);
  float halo=exp(-dot(haloP,haloP)*3.)*(1.-shelter);
  col+=tint*halo*uBloom*(.009+uIdle*.012+uLevel*uIntensity*.065);

  // Recolor only existing warm puddle highlights below the shelter.
  float floor=box(p,vec4(.625,.644,.890,1.04),.025);
  float warm=smoothstep(.04,.28,original.r-original.b)*smoothstep(.01,.16,original.g-original.b);
  float reflection=floor*warm;
  vec3 reflected=mix(original,lum*tint*1.65,uMix*.65);
  float shimmer=sin(p.y*85.+sin(p.x*33.+uNeonPhase)*1.4+uNeonPhase*2.);
  float wetLevel=.82+uIdle*.18+uLevel*uIntensity*uReflections*.95;
  col=mix(col,reflected*wetLevel,reflection*uWet);
  col+=reflected*reflection*uWet*uPuddleMotion*shimmer*.035;
  vec2 edge=lineBand(p-vec2(0.,.027),artPoint(-8.,856.),artPoint(1044.,594.),.018,0.);
  float travel=mix(.65,edge.y/max(edge.x,.001),uRoofChase*uNeonMotion);
  col+=vec3(.43,.025,.26)*edge.x*(.025+travel*.055)*uWet;

  float city=1.-smoothstep(.59,.64,p.x);
  float pulse=1.+uCityLevel*uNeonPulse*.24;
  float living=neonMotion(p,original);
  col+=original*neonWeight(original)*city*((living-1.)*.72+uNeon*.27*pulse*living);
  col=chaseColor(col,original,chaseField(p,original));
  vec2 purple=(p-vec2(.30,.43))*vec2(3.,3.4);
  vec2 blue=(p-vec2(.11,.45))*vec2(4.2,3.6);
  col+=(vec3(.10,.018,.16)*exp(-dot(purple,purple)*2.3)+vec3(.01,.07,.12)*exp(-dot(blue,blue)*3.))*city*uNeonHaze;
  return col;
}
float fallingRain(vec2 p,float density,float depth){
  float gust=sin(uTime*.38+depth*4.)*.035+sin(uTime*.83)*.012;
  float slant=uWind*.35+gust;
  vec2 q=vec2(p.x+p.y*slant,p.y);
  float column=floor(q.x*density);
  float speed=(.5+hash(vec2(column,depth+1.))*1.6)*depth;
  float y=q.y*2.5-uRainTime*speed;
  vec2 id=vec2(column,floor(y));
  float seed=hash(id+depth*5.71),seed2=hash(id+19.41);
  float center=.1+seed*.8;
  float dx=abs(fract(q.x*density)-center);
  float head=.3+seed2*.4;
  float len=.06+seed*seed*.23;
  float local=fract(y);
  float segment=smoothstep(head-len,head-len*.6,local)*(1.-smoothstep(head-.008,head,local));
  float line=(1.-smoothstep(.006,.012+seed2*.028,dx))*segment;
  return line*step(.28,seed2)*(.22+seed*.78);
}
void main(){
  vec2 screen=vec2(vUv.x,1.-vUv.y);
  float water=0.;vec2 slope=vec2(0.);
  if(uGlass>.001){
    // Water texture is top-down, like the camera. Normals come from its height gradient.
    water=texture2D(uWater,screen).r;
    float left=texture2D(uWater,screen-vec2(uWaterTexel.x,0.)).r;
    float right=texture2D(uWater,screen+vec2(uWaterTexel.x,0.)).r;
    float up=texture2D(uWater,screen-vec2(0.,uWaterTexel.y)).r;
    float down=texture2D(uWater,screen+vec2(0.,uWaterTexel.y)).r;
    slope=vec2(right-left,down-up);
  }
  vec2 refracted=clamp(screen+slope*uRefraction*.048,vec2(.002),vec2(.998));
  vec2 p=uCrop.xy+refracted*uCrop.zw;
  vec3 col=sceneAt(p);
  // Outside droplets there is a little softness. Inside, the glass lenses clear and distort it.
  float blur=uGlassBlur*(1.-smoothstep(.10,.5,water))*.0035;
  if(blur>.00005){
    vec2 b=vec2(blur*uCrop.zw.x/(uSize.x/uSize.y),blur*uCrop.zw.y);
    vec3 soft=sceneAt(p+vec2(b.x,b.y))+sceneAt(p+vec2(-b.x,b.y))+sceneAt(p+vec2(b.x,-b.y))+sceneAt(p-vec2(b.x,b.y));
    col=mix(col,soft*.25,.65);
  }
  float city=1.-smoothstep(.59,.64,p.x);
  // Preintegrated Gaussian light field replaces four shifted sharp copies.
  vec3 bloom=texture2D(uLightField,vec2(p.x,1.-p.y)).rgb;
  bloom*=neonMotion(p,bloom)*(1.+uCityLevel*uNeonPulse*.24);
  float canopy=lineBand(p,artPoint(968.,293.),artPoint(1485.,255.),.028,0.).x;
  float platform=lineBand(p,artPoint(-8.,856.),artPoint(1044.,594.),.035,0.).x;
  float strips=max(canopy,platform);
  float glowArea=max(city,strips);
  bloom*=glowArea;
  col+=bloom*uNeon*.30;
  col=movingMist(col,p,bloom);
  if(uRain>.001){
    vec2 rainP=screen*vec2(uSize.x/uSize.y,1.);
    float rain=fallingRain(rainP,92.,.72)*.46+fallingRain(rainP+vec2(1.3,.27),53.,1.1)*.54;
    float room=roomMask(p);
    vec3 rainColor=mix(vec3(.24,.35,.54),mix(uColor,uAccent,.5),room*.6);
    col+=rainColor*rain*uRain*.55;
  }
  if(uGlass>.001){
    float edge=clamp(length(slope)*2.2,0.,.7);
    vec3 normal=normalize(vec3(-slope*7.,.8));
    float highlight=pow(max(0.,dot(normal,normalize(vec3(-.55,-.7,1.)))),22.);
    vec3 reflection=mix(vec3(.26,.60,.80),vec3(.67,.28,.80),screen.x);
    col*=1.-edge*.15*uRefraction;
    col+=reflection*(highlight*water*.20+edge*.075)*uRefraction;
  }
  gl_FragColor=vec4(clamp(col,0.,1.),1.);
}
