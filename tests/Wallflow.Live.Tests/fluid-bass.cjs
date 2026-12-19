// Audio envelopes drive existing velocity/highlights, never new dye events.
const fs = require('fs'), vm = require('vm'), path = require('path'), assert = require('assert');
const root = path.resolve(__dirname, '../../src/Wallflow/LiveWallpapers/fluids');
function create(enabled = true) {
  const ctx = vm.createContext({});
  for (const file of ['moods.js', 'audio.js', 'effects.js'])
    vm.runInContext(fs.readFileSync(path.join(root, file), 'utf8'), ctx);
  const api = vm.runInContext('({fluidAudioInput, updateFluidEffects, setFluidOption, resetFluidAudio, bassMotion})', ctx);
  if (enabled) api.setFluidOption('bassReact', true);
  return api;
}
function frame(api, n, bass, highs = 0, feed = true) {
  const spectrum = Array(128).fill(0);
  for (let i = 2; i < 10; i++) spectrum[i] = bass;
  for (let i = 16; i < 128; i++) spectrum[i] = highs;
  if (feed) api.fluidAudioInput(spectrum, n * 1000 / 60);
  const points = [];
  api.updateFluidEffects(n * 1000 / 60, 1/60, (...p) => points.push(p));
  const result = { ...api.bassMotion, points };
  for (const key of ['push', 'swell', 'glow']) assert(result[key] >= 0 && result[key] <= 1);
  assert(result.speed >= 1 && result.speed <= 2.6);
  return result;
}
const shipped = create(false);
assert.equal(shipped.setFluidOption('audioReact', true), false, 'Legacy audio flag must be retired');
for (let i = 0; i < 180; i++) {
 const f = frame(shipped, i, i % 30 < 5 ? 0.011 : 0.003);
 assert.equal(f.speed, 1, 'Shipped defaults must not react to music');
 assert.equal(f.glow, 0);
}
const a = create();
for (let i = 0; i < 60; i++) {
  const f = frame(a, i, 0);
  assert.equal(f.push, 0); assert.equal(f.swell, 0); assert.equal(f.glow, 0);
}
const pulse = [];
for (let i = 60; i < 180; i++) pulse.push(frame(a, i, i < 64 ? 0.6 : 0));
assert(Math.max(...pulse.map(f => f.push)) > 0.1, 'Kick did not move existing fluid');
assert(pulse[0].push < pulse[3].push, 'Kick should ease into its shove');
assert(pulse.at(-1).push < 0.02, 'Kick did not settle');
assert(Math.max(...pulse.map(f => f.glow)) < 0.6, 'Glow is overpowering at default reaction');
assert(pulse.every(f => f.points.length <= 5), 'Kick spawned extra dye injections');
const sustained = create();
let held;
for (let i = 0; i < 180; i++) held = frame(sustained, i, 0.25);
assert(held.swell > 0.15 && held.push < 0.01, 'Sustained bass should roll without repeated kicks');
for (let i = 180; i < 900; i++) held = frame(sustained, i, 0, 0, false);
assert(held.push < 0.001 && held.swell < 0.001 && held.glow < 0.001, 'Stale audio did not release');
const highs = create();
for (let i = 0; i < 120; i++) {
  const f = frame(highs, i, 0, 0.7);
  assert.equal(f.push, 0); assert.equal(f.swell, 0); assert.equal(f.glow, 0);
}
for (const [key, value] of [['bassReact', false], ['audioFlow', 0]]) {
  const off = create(), silent = create();
  off.setFluidOption(key, value);
  for (let i = 0; i < 180; i++) {
    const f = frame(off, i, i % 30 < 5 ? 0.8 : 0.03);
    const reference = frame(silent, i, 0);
    assert.equal(f.push, 0); assert.equal(f.swell, 0); assert.equal(f.glow, 0);
    assert.equal(f.speed, 1);
    assert.deepEqual(f.points, reference.points, 'Off/zero changed approved autoplay inputs');
  }
}
a.resetFluidAudio();
assert.equal(a.bassMotion.push, 0); assert.equal(a.bassMotion.glow, 0);
// Real loopback levels measured on the user's speakers are roughly two orders
// of magnitude below the original synthetic test's 0.6 signal.
for (const amount of [57, 100]) {
  const quietTrack = create();
  quietTrack.setFluidOption('audioFlow', amount);
  let kicks = 0, peak = 0, previousPush = 0, peakSpeed = 1, slowestSpeed = 2.6;
  for (let i = 0; i < 600; i++) {
    // 120 BPM, with nonzero bass between beats as in mastered music.
    const level = i % 30 < 5 ? 0.011 : 0.003;
    const f = frame(quietTrack, i, level);
    peak = Math.max(peak, f.push);
    peakSpeed = Math.max(peakSpeed, f.speed);
    if (i > 60) slowestSpeed = Math.min(slowestSpeed, f.speed);
    if (f.push > previousPush + 0.015) kicks++;
    previousPush = f.push;
  }
  assert(kicks > 10, 'Typical speaker levels did not repeatedly trigger a kick');
  assert(peak > amount / 100 * 0.2, 'Kick is too weak at actual playback levels');
  assert(peakSpeed > 1 + amount / 100 * 0.65, 'Typical speaker levels did not accelerate the fluid');
  assert(peakSpeed - slowestSpeed > 0.1, 'Transport did not vary with repeated kicks');
}
console.log('PASS: soft kick attack/release; sustained roll; bounded glow; no extra dye; high-only rejection; stale audio release; off/zero baseline; reset.');
