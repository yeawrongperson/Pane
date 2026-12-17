#ifdef GL_FRAGMENT_PRECISION_HIGH
precision highp float;
#else
precision mediump float;
#endif
varying vec2 vUv;
uniform sampler2D uImage,uWater;
uniform vec4 uCrop;
uniform vec2 uSize,uWaterTexel;
uniform vec3 uColor,uAccent;
uniform float uTime,uRainTime,uLevel,uIdle,uIntensity,uMix,uBloom,uReflections,uCity,uRain,uMist;
uniform float uGlass,uRefraction,uGlassBlur,uWind,uNeon,uNeonHaze,uNeonPulse;
float hash(vec2 p){return fract(sin(dot(p,vec2(127.1,311.7)))*43758.5453);}
float box(vec2 p,vec4 b,float s){return smoothstep(b.x,b.x+s,p.x)*(1.-smoothstep(b.z-s,b.z,p.x))*smoothstep(b.y,b.y+s,p.y)*(1.-smoothstep(b.w-s,b.w,p.y));}
float roomMask(vec2 p){
  // Four ordinary windows, with the opaque wall piers left completely outside the masks.
  return clamp(box(p,vec4(.572,.443,.609,.529),.0016)
    +box(p,vec4(.641,.442,.677,.529),.0016)
    +box(p,vec4(.716,.441,.752,.529),.0016)
    +box(p,vec4(.789,.442,.826,.530),.0016),0.,1.);
}
float windowHalo(vec2 p,vec2 center){vec2 d=(p-center)/vec2(.035,.068);return exp(-dot(d,d)*2.4);}
vec3 sourceAt(vec2 p){return texture2D(uImage,vec2(p.x,1.-p.y)).rgb;}
float neonWeight(vec3 c){float maximum=max(c.r,max(c.g,c.b));float minimum=min(c.r,min(c.g,c.b));return smoothstep(.13,.75,maximum)*clamp((maximum-minimum)*2.,0.,1.);}
vec3 neonAt(vec2 p){vec3 c=sourceAt(p);return c*neonWeight(c);}
vec3 sceneAt(vec2 p){
  vec3 original=sourceAt(p);
  vec3 col=original*uCity;
  float room=roomMask(p);
  float lum=dot(original,vec3(.2126,.7152,.0722));
  float side=smoothstep(.575,.83,p.x);
  vec3 tint=mix(uColor,uAccent,side*.55);
  vec3 painted=mix(original,lum*tint*1.9,uMix*.72);
  float brightness=.19+uIdle*1.55+uLevel*uIntensity*2.35;
  col=mix(col,painted*brightness,room);
  float halo=(windowHalo(p,vec2(.590,.486))+windowHalo(p,vec2(.659,.486))+windowHalo(p,vec2(.734,.485))+windowHalo(p,vec2(.807,.486)))*(1.-room);
  col+=tint*halo*uBloom*(uIdle*.017+uLevel*uIntensity*.09);
  vec2 lamp=(p-vec2(.668,.515))*vec2(110.,120.);
  col+=uColor*exp(-dot(lamp,lamp)*1.8)*room*(uIdle*.018+uLevel*.09)*uIntensity;
  float spill=box(p,vec4(.568,.528,.613,.561),.01)+box(p,vec4(.637,.528,.681,.561),.01)+box(p,vec4(.712,.528,.756,.561),.01)+box(p,vec4(.785,.529,.830,.562),.01);
  col+=tint*spill*uLevel*uIntensity*uReflections*.035;
  float city=1.-smoothstep(.48,.51,p.x);
  float pulse=1.+uLevel*uNeonPulse*.32;
  col+=original*neonWeight(original)*city*uNeon*.27*pulse;
  float fog=(sin(p.x*9.+uTime*.035)+sin(p.x*17.-p.y*8.-uTime*.023))*.25+.5;
  col+=vec3(.022,.035,.064)*fog*city*uMist;
  vec2 purple=(p-vec2(.325,.34))*vec2(3.,2.3);
  vec2 blue=(p-vec2(.13,.62))*vec2(4.2,2.6);
  col+=(vec3(.13,.022,.22)*exp(-dot(purple,purple)*2.3)+vec3(.012,.105,.16)*exp(-dot(blue,blue)*3.))*city*uNeonHaze;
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
  float city=1.-smoothstep(.48,.51,p.x);
  if(uNeon>.001){
    vec2 spread=vec2(.003,.005);
    vec3 bloom=(neonAt(p+vec2(spread.x,0.))+neonAt(p-vec2(spread.x,0.))+neonAt(p+vec2(0.,spread.y))+neonAt(p-vec2(0.,spread.y)))*.25;
    col+=bloom*city*uNeon*.19*(1.+uLevel*uNeonPulse*.32);
  }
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
    col*=1.-edge*.15;
    col+=reflection*(highlight*water*.20+edge*.075)*uRefraction;
  }
  gl_FragColor=vec4(clamp(col,0.,1.),1.);
}
