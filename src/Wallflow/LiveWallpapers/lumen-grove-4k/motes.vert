attribute float moteId;
uniform vec4 uCrop;
uniform vec2 uSize;
uniform float uMotePhase,uMotes,uMoteBrightness,uMoteSize;
varying mediump vec3 vColor;
varying mediump float vIntensity;
float hash(float x){return fract(sin(x*127.1+31.7)*43758.5453);}
void main(){
  float seed=hash(moteId+1.),seed2=hash(moteId+73.);
  float phase=uMotePhase+seed*6.283185;
  vec2 center=vec2(.07+seed*.86,.10+seed2*.76);
  center+=vec2(sin(phase)*(.018+seed2*.025),cos(phase*2.)*(.014+seed*.025));
  vec2 screen=(center-uCrop.xy)/uCrop.zw;
  gl_Position=vec4(screen.x*2.-1.,1.-screen.y*2.,0.,1.);
  float depth=.55+hash(moteId+39.)*.65;
  float radius=(.0008+uMoteSize*.0032)*depth;
  gl_PointSize=clamp(radius*uSize.y/uCrop.w*12.,2.,160.);
  vColor=mix(vec3(.25,.96,.88),vec3(.82,.40,1.),seed2);
  float visible=clamp(uMotes*160.-moteId,0.,1.);
  vIntensity=uMoteBrightness*visible*(.82+.18*sin(phase))*depth;
}
