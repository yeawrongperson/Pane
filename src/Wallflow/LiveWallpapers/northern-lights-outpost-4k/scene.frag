#ifdef GL_FRAGMENT_PRECISION_HIGH
precision highp float;
#else
precision mediump float;
#endif
varying vec2 vUv;
uniform sampler2D uImage,uEmission,uLightField,uAuroraLayer;
uniform vec4 uCrop;
uniform vec2 uSize;
uniform vec3 uColor,uAccent,uCabinTint;
uniform float uCabinTintMix;
uniform float uLevel,uIdle,uIntensity,uAuroraMusic,uCabinMusic,uRoofMusic;
uniform float uMix,uBloom,uSpill,uScene,uAuroraPhase,uAuroraStrength,uAuroraDirection;
uniform float uAuroraBend,uReflection,uReflectionPhase;
vec3 art(vec2 p){return texture2D(uImage,vec2(p.x,1.-p.y)).rgb;}
vec3 tag(vec2 p){return texture2D(uEmission,vec2(p.x,1.-p.y)).rgb;}
float curtain(vec2 p){
  float phase=p.x*15.+p.y*3.;
  if(uAuroraDirection>.5&&uAuroraDirection<1.5)phase=p.x*-15.+p.y*3.;
  if(uAuroraDirection>1.5)phase=p.y*12.+sin(p.x*8.)*2.;
  return .65*sin(phase-uAuroraPhase)+.35*sin(p.x*28.+p.y*9.+uAuroraPhase*2.);
}
vec3 recolor(vec3 c){
  float violet=smoothstep(-.035,.07,c.r-c.g);
  vec3 tint=mix(uColor,uAccent,violet);
  return mix(c,tint*dot(c,vec3(.2126,.7152,.0722))*1.6,uMix*.8);
}
void main(){
  vec2 p=uCrop.xy+vec2(vUv.x,1.-vUv.y)*uCrop.zw;
  // One coherent FLUX image, sampled ONCE at its final coordinate.
  // No sky cutout, foreground silhouette, source subtraction or image blend.
  // All mountains and tree tips remain below the upper-sky motion area.
  float skySafe=1.-smoothstep(.34,.53,p.y);
  float edgeFade=smoothstep(0.,.06,p.x)*(1.-smoothstep(.94,1.,p.x))*smoothstep(0.,.04,p.y);
  float bend=uAuroraStrength*uAuroraBend*skySafe*edgeFade;
  float phase=uAuroraDirection>.5&&uAuroraDirection<1.5?-uAuroraPhase:uAuroraPhase;
  float dx=(sin(p.y*9.+phase)-sin(p.y*9.))*.032;
  dx+=(sin(p.y*19.+p.x*3.+phase*2.)-sin(p.y*19.+p.x*3.))*.009;
  float dy=(sin(p.x*10.-phase)-sin(p.x*10.))*.015;
  dy+=(sin(p.x*23.+phase*2.)-sin(p.x*23.))*.005;
  if(uAuroraDirection>1.5){dx*=.55;dy*=1.4;}
  vec2 q=clamp(p+vec2(dx,dy)*bend,vec2(0.),vec2(1.));
  vec3 tags=tag(p);
  // Independent water clock. Displace final sample coordinates, never blend
  // a stationary reflection beneath a moving duplicate.
  float waterMotion=tags.r*uReflection;
  // Small traveling wavelets, rather than a strong sideways corrugation.
  // Perspective keeps the far lake calmer; the red envelope protects land.
  float nearWater=mix(.35,1.,smoothstep(.64,.95,p.y));
  float rx=sin(p.y*145.-uReflectionPhase*3.+sin(p.x*9.)*.35)*.00040;
  rx+=sin(p.y*235.+uReflectionPhase*2.+p.x*2.)*.00018;
  float ry=sin(p.x*24.+uReflectionPhase*2.)*.00080;
  ry+=sin(p.y*110.-uReflectionPhase*3.)*.00030;
  rx*=nearWater;ry*=nearWater;
  q+=vec2(rx,ry)*waterMotion;
  vec3 source=art(clamp(q,vec2(0.),vec2(1.)));
  float wave=curtain(p);
  vec3 field=texture2D(uLightField,vec2(p.x,1.-p.y)).rgb;
  float skyAudio=uLevel*uIntensity*uAuroraMusic*.48;
  vec3 col=mix(source,recolor(source),max(skySafe,tags.r))*uScene;
  col*=1.+skyAudio*skySafe;
  // Existing warm pixels define the cabin response, never a painted box.
  float cabinGain=.72+uIdle*.40+uLevel*uIntensity*uCabinMusic*.95;
  float cabinPeak=max(source.r,max(source.g,source.b));
  vec3 cabinColor=mix(source,uCabinTint*cabinPeak,uCabinTintMix);
  col=mix(col,cabinColor*cabinGain,tags.g);
  float roofGain=.78+uIdle*.40+uLevel*uIntensity*uRoofMusic*.65;
  float roofChase=1.;
  col=mix(col,source*roofGain*roofChase,tags.b);
  // Cached spill contains cabin lights only, never a fixed sky silhouette.
  float warmField=smoothstep(.015,.08,field.r-field.b)*smoothstep(.005,.07,field.r-field.g);
  float fieldPeak=max(field.r,max(field.g,field.b));
  vec3 cabinField=mix(field,uCabinTint*fieldPeak,uCabinTintMix*warmField);
  col+=cabinField*(.45+uIdle*.30+uLevel*uIntensity*uCabinMusic*.40)*
    (uBloom*.14+uSpill*.10);
  float peak=max(col.r,max(col.g,col.b));
  if(peak>.90)col*=(.90+.10*(1.-exp(-(peak-.90)*5.)))/peak;
  gl_FragColor=vec4(clamp(col,0.,1.),1.);
}
