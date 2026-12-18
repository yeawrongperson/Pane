// Executes the actual scene engine with deterministic time and a recording GL
// interface. Shader rendering is checked separately on GLES/ANGLE.
const fs = require('fs'), vm = require('vm'), assert = require('assert');
const path = require('path');
const root = path.resolve(__dirname, '../../src/Wallflow/LiveWallpapers/northern-lights-outpost-4k');
let now = 0, nextId = 0;
const pending = new Map(), uniforms = {};
const gl = new Proxy({
  getShaderParameter: () => true, getProgramParameter: () => true,
  getUniformLocation: (_, name) => name, getAttribLocation: () => 0,
  uniform1f: (name, value) => { uniforms[name] = value; },
}, { get: (target, name) => target[name] || (/^[A-Z_0-9]+$/.test(name) ? 1 : () => ({})) });
const elements = new Map();
function element(id) {
  if (!elements.has(id)) elements.set(id, { style: {}, hidden: true,
    getContext: () => gl, addEventListener() {} });
  return elements.get(id);
}
const context = {
  console, innerWidth: 1280, innerHeight: 720, devicePixelRatio: 1,
  performance: { now: () => now }, addEventListener() {},
  document: { hidden: false, getElementById: element, addEventListener() {} },
  requestAnimationFrame(fn) { pending.set(++nextId, fn); return nextId; },
  cancelAnimationFrame(id) { pending.delete(id); },
  RoomAudio: class { step() { return 0; } reset() {} ingest() {} },
  Image: class { width = 3840; height = 2160; naturalWidth = 3840; naturalHeight = 2160;
    set src(value) { this.onload?.(); } },
};
context.window = context;
vm.createContext(context);
for (const name of ['properties.js', 'shader.js', 'ice.js', 'engine.js'])
  vm.runInContext(fs.readFileSync(path.join(root, name), 'utf8'), context, { filename: name });
function step(frames = 120, frameMs = 1000 / 60) {
  for (let i = 0; i < frames; i++) {
    now += frameMs;
    const entry = pending.entries().next().value;
    if (entry) { pending.delete(entry[0]); entry[1](now); }
  }
}
const scene = context.northernOutpost;
assert(scene.getDiagnostics().ready, 'Engine failed to initialize');
scene.setOption('auroraMotion', false);
const initial = scene.getDiagnostics();
step(240);
const moving = scene.getDiagnostics();
assert.equal(moving.auroraPhase, initial.auroraPhase, 'Sky clock moved when disabled');
assert(moving.reflectionPhase > .6, 'Default water clock is not visibly advancing');
assert.equal(uniforms.uReflectionPhase, moving.reflectionPhase, 'Water clock did not reach shader');
const slowStart = moving.reflectionPhase;
step(20, 200); // Four seconds at 5 FPS: the old .1s cap halved water speed.
const slowEnd = scene.getDiagnostics().reflectionPhase;
assert(Math.abs((slowEnd - slowStart) - 4 * Math.PI * 2 / 32.8) < 1e-6, 'Low frame rate slowed water clock');
moving.reflectionPhase = slowEnd;
scene.setOption('reflectionSpeed', 0); step();
assert.equal(scene.getDiagnostics().reflectionPhase, moving.reflectionPhase, 'Zero speed changed pose');
scene.setOption('reflectionSpeed', 40);
scene.setOption('reflectionMotion', false); step();
assert.equal(scene.getDiagnostics().reflectionPhase, moving.reflectionPhase);
assert.equal(uniforms.uReflection, 0);
scene.setOption('reflectionMotion', true);
scene.setOption('reducedMotion', true); step();
assert.equal(scene.getDiagnostics().reflectionPhase, moving.reflectionPhase);
assert.equal(uniforms.uReflection, 0);
scene.setOption('reducedMotion', false);
context.livelyWallpaperPlaybackChanged({ IsPaused: true }); step();
assert.equal(scene.getDiagnostics().reflectionPhase, moving.reflectionPhase);
context.livelyWallpaperPlaybackChanged({ IsPaused: false }); step();
assert(scene.getDiagnostics().reflectionPhase > moving.reflectionPhase);
console.log('PASS: actual engine advances independent water clock at 60 and 5 FPS, supplies shader uniform, holds at zero speed/off/reduced motion/pause, and resumes');
