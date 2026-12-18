#ifdef GL_FRAGMENT_PRECISION_HIGH
precision highp float;
#else
precision mediump float;
#endif
varying vec2 vUv;
uniform sampler2D uImage,uEmission,uLightField;
uniform vec4 uCrop;
uniform vec2 uSize;
uniform vec3 uColor,uAccent;
uniform float uLevel,uIdle,uIntensity,uCyanMusic,uVioletMusic,uFlowerMusic;
uniform float uMix,uBloom,uSpill,uScene,uWavePhase,uWaveStrength,uWaveDirection;
float hash(float x){return fract(sin(x*127.1+31.7)*43758.5453);}
float lightWave(vec2 p){
  vec2 d=(p-vec2(.56,.40))*vec2(1.776833,1.);
  float distancePhase=length(d)*4.0;
  float space=uWaveDirection>.5&&uWaveDirection<1.5?p.x*3.:distancePhase;
  float direction=uWaveDirection>1.5?-1.:1.;
  float wave=.5+.5*sin(space*6.283185-direction*uWavePhase);
  return 1.-uWaveStrength*.30*(1.-wave);
}
vec3 paletteColor(vec3 original,float cyan,float gold){
  float lum=dot(original,vec3(.2126,.7152,.0722));
  vec3 tint=mix(uAccent,uColor,cyan);
  // Golden flowers stay a warm accent when alternate plant palettes are chosen.
  return mix(original,lum*tint*1.75,uMix*(1.-gold)*.85);
}
void main(){
  vec2 p=uCrop.xy+vec2(vUv.x,1.-vUv.y)*uCrop.zw;
  vec2 uv=vec2(p.x,1.-p.y);
  vec3 original=texture2D(uImage,uv).rgb;
  vec3 tags=texture2D(uEmission,uv).rgb;
  float mask=tags.r,gold=tags.g,cyan=tags.b;
  float response=mix(mix(uVioletMusic,uCyanMusic,cyan),uFlowerMusic,gold);
  float audio=uLevel*uIntensity*response*.90;
  float resting=.55+uIdle*.65;
  float travel=lightWave(p);
  vec3 colored=paletteColor(original,cyan,gold);
  vec3 col=mix(original*uScene,colored*(resting+audio)*travel,mask);
  vec3 field=texture2D(uLightField,uv).rgb;
  float fieldCyan=smoothstep(-.05,.20,field.g-field.r);
  vec3 glow=paletteColor(field,fieldCyan,0.);
  float fieldGold=smoothstep(.05,.18,field.r-field.b)*smoothstep(.05,.22,field.g-field.b);
  float fieldResponse=mix(mix(uVioletMusic,uCyanMusic,fieldCyan),uFlowerMusic,fieldGold);
  float glowLevel=(.50+uIdle*.45+uLevel*uIntensity*fieldResponse*.75)*travel;
  col+=glow*glowLevel*(uBloom*.17+uSpill*.11);
  // Preserve saturated hues while giving bright cores a soft shoulder.
  float peak=max(col.r,max(col.g,col.b));
  if(peak>.90)col*=(.90+.10*(1.-exp(-(peak-.90)*5.)))/peak;
  gl_FragColor=vec4(clamp(col,0.,1.),1.);
}
