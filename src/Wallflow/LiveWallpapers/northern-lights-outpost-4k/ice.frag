precision mediump float;
varying mediump vec3 vColor;
varying mediump float vIntensity;
void main(){
  vec2 d=(gl_PointCoord-vec2(.5))*12.;
  float dist2=dot(d,d);
  float core=exp(-dist2),halo=exp(-dist2/7.);
  gl_FragColor=vec4(vColor*(core*.75+halo*.12)*vIntensity,0.);
}
