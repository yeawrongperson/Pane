/* Lumen Grove - a single textured WebGL pass, with no external dependencies. */
(function () {
  'use strict';
  const defs = window.CITY_PROPERTIES;
  const settings = {};
  Object.entries(defs).forEach(([key, def]) => { if (def.type !== 'label' && def.type !== 'button') settings[key] = def.value; });
  const canvas = document.getElementById('scene');
  const fallback = document.getElementById('fallback');
  const vignette = document.getElementById('vignette');
  const audio = new RoomAudio();
  const preview = false; // Pane provides the free edition controls natively.
  let gl, program, texture, emissionTexture, lightTexture, quadBuffer, quadPosition, moteProgram, moteBuffer, motePosition, moteLocations, frameId = 0, lastRender = -Infinity, renderCount = 0;
  let imageReady = false, paused = false, contextLost = false, testUntil = 0, livelySeen = false;
  let startTime = performance.now(), lastFrame = startTime, motionTime = 0, panelTime = 0;
  let wavePhase=0, motePhase=0, colorPhase=0;
  let pointer = [0, 0], smoothPointer = [0, 0], locations = {};
  const image = new Image();
  const lightField = new Image();
  const emissionMap = new Image();
  let loadedImages=0;
  const clamp = (n, a = 0, b = 1) => Math.max(a, Math.min(b, n));
  const palettes = [['#40efdf','#df73ff'],['#40efdf','#c872ff'],['#91ffd2','#ff92ce'],['#66a8ff','#c3a6ff']];
  const vertex = `attribute vec2 position; varying vec2 vUv;
    void main(){vUv=position*.5+.5;gl_Position=vec4(position,0.,1.);}`;
  const fragment = window.CITY_FRAGMENT;


  function report(message) {
    const error = document.getElementById('error');
    error.textContent = message; error.hidden = false;
  }
  function shader(type, source) {
    const result = gl.createShader(type); gl.shaderSource(result, source); gl.compileShader(result);
    if (!gl.getShaderParameter(result, gl.COMPILE_STATUS)) { const log = gl.getShaderInfoLog(result); gl.deleteShader(result); throw Error(log); }
    return result;
  }
  function initialize() {
    try {
      gl = canvas.getContext('webgl',{alpha:false,antialias:false,depth:false,stencil:false,preserveDrawingBuffer:false,powerPreference:'low-power'});
      if (!gl) throw Error('WebGL unavailable');
      program = gl.createProgram();
      const vs = shader(gl.VERTEX_SHADER,vertex), fs = shader(gl.FRAGMENT_SHADER,fragment);
      gl.attachShader(program,vs); gl.attachShader(program,fs); gl.linkProgram(program);
      gl.deleteShader(vs); gl.deleteShader(fs);
      if(!gl.getProgramParameter(program,gl.LINK_STATUS)) throw Error(gl.getProgramInfoLog(program));
      gl.useProgram(program);
      quadBuffer=gl.createBuffer(); gl.bindBuffer(gl.ARRAY_BUFFER,quadBuffer);
      gl.bufferData(gl.ARRAY_BUFFER,new Float32Array([-1,-1,1,-1,-1,1,-1,1,1,-1,1,1]),gl.STATIC_DRAW);
      quadPosition=gl.getAttribLocation(program,'position'); gl.enableVertexAttribArray(quadPosition); gl.vertexAttribPointer(quadPosition,2,gl.FLOAT,false,0,0);
      locations={}; ["uImage", "uEmission", "uLightField", "uCrop", "uSize", "uColor", "uAccent", "uLevel", "uIdle", "uIntensity", "uCyanMusic", "uVioletMusic", "uFlowerMusic", "uMix", "uBloom", "uSpill", "uScene", "uWavePhase", "uWaveStrength", "uWaveDirection", "uMotePhase", "uMotes", "uMoteBrightness", "uMoteSize"].forEach(k=>locations[k]=gl.getUniformLocation(program,k));
      texture=gl.createTexture(); gl.activeTexture(gl.TEXTURE0); gl.bindTexture(gl.TEXTURE_2D,texture);
      gl.pixelStorei(gl.UNPACK_FLIP_Y_WEBGL,true);
      gl.texImage2D(gl.TEXTURE_2D,0,gl.RGB,gl.RGB,gl.UNSIGNED_BYTE,image);
      gl.texParameteri(gl.TEXTURE_2D,gl.TEXTURE_MIN_FILTER,gl.LINEAR); gl.texParameteri(gl.TEXTURE_2D,gl.TEXTURE_MAG_FILTER,gl.LINEAR);
      gl.texParameteri(gl.TEXTURE_2D,gl.TEXTURE_WRAP_S,gl.CLAMP_TO_EDGE); gl.texParameteri(gl.TEXTURE_2D,gl.TEXTURE_WRAP_T,gl.CLAMP_TO_EDGE);
      gl.uniform1i(locations.uImage,0);
      emissionTexture=gl.createTexture();gl.activeTexture(gl.TEXTURE1);gl.bindTexture(gl.TEXTURE_2D,emissionTexture);
      gl.texImage2D(gl.TEXTURE_2D,0,gl.RGB,gl.RGB,gl.UNSIGNED_BYTE,emissionMap);
      gl.texParameteri(gl.TEXTURE_2D,gl.TEXTURE_MIN_FILTER,gl.LINEAR);gl.texParameteri(gl.TEXTURE_2D,gl.TEXTURE_MAG_FILTER,gl.LINEAR);
      gl.texParameteri(gl.TEXTURE_2D,gl.TEXTURE_WRAP_S,gl.CLAMP_TO_EDGE);gl.texParameteri(gl.TEXTURE_2D,gl.TEXTURE_WRAP_T,gl.CLAMP_TO_EDGE);
      gl.uniform1i(locations.uEmission,1);
      lightTexture=gl.createTexture(); gl.activeTexture(gl.TEXTURE2); gl.bindTexture(gl.TEXTURE_2D,lightTexture);
      gl.pixelStorei(gl.UNPACK_FLIP_Y_WEBGL,true);
      gl.texImage2D(gl.TEXTURE_2D,0,gl.RGB,gl.RGB,gl.UNSIGNED_BYTE,lightField);
      gl.texParameteri(gl.TEXTURE_2D,gl.TEXTURE_MIN_FILTER,gl.LINEAR);gl.texParameteri(gl.TEXTURE_2D,gl.TEXTURE_MAG_FILTER,gl.LINEAR);
      gl.texParameteri(gl.TEXTURE_2D,gl.TEXTURE_WRAP_S,gl.CLAMP_TO_EDGE);gl.texParameteri(gl.TEXTURE_2D,gl.TEXTURE_WRAP_T,gl.CLAMP_TO_EDGE);
      gl.uniform1i(locations.uLightField,2); initializeMotes(); imageReady=true; contextLost=false;
      document.getElementById('error').hidden=true; resize(); resume();
    } catch(error) {
      imageReady=false; canvas.style.display='none';
      report('The forest artwork is available, but animated lighting could not start. Enable hardware acceleration in Lively’s web player, then reload.');
      console.error(error);
    }
  }
  function initializeMotes(){
    moteProgram=gl.createProgram();
    const vs=shader(gl.VERTEX_SHADER,window.LUMEN_MOTE_VERTEX),fs=shader(gl.FRAGMENT_SHADER,window.LUMEN_MOTE_FRAGMENT);
    gl.attachShader(moteProgram,vs);gl.attachShader(moteProgram,fs);gl.linkProgram(moteProgram);
    gl.deleteShader(vs);gl.deleteShader(fs);
    if(!gl.getProgramParameter(moteProgram,gl.LINK_STATUS))throw Error(gl.getProgramInfoLog(moteProgram));
    moteLocations={};['uCrop','uSize','uMotePhase','uMotes','uMoteBrightness','uMoteSize'].forEach(k=>moteLocations[k]=gl.getUniformLocation(moteProgram,k));
    motePosition=gl.getAttribLocation(moteProgram,'moteId');moteBuffer=gl.createBuffer();
    gl.bindBuffer(gl.ARRAY_BUFFER,moteBuffer);gl.bufferData(gl.ARRAY_BUFFER,new Float32Array(Array.from({length:160},(_,i)=>i)),gl.STATIC_DRAW);
    gl.bindBuffer(gl.ARRAY_BUFFER,quadBuffer);gl.vertexAttribPointer(quadPosition,2,gl.FLOAT,false,0,0);
  }
  function drawMotes(crop){
    const count=Math.ceil(settings.moteAmount/100*160);
    if(!count||settings.moteBrightness<=0)return;
    gl.useProgram(moteProgram);gl.bindBuffer(gl.ARRAY_BUFFER,moteBuffer);
    gl.enableVertexAttribArray(motePosition);gl.vertexAttribPointer(motePosition,1,gl.FLOAT,false,0,0);
    gl.uniform4f(moteLocations.uCrop,...crop);gl.uniform2f(moteLocations.uSize,canvas.width,canvas.height);
    gl.uniform1f(moteLocations.uMotePhase,motePhase);gl.uniform1f(moteLocations.uMotes,settings.moteAmount/100);
    gl.uniform1f(moteLocations.uMoteBrightness,settings.moteBrightness/100);gl.uniform1f(moteLocations.uMoteSize,settings.moteSize/100);
    gl.enable(gl.BLEND);gl.blendFunc(gl.ONE,gl.ONE);gl.drawArrays(gl.POINTS,0,count);gl.disable(gl.BLEND);
    if(motePosition!==quadPosition)gl.disableVertexAttribArray(motePosition);
    gl.useProgram(program);gl.bindBuffer(gl.ARRAY_BUFFER,quadBuffer);gl.enableVertexAttribArray(quadPosition);gl.vertexAttribPointer(quadPosition,2,gl.FLOAT,false,0,0);
  }
  function resize() {
    const width=innerWidth, height=innerHeight;
    const maxSide=[960,1600,Math.max(width,height)*(devicePixelRatio||1)][settings.quality];
    const scale=Math.min((devicePixelRatio||1), maxSide/Math.max(width,height));
    canvas.width=Math.max(1,Math.round(width*scale)); canvas.height=Math.max(1,Math.round(height*scale));
    if(gl && imageReady) gl.viewport(0,0,canvas.width,canvas.height);
    fallback.style.objectPosition=`${settings.cameraFocus}% 50%`;
    vignette.style.opacity=String(settings.vignette/100);
    lastRender=-Infinity;
  }
  function rgb(hex) { return [1,3,5].map(i=>parseInt(hex.slice(i,i+2),16)/255); }
  function colors(t) {
    let colors = settings.palette===4 ? [settings.customLight,settings.customAccent] : palettes[settings.palette];
    let a=rgb(colors[0]),b=rgb(colors[1]);
    if(settings.colorCycle && !settings.reducedMotion) {
      const angle=colorPhase;
      const wave = phase => .5+.5*Math.sin(angle+phase);
      a=[wave(0),wave(2.1),wave(4.2)].map(v=>.2+.8*v); b=[a[2],a[0],a[1]];
    }
    return [a,b];
  }
  function draw(now) {
    frameId=0;
    if(paused||contextLost||!imageReady||document.hidden) return;
    frameId=requestAnimationFrame(draw);
    const fps=[24,30,60][settings.frameRate];
    const interval=1000/fps, elapsed=now-lastRender;
    if(elapsed < interval-.5) return;
    const dt=clamp((now-lastFrame)/1000,0,.1); lastFrame=now;
    lastRender=Number.isFinite(lastRender) ? lastRender+Math.max(1,Math.floor((elapsed+.5)/interval))*interval : now;
    renderCount++;
    if(!settings.reducedMotion) {
      const tau=Math.PI*2;motionTime=(motionTime+dt)%4096;
      if(settings.lightWaves&&settings.waveSpeed>0)wavePhase=(wavePhase+dt*tau/(50-settings.waveSpeed*.32))%tau;
      if(settings.moteSpeed>0)motePhase=(motePhase+dt*tau/(160-settings.moteSpeed*1.1))%tau;
      if(settings.colorCycle)colorPhase=(colorPhase+dt*tau/(300-settings.cycleSpeed*2.4))%tau;
    }
    const demo=now<testUntil||settings.demoMode;
    let level=audio.step(now,settings,demo);
    if(settings.reducedMotion) level*=.3;
    smoothPointer=smoothPointer.map((v,i)=>v+(pointer[i]-v)*(1-Math.exp(-dt*2)));
    const aspect=innerWidth/innerHeight, imageAspect=image.naturalWidth/image.naturalHeight;
    const zoom=1+settings.zoom/100+((settings.mouseParallax && !settings.reducedMotion) ? .012 : 0);
    const sx=Math.min(1,aspect/imageAspect)/zoom, sy=Math.min(1,imageAspect/aspect)/zoom;
    let ox=(1-sx)*settings.cameraFocus/100, oy=(1-sy)*.5;
    if(settings.mouseParallax&&!settings.reducedMotion) { ox=clamp(ox+smoothPointer[0]*.004,0,1-sx); oy=clamp(oy+smoothPointer[1]*.004,0,1-sy); }
    const [a,b]=colors(motionTime);
    gl.activeTexture(gl.TEXTURE0);gl.bindTexture(gl.TEXTURE_2D,texture);
    gl.uniform4f(locations.uCrop,ox,oy,sx,sy); gl.uniform2f(locations.uSize,canvas.width,canvas.height);
    gl.uniform3fv(locations.uColor,a); gl.uniform3fv(locations.uAccent,b);
    const floats={uLevel:level,uIdle:settings.idleBrightness/100,uIntensity:settings.lightIntensity/100,uCyanMusic:settings.cyanMusic/100,uVioletMusic:settings.violetMusic/100,uFlowerMusic:settings.flowerMusic/100,uMix:(settings.palette===0&&!settings.colorCycle)?0:settings.colorMix/100,uBloom:settings.bloom/100,uSpill:settings.lightSpill/100,uScene:settings.sceneBrightness/100,uWavePhase:wavePhase,uWaveStrength:settings.reducedMotion||!settings.lightWaves?0:settings.waveStrength/100,uWaveDirection:settings.waveDirection,uMotePhase:motePhase,uMotes:settings.moteAmount/100,uMoteBrightness:settings.moteBrightness/100,uMoteSize:settings.moteSize/100};
    Object.entries(floats).forEach(([k,v])=>gl.uniform1f(locations[k],v));
    gl.drawArrays(gl.TRIANGLES,0,6);
    drawMotes([ox,oy,sx,sy]);
    if(preview&&now-panelTime>100) { updateMeter(now,demo); panelTime=now; }
  }
  function suspend() { if(frameId) cancelAnimationFrame(frameId); frameId=0; }
  function resume() { if(!paused&&!contextLost&&imageReady&&!document.hidden&&!frameId) { lastFrame=performance.now(); frameId=requestAnimationFrame(draw); } }
  function setOption(name,value) {
    const def=defs[name]; if(!def) return false;
    if(name==='testLighting') { testUntil=performance.now()+8000; return true; }
    if(def.type==='label'||def.type==='button') return false;
    let next=value;
    if(def.type==='checkbox') next=value===true||value===1||value==='true';
    if(def.type==='slider'||def.type==='dropdown') { next=Number(value); if(!Number.isFinite(next)) return false; next=Math.round(clamp(next,def.min||0,def.max===undefined?def.items.length-1:def.max)); }
    if(def.type==='color'&&!/^#[0-9a-f]{6}$/i.test(String(value))) return false;
    settings[name]=next;
    if(['quality','vignette','cameraFocus','zoom'].includes(name)) resize();
    if(name==='frameRate') lastRender=-Infinity;
    if(name==='audioReact'&&!next) audio.reset();
    syncControl(name);
    return true;
  }
  window.livelyPropertyListener=function(name,value) { livelySeen=true; setOption(name,value); };
  window.livelyAudioListener=function(values) {
    livelySeen=true;
    if(typeof values==='string') { try{values=JSON.parse(values);}catch{return;} }
    audio.ingest(values,performance.now(),settings);
  };
  window.livelyWallpaperPlaybackChanged=function(data) {
    try{ const state=typeof data==='string'?JSON.parse(data):data; if(!state||typeof state.IsPaused!=='boolean') return; paused=state.IsPaused; if(paused){suspend();audio.reset();testUntil=0;}else{lastRender=-Infinity;resume();} }catch{}
  };
  canvas.addEventListener('webglcontextlost',e=>{e.preventDefault();contextLost=true;suspend();canvas.style.display='none';});
  canvas.addEventListener('webglcontextrestored',()=>{canvas.style.display='block';initialize();});
  addEventListener('resize',resize);
  document.addEventListener('visibilitychange',()=>{ if(document.hidden){suspend();audio.reset();}else{lastRender=-Infinity;resume();} });
  addEventListener('pointermove',e=>{pointer=[e.clientX/innerWidth-.5,e.clientY/innerHeight-.5];},{passive:true});

  function syncControl(name) {
    if(!preview) return;
    const el=document.getElementById('option-'+name), out=document.getElementById('value-'+name);
    if(el) { if(defs[name].type==='checkbox') el.checked=settings[name]; else el.value=settings[name]; }
    if(out) out.value=String(settings[name]);
  }
  function updateMeter(now,demo) {
    const level=clamp(audio.level);
    document.getElementById('audioMeter').style.width=(level*100)+'%';
    document.getElementById('audioValue').textContent=Math.round(level*100)+'%';
    let status=demo?'Demo beats / test lighting':(!settings.audioReact?'Audio response off':now-audio.lastInput<600?'Receiving Lively audio':livelySeen?'No recent audio received':'Waiting for Lively audio');
    document.getElementById('audioStatus').textContent=status;
  }
  let activeHelp=null;
  function addControlHelp(row,input,key,text) {
    if(!text) return;
    const help=document.createElement('button');help.type='button';help.className='help-button';help.textContent='?';
    help.setAttribute('aria-label','Help for '+defs[key].text);
    const tooltip=document.createElement('p');tooltip.id='help-'+key;tooltip.className='help-popover';tooltip.textContent=text;tooltip.hidden=true;
    tooltip.setAttribute('role','tooltip');help.setAttribute('aria-describedby',tooltip.id);help.setAttribute('aria-expanded','false');
    input.setAttribute('aria-describedby',tooltip.id);input.title=text;
    let pinned=false;
    const entry={row,close(){tooltip.hidden=true;help.setAttribute('aria-expanded','false');pinned=false;if(activeHelp===entry)activeHelp=null;}};
    const show=()=>{if(activeHelp&&activeHelp!==entry)activeHelp.close();tooltip.hidden=false;help.setAttribute('aria-expanded','true');activeHelp=entry;};
    help.addEventListener('pointerenter',show);help.addEventListener('focus',show);
    help.addEventListener('blur',()=>{if(!pinned)entry.close();});
    row.addEventListener('pointerleave',()=>{if(!pinned&&document.activeElement!==help)entry.close();});
    help.addEventListener('click',event=>{event.preventDefault();event.stopPropagation();if(pinned)entry.close();else{pinned=true;show();}});
    row.appendChild(help);row.appendChild(tooltip);
  }
  addEventListener('pointerdown',event=>{if(activeHelp&&!activeHelp.row.contains(event.target))activeHelp.close();});
  addEventListener('keydown',event=>{if(event.key==='Escape'&&activeHelp)activeHelp.close();});
  function makeControls() {
    const container=document.getElementById('controls'); let group=container;
    Object.entries(defs).forEach(([key,def])=>{
      if(def.type==='label') { group=document.createElement('section'); group.className='group'; const h=document.createElement('h3'); h.textContent=def.value; group.appendChild(h); container.appendChild(group); return; }
      const row=document.createElement('div'); row.className='control';
      const label=document.createElement('label'); label.htmlFor='option-'+key; label.textContent=def.text;
      let input;
      if(def.type==='button') { input=document.createElement('button'); input.textContent=def.text; input.addEventListener('click',()=>setOption(key,true)); }
      else if(def.type==='dropdown') { input=document.createElement('select'); def.items.forEach((title,i)=>{const opt=document.createElement('option');opt.value=i;opt.textContent=title;input.appendChild(opt);}); }
      else { input=document.createElement('input'); input.type=({slider:'range',checkbox:'checkbox',color:'color'})[def.type]; if(def.type==='slider'){input.min=def.min;input.max=def.max;input.step=def.step;const out=document.createElement('output');out.id='value-'+key;out.value=def.value;label.appendChild(out);} }
      input.id='option-'+key;
      if(def.type==='checkbox') {label.className='check';label.appendChild(input);row.appendChild(label);} else if(def.type==='color'){label.appendChild(input);row.appendChild(label);} else {if(def.type!=='button')row.appendChild(label);row.appendChild(input);}
      input.addEventListener('input',()=>setOption(key,def.type==='checkbox'?input.checked:input.value));
      addControlHelp(row,input,key,def.help);
      group.appendChild(row);syncControl(key);
    });
    document.getElementById('hideControls').onclick=()=>{document.getElementById('studio').hidden=true;document.getElementById('showControls').hidden=false;};
    document.getElementById('showControls').onclick=()=>{document.getElementById('studio').hidden=false;document.getElementById('showControls').hidden=true;};
    document.getElementById('resetPreview').onclick=()=>{Object.entries(defs).forEach(([k,d])=>{if(d.type!=='label'&&d.type!=='button')setOption(k,d.value);});audio.reset();testUntil=0;};
  }
  window.lumenGrove={
    setOption,
    getDiagnostics:()=>({ready:imageReady,paused,contextLost,frames:renderCount,canvas:[canvas.width,canvas.height],wavePhase,motePhase,colorPhase,audioLevel:audio.level,testing:performance.now()<testUntil,settings:{...settings}})
  };
  if(preview){document.getElementById('studio').hidden=false;makeControls();}
  [image,emissionMap,lightField].forEach(asset=>{
    asset.onload=()=>{loadedImages++;if(loadedImages===3)initialize();};
    asset.onerror=()=>report('A forest asset is missing. Keep scene.webp, emission-mask.webp and grove-light-field.png beside index.html, then reload.');
  });
  image.src='scene.webp';emissionMap.src='emission-mask.webp';lightField.src='grove-light-field.png';
  resize();
})();
