// Exercise the actual emitter with deterministic spectra and frame timings.
const fs = require('fs'), path = require('path'), vm = require('vm'), assert = require('assert');
const root = path.resolve(__dirname, '../../src/Wallflow/LiveWallpapers/fluids');
function scene() {
  const context = vm.createContext({});
  for (const file of ['moods.js', 'audio.js', 'effects.js'])
    vm.runInContext(fs.readFileSync(path.join(root, file), 'utf8'), context, { filename: file });
  return vm.runInContext('({ fluidSettings, setFluidOption, fluidAudioInput, updateFluidEffects, resetFluidAudio, fluidPhysics, fluidInk, fluidPaletteNames, wallpaperMoods })', context);
}
function run({ fps = 60, seconds = 60, audio = false, options = {}, legacy = false } = {}) {
  const api = scene(), points = [], curls = [], frameCounts = [];
  if (audio) api.setFluidOption("bassReact", true);
  for (const [key, value] of Object.entries(options)) api.setFluidOption(key, value);
  if (legacy) for (const [key, value] of Object.entries({ beatStyle: 1, kickForce: 100, kickSize: 100, ribbonLayout: 0, autoFlow: 0 }))
    assert.equal(api.setFluidOption(key, value), false);
  for (let frame = 0; frame < fps * seconds; frame++) {
    const now = frame * 1000 / fps;
    if (audio) {
      const samples = new Array(128).fill(0);
      for (let bin = 2; bin < 10; bin++) samples[bin] = frame % Math.round(fps / 2) < fps / 8 ? 0.8 : 0.03;
      api.fluidAudioInput(samples, now);
    }
    const before = points.length;
    curls.push(api.updateFluidEffects(now, 1 / fps, (...args) => points.push(args)));
    frameCounts.push(points.length - before);
  }
  for (const [x, y, dx, dy, color, radius] of points) {
    assert([x, y, dx, dy, color.r, color.g, color.b, radius].every(Number.isFinite));
    assert(x >= 0.055 && x <= 0.945 && y >= 0.055 && y <= 0.945, 'Flow left its safe area');
    assert(Math.hypot(dx, dy) < 4.5, 'Autoplay is feeding excessive momentum');
    assert(radius <= 0.36, 'Autoplay injection is too wide');
  }
  return { api, points, curls, frameCounts };
}
const quiet = run(), music = run({ audio: true }), legacy = run({ legacy: true });
assert(quiet.points.length > 7500, 'Autoplay should run several flows without audio');
assert(Math.max(...quiet.frameCounts) >= 4 && Math.min(...quiet.frameCounts.slice(120)) <= 3, 'Visible flow count should evolve');
assert.deepEqual(quiet.points, legacy.points, 'Saved jets should not restore old behavior');
assert(Math.max(...music.curls) > 0.02, 'Bass should gently affect curl');
assert(Math.max(...music.curls) <= 0.2, 'Bass must not reintroduce fine turbulence');
run({ audio: true, options: { driftSpeed: 100, audioFlow: 100, bassSensitivity: 100 } });
assert(Math.abs(music.curls[100] - music.curls[99]) < 0.2, 'Bass response should be eased');
const xs = quiet.points.map(p => p[0]);
assert(Math.max(...xs) - Math.min(...xs) > 0.7, 'Autoplay should cover the width');
const ys = quiet.points.map(p => p[1]);
assert(Math.max(...ys) - Math.min(...ys) > 0.65, 'Autoplay should cover the height');
const thirty = run({ fps: 30 });
assert.equal(thirty.points.length, quiet.points.length, 'Frame cap changed injection rate');
assert.deepEqual(thirty.points, quiet.points, 'Frame cap changed motion or brightness');
for (let look = 0; look < 3; look++) run({ audio: true, options: { autoplayLook: look, driftSpeed: 100, audioFlow: 100 } });
const appearance = scene();
for (let look = 0; look < 3; look++) {
  appearance.setFluidOption('autoplayLook', look);
  assert(appearance.fluidPhysics().curl <= 0.22, 'A look restored excessive fine curl');
}
assert.equal(appearance.fluidPaletteNames[0], 'Plasma neon');
assert.equal(appearance.fluidPaletteNames[12], 'Custom 1', 'Saved custom palette indices changed');
assert.equal(appearance.fluidPaletteNames[13], 'Custom 2', 'Saved custom palette indices changed');
for (let hue = 0; hue < 3; hue += 0.05) {
  const color = appearance.fluidInk(hue, 1);
  const channels = [color.r, color.g, color.b];
  assert(Math.min(...channels) / Math.max(...channels) < 0.22, 'Neon cycling became washed out');
}
assert(run({options:{flowCount:2}}).frameCounts.every(count => count <= 2), 'Maximum flows was ignored');
assert.equal(run({ options: { driftMode: 0 } }).points.length, 0);
assert.equal(run({ options: { driftSpeed: 0 } }).points.length, 0);
const noAudio = run({ audio: true, options: { bassReact: false } });
assert.deepEqual(noAudio.points, quiet.points, 'Disabled audio still affected motion');
assert.deepEqual(run({ audio: true, options: { audioFlow: 0 } }).points, quiet.points);
const quietOnly = run({ audio: true, options: { driftMode: 1 } });
assert.equal(quietOnly.points.length, 0, 'Quiet-only drift stayed active during music');
// Missing audio callbacks release the response without creating a new source.
const stale = music.api;
for (let i = 0; i < 600; i++) stale.updateFluidEffects(61000 + i * 1000 / 60, 1/60, () => {});
assert(stale.updateFluidEffects(72000, 1/60, () => {}) < 0.001, 'Stale audio did not decay');
stale.resetFluidAudio();
let after;
stale.updateFluidEffects(100000, 1/60, (...p) => after = p);
assert(after && Number.isFinite(after[0]), 'Resume failed');
assert.equal(stale.updateFluidEffects(100017, 1/60, () => {}), 0, 'Resume retained old audio');
const properties = JSON.parse(fs.readFileSync(path.join(root, 'LivelyProperties.json')));
assert.equal(properties.palette.items[0], 'Plasma neon');
for (const key of ['beatStyle', 'kickForce', 'kickSize', 'ribbonLayout', 'autoFlow', 'autoSpeed'])
  assert(!(key in properties), 'Retired setting remains visible');
for (const [key, value] of Object.entries(scene().fluidSettings))
  assert.equal(properties[key].value, value, `Default mismatch: ${key}`);
console.log('PASS: evolving multiple flows; screen coverage; bounded force at maximum speed in all looks; 30/60 FPS parity; off/zero/quiet modes; stale and disabled audio; resume; settings defaults.');
