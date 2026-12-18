attribute float iceId;
uniform vec4 uCrop;
uniform vec2 uSize;
uniform float uIcePhase,uIce,uIceBrightness,uIceSize;
varying mediump vec3 vColor;
varying mediump float vIntensity;
float hash(float x){return fract(sin(x*127.1+31.7)*43758.5453);}
void main(){
  float seed=hash(iceId+1.),seed2=hash(iceId+73.);
  float phase=uIcePhase+seed*6.283185;
  vec2 center=vec2(.07+seed*.86,.13+seed2*.78);
  center+=vec2(sin(phase)*(.018+seed2*.025),cos(phase*2.)*(.014+seed*.025));
  vec2 screen=(center-uCrop.xy)/uCrop.zw;
  gl_Position=vec4(screen.x*2.-1.,1.-screen.y*2.,0.,1.);
  float depth=.55+hash(iceId+39.)*.65;
  float radius=(.0008+uIceSize*.0032)*depth;
  gl_PointSize=clamp(radius*uSize.y/uCrop.w*12.,2.,160.);
  vColor=mix(vec3(.65,.89,1.),vec3(.85,.91,1.),seed2);
  float visible=clamp(uIce*640.-iceId,0.,1.);
  vIntensity=uIceBrightness*visible*(.82+.18*sin(phase))*depth;
}
