"use strict";

const fluidPaletteNames = [...Object.keys(wallpaperMoods), "Custom 1", "Custom 2"];
const fluidSettings = {
  palette: 0, paletteBackdrop: true, colorOneA: "#29ebf0", colorOneB: "#6847ff",
  colorOneC: "#ff3687", colorTwoA: "#ffb63c", colorTwoB: "#e63362", colorTwoC: "#5316ad",
  bassReact: false, bassSensitivity: 57, inkIntensity: 59, audioFlow: 57,
  audioSmoothing: 65, driftMode: 2, driftSpeed: 34, autoplayLook: 0, flowCount: 5,
  cursorTrails: true, frameRate: 1, renderScale: 0, colorChangeSpeed: 32
};

const bassDetector = createBassDetector();
let lastAudioFrame = -Infinity;
let lastMusic = -Infinity;
let lastLevelSample = -Infinity;
let levelReference = 0.035;
let bassReference = 0.004;
let flowTime = 0;
let colorPhase = 0;
let emissionTime = 0;
let driftBlend = 0;
let pendingBassKick = 0;
let kickDrive = 0;
let bassPulse = 0;
const bassMotion = { push: 0, swell: 0, glow: 0, speed: 1 };
const spectrumTarget = [0, 0, 0];
const spectrumMotion = [0, 0, 0];
let backdrop = wallpaperMoods["Plasma neon"][0];
let inkColors;

function refreshFluidPalette() {
  const mood = wallpaperMoods[fluidPaletteNames[fluidSettings.palette]];
  const isSecond = fluidPaletteNames[fluidSettings.palette] === "Custom 2";
  const customColors = isSecond
    ? [fluidSettings.colorTwoA, fluidSettings.colorTwoB, fluidSettings.colorTwoC]
    : [fluidSettings.colorOneA, fluidSettings.colorOneB, fluidSettings.colorOneC];
  inkColors = (mood ? mood.slice(1) : customColors).map(wallpaperRgb);
  backdrop = mood?.[0] ?? "#000000";
}


function setFluidOption(name, value) {
  // Old jet, kick and drift settings intentionally have no effect on this motion.
  if (!Object.hasOwn(fluidSettings, name) || fluidSettings[name] === value) return false;
  const type = typeof fluidSettings[name];
  if (typeof value !== type || (type === "number" && !Number.isFinite(value)) ||
      (type === "string" && !/^#[0-9a-f]{6}$/i.test(value))) return false;
  if (type === "number") {
    const maximum = name === "palette" ? fluidPaletteNames.length - 1
      : name === "driftMode" || name === "renderScale" || name === "autoplayLook" ? 2
        : name === "flowCount" ? 5 : name === "frameRate" ? 1 : 100;
    value = Math.max(name === "flowCount" ? 2 : 0, Math.min(maximum, value));
    if (["palette", "driftMode", "renderScale", "frameRate", "autoplayLook", "flowCount"].includes(name)) value = Math.round(value);
  }
  fluidSettings[name] = value;
  if (name === "palette" || type === "string") refreshFluidPalette();
  if (name === "bassReact") resetFluidAudio();
  return true;
}

function resetFluidAudio() {
  bassDetector.reset();
  lastAudioFrame = lastMusic = lastLevelSample = -Infinity;
  levelReference = 0.035;
  bassReference = 0.004;
  spectrumTarget.fill(0);
  spectrumMotion.fill(0);
  pendingBassKick = kickDrive = bassPulse = 0;
  bassMotion.push = bassMotion.swell = bassMotion.glow = 0;
  bassMotion.speed = 1;
  emissionTime = 0;
}

function fluidAudioInput(samples, now) {
  if (!fluidSettings.bassReact) return;
  const bands = bassDetector.sample(samples, now, fluidSettings.bassSensitivity / 100);
  if (!bands) return;
  lastAudioFrame = now;
  const level = Math.max(bands.low, bands.mids * 1.3, bands.highs * 1.6);
  const dt = Math.max(8, Math.min(150, now - lastLevelSample));
  lastLevelSample = now;
  const reference = Math.max(0.035, level * 0.48);
  levelReference += (reference - levelReference) * (1 - Math.exp(-dt / (reference > levelReference ? 440 : 3300)));
  if (level > 0.008) lastMusic = now;
  const bassGain = 0.62 + fluidSettings.bassSensitivity * 0.012;
  for (const [index, energy] of [bands.low * bassGain, bands.mids * 1.65, bands.highs * 2.15].entries()) {
    const signal = Math.max(0, energy - 0.0035);
    spectrumTarget[index] = signal / (signal + levelReference);
  }
  // Normalize bass against its own slowly adapting level, so mids/highs and
  // modest playback volumes do not bury the reaction. Keep a silence gate.
  const bassLevel = bands.low * bassGain;
  const bassTarget = Math.max(0.0015, bassLevel * 0.55);
  bassReference += (bassTarget - bassReference) * (1 - Math.exp(-dt / (bassTarget > bassReference ? 400 : 2200)));
  const bassSignal = bassLevel < 0.0007 ? 0 : Math.max(0, bassLevel - 0.00035);
  spectrumTarget[0] = bassSignal / (bassSignal + bassReference);
  // A kick changes momentum in the existing field; it never injects new dye.
  pendingBassKick = Math.max(pendingBassKick, bands.kick);
}

function fluidInk(index, intensity) {
  const first = Math.floor(index);
  const blend = index - first;
  const start = inkColors[first % inkColors.length];
  const end = inkColors[(first + 1) % inkColors.length];
  const energy = intensity / 255;
  let color = start.map((value, channel) => value + (end[channel] - value) * blend);
  if (fluidSettings.palette === 0) {
    // Keep the default neon inks saturated while cycling between cyan, pink
    // and violet. Plain RGB crossfades introduce a washed-out grey component.
    const peak = Math.max(...color);
    const neutral = Math.min(...color) * 0.85;
    color = color.map(value => (value - neutral) * peak / Math.max(1, peak - neutral));
  }
  color = color.map(value => value * energy);
  return { r: color[0], g: color[1], b: color[2] };
}


// Independent moving pointers steer through a shared fluid field. Their ink
// interacts in the solver; softly fading extra pointers vary the visible count.
// Positions survive audio reset and pause. No emitter stays anchored to a nozzle.
const flowParticles = Array.from({ length: 5 }, (_, i) => ({
  x: 0.5 + 0.34 * Math.cos(i * 2.4), y: 0.5 + 0.32 * Math.sin(i * 2.4),
  vx: 0, vy: 0
}));
const autoplayLooks = [
  { density: 0.08, velocity: 0.75, curl: 0.12, speed: 1, width: 0.30, force: 600, ink: 0.017 },
  { density: 0.13, velocity: 0.85, curl: 0.22, speed: 1.35, width: 0.34, force: 750, ink: 0.015 },
  { density: 0.18, velocity: 1.25, curl: 0.08, speed: 0.8, width: 0.36, force: 400, ink: 0.018 }
];

function fluidPhysics() {
  return autoplayLooks[fluidSettings.autoplayLook];
}

function advanceFlow(tick, bass, emit) {
  const look = fluidPhysics();
  const speed = fluidSettings.driftSpeed / 100;
  if (speed === 0) return;
  flowTime += tick * (0.45 + speed * 1.6) * look.speed * (1 + bass * 0.10);
  colorPhase = (colorPhase + tick * fluidSettings.colorChangeSpeed * 0.0018) % 3;
  const travelSpeed = (0.035 + speed * 0.16) * look.speed * (1 + bass * 0.10);
  // Read all neighbors before moving any particle, so steering is symmetric.
  const previous = flowParticles.map(p => ({ ...p }));
  for (let i = 0; i < fluidSettings.flowCount; i++) {
    const p = flowParticles[i], old = previous[i];
    const phase = i * 2.39996;
    const targetX = 0.5 + 0.43 * Math.sin(flowTime * 0.23 + phase);
    const targetY = 0.5 + 0.42 * Math.sin(flowTime * 0.31 + phase * 1.7 + 0.8);
    let sx = targetX - old.x, sy = targetY - old.y;
    for (let j = 0; j < fluidSettings.flowCount; j++) {
      if (j === i) continue;
      const dx = old.x - previous[j].x, dy = old.y - previous[j].y;
      const distance = Math.hypot(dx, dy);
      if (distance > 0 && distance < 0.20) {
        const weight = (0.20 - distance) / 0.20;
        // Curving encounters create separation and eddies instead of head-on jets.
        sx += (dx - dy * 0.7) / distance * weight * 0.35;
        sy += (dy + dx * 0.7) / distance * weight * 0.35;
      }
    }
    const length = Math.max(0.001, Math.hypot(sx, sy));
    const ease = 1 - Math.exp(-tick * 1.8);
    p.vx += (sx / length * travelSpeed - p.vx) * ease;
    p.vy += (sy / length * travelSpeed - p.vy) * ease;
    p.x = Math.max(0.055, Math.min(0.945, p.x + p.vx * tick));
    p.y = Math.max(0.055, Math.min(0.945, p.y + p.vy * tick));
    // Two persistent flows, up to three additional ones easing in and out.
    const life = i < 2 ? 1 : Math.max(0, Math.sin(flowTime * 0.22 + i * 1.9));
    const weight = life * life * (3 - 2 * life) * driftBlend;
    if (weight < 0.002) continue;
    const dx = (p.x - old.x) * look.force * weight;
    const dy = (p.y - old.y) * look.force * weight;
    emit(p.x, p.y, dx, dy,
      fluidInk((colorPhase + i * 0.63) % 3, look.ink * fluidSettings.inkIntensity / 100 * weight),
      look.width);
  }
}

function updateFluidEffects(now, dt, emit) {
  dt = Math.max(0, Math.min(0.04, dt));
  const fresh = fluidSettings.bassReact && now - lastAudioFrame < 220;
  const smoothing = fluidSettings.audioSmoothing / 100;
  for (let index = 0; index < spectrumMotion.length; index++) {
    const target = fresh ? spectrumTarget[index] : 0;
    const time = target > spectrumMotion[index] ? 0.22 + smoothing * 0.40 : 0.65 + smoothing * 0.65;
    spectrumMotion[index] += (target - spectrumMotion[index]) * (1 - Math.exp(-dt / time));
  }
  const bass = spectrumMotion[0] * fluidSettings.audioFlow / 100;
  kickDrive = Math.max(kickDrive, pendingBassKick);
  pendingBassKick = 0;
  kickDrive *= Math.exp(-dt / 0.22);
  const pulseTime = kickDrive > bassPulse ? 0.055 : 0.38;
  bassPulse += (kickDrive - bassPulse) * (1 - Math.exp(-dt / pulseTime));
  const reaction = fluidSettings.bassReact ? fluidSettings.audioFlow / 100 : 0;
  bassMotion.push = bassPulse * reaction;
  bassMotion.swell = bass;
  bassMotion.glow = Math.min(1, bassMotion.push * 0.85 + bass * 0.15);
  // Briefly accelerate transport along the fluid's existing local velocity.
  // This is a simulation change; display coordinates remain untouched.
  bassMotion.speed = Math.min(2.6, 1 + bassMotion.push * 2.8 + bass * 0.12);
  const active = fluidSettings.driftMode === 2 ||
    (fluidSettings.driftMode === 1 && now - lastMusic >= 1100);
  // Fixed steps cover both steering and injection, preserving 30/60 FPS motion.
  const tick = 1 / 60;
  emissionTime += dt;
  while (emissionTime >= tick - 1e-9) {
    emissionTime = Math.max(0, emissionTime - tick);
    driftBlend += ((active ? 1 : 0) - driftBlend) * (1 - Math.exp(-tick / 0.8));
    if (active || driftBlend >= 0.001) advanceFlow(tick, bass, emit);
  }
  return bass * 0.2;
}

refreshFluidPalette();
