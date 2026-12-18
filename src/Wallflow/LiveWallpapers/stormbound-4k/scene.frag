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
uniform float uGlass,uRefraction,uGlassBlur,uWind;
uniform float uNeonMotion,uNeonBreath,uNeonPhase;

uniform float uMistSpeed,uMistHeight,uMistBillow,uMistDirection;
uniform vec2 uFogFlow;
uniform float uFogPhase;
uniform float uFogDepth,uWet,uPuddleMotion,uLanternMusic,uLanternIdle,uLanternHalo,uPuddleRipples;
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
vec2 artPoint(float x,float y){return vec2(x/1672.,y/941.);}
float roomMask(vec2 p){
  return max(box(p,vec4(.5658,.443,.659,.592),.002),box(p,vec4(.7045,.438,.801,.592),.002));
}
float lanternMask(vec2 p){
  return box(p,vec4(.828,.448,.846,.486),.003);
}
float puddleMask(vec2 p){
  vec2 a=(p-vec2(.612,.911))/vec2(.086,.041);
  vec2 b=(p-vec2(.766,.966))/vec2(.078,.031);
  return max(1.-smoothstep(.60,1.,dot(a,a)),1.-smoothstep(.60,1.,dot(b,b)));
}
vec3 sourceAt(vec2 p){
  float water=puddleMask(p)*uPuddleRipples;
  vec2 d=(p-vec2(.612,.911))/vec2(.086,.041);
  float wave=sin(length(d)*24.-uNeonPhase*4.);
  vec2 shift=vec2(sin(p.y*170.+uNeonPhase*2.)*.00065,wave*.00032)*water;
  vec2 q=clamp(p+shift,vec2(.001),vec2(.999));
  return texture2D(uImage,vec2(q.x,1.-q.y)).rgb;
}
float ambientLight(float phase){
  return 1.+sin(uNeonPhase+phase)*uNeonBreath*uNeonMotion*.08;
}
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
  vec2 q=p*vec2(5.5,9.)-uFogFlow;
  q+=vec2(sin(uFogPhase),cos(uFogPhase*2.))*.22;
  float broad=fogField(q),detail=fogField(q*2.+vec2(9.2,31.3));
  float cloud=mix(broad,broad*.72+detail*.28,uMistBillow);
  float wisps=pow(smoothstep(.28,.70,cloud),1.25);
  float variation=mix(.55,.025+wisps*.975,.4+uMistBillow*.6);
  float top=.80-uMistHeight*.46;
  float centerA=top+.12+sin(p.x*9.+uFogPhase)*.025;
  float centerB=top+.23+sin(p.x*6.-uFogPhase*2.)*.02;
  float spread=1.+uFogDepth*.40;
  float a=exp(-pow((p.y-centerA)/((.045+uMistHeight*.045)*spread),2.));
  float b=exp(-pow((p.y-centerB)/((.040+uMistHeight*.035)*spread),2.));
  float ground=(1.-smoothstep(.78,.88,p.y))*smoothstep(top,top+.08,p.y);
  float forest=.45+.55*exp(-pow((p.x-.31)/.26,2.));
  float nearTrunk=smoothstep(.065,.18,p.x);
  float frontCenter=.765+sin(uFogPhase+p.x*5.)*.025;
  float frontBank=exp(-pow((p.y-frontCenter)/(.045+uFogDepth*.02),2.));
  float density=uMist*variation*(a*.90+b*.65+frontBank*.12+.06)*ground*forest*nearTrunk*2.2;
  density*=1.-uFogDepth*.28;
  float alpha=min(mix(.74,.56,uFogDepth),1.-exp(-density*2.4));
  // Foreground air crosses cabin, support and steps continuously: no object mask.
  vec3 scattered=vec3(.20,.27,.29)+light*(.11+uFogDepth*.15);
  return col*(1.-alpha)+scattered*alpha;
}
vec3 sceneAt(vec2 p){
  vec3 original=sourceAt(p),col=original*uCity;
  float room=roomMask(p),lantern=lanternMask(p);
  float lum=dot(original,vec3(.2126,.7152,.0722));
  vec3 tint=mix(uColor,uAccent,smoothstep(.56,.82,p.x)*.25);
  vec3 painted=mix(original,lum*tint*1.75,uMix*.72);
  float idle=(.34+uIdle*.91)*ambientLight(0.);
  col=mix(col,painted*(idle+uLevel*uIntensity*1.45),room);
  vec3 lanternPaint=mix(original,lum*tint*1.55,uMix*.50);
  float lanternLevel=(.24+uLanternIdle*.70)*ambientLight(.5)+uLevel*uLanternMusic*.85;
  col=mix(col,lanternPaint*lanternLevel,lantern);
  vec2 h=(p-vec2(.683,.520))/vec2(.235,.18);
  col+=tint*exp(-dot(h,h)*3.)*(1.-room)*uBloom*(.006+uIdle*.01+uLevel*uIntensity*.055);
  vec2 l=(p-vec2(.837,.468))/vec2(.065,.105);
  col+=tint*exp(-dot(l,l)*2.5)*(1.-lantern)*uLanternHalo*(.02+uLanternIdle*.025+uLevel*uLanternMusic*.16);
  // Warm highlights in wet porch planks, steps and puddles catch the same light.
  float wet=box(p,vec4(.48,.690,.96,1.04),.025);
  float warm=smoothstep(.035,.22,original.r-original.b)*smoothstep(.01,.16,original.g-original.b);
  float reflect=wet*warm;
  vec3 reflected=mix(original,lum*tint*1.65,uMix*.65);
  float music=uLevel*(uIntensity*.65+uLanternMusic*.35)*uReflections;
  float shimmer=sin(p.y*90.+sin(p.x*35.+uNeonPhase)*1.3+uNeonPhase*2.);
  col=mix(col,reflected*(.86+uIdle*.16+music*.95),reflect*uWet);
  col+=reflected*reflect*uWet*uPuddleMotion*shimmer*.025;
  return col;
}
float fallingRain(vec2 p,float density,float depth){
  float gust=sin(uRainTime*.38+depth*4.)*.035+sin(uRainTime*.83)*.012;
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
  // Cached Gaussian cabin glow; no shifted sharp copies or brightness cutouts.
  vec3 light=texture2D(uLightField,vec2(p.x,1.-p.y)).rgb;
  col+=light*uBloom*(.025+uLevel*uIntensity*.08);
  col=movingMist(col,p,light);
  if(uRain>.001){
    vec2 rainP=screen*vec2(uSize.x/uSize.y,1.);
    float rain=fallingRain(rainP,92.,.72)*.46+fallingRain(rainP+vec2(1.3,.27),53.,1.1)*.54;
    float room=roomMask(p);
    vec3 rainColor=mix(vec3(.26,.34,.39),mix(uColor,uAccent,.5),room*.6);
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
