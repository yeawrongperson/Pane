"use strict";

const fluidPaletteNames = [...Object.keys(wallpaperMoods), "Custom 1", "Custom 2"];
const fluidSettings = {
  palette: 0, paletteBackdrop: true, colorOneA: "#29ebf0", colorOneB: "#6847ff",
  colorOneC: "#ff3687", colorTwoA: "#ffb63c", colorTwoB: "#e63362", colorTwoC: "#5316ad",
  audioReact: true, beatStyle: 3, bassSensitivity: 57, kickForce: 38, kickSize: 36,
  inkIntensity: 59, audioFlow: 57, audioSmoothing: 33, ribbonLayout: 0, autoFlow: 0, autoSpeed: 34,
  cursorTrails: true, frameRate: 1, renderScale: 0, colorChangeSpeed: 32
};

const bassDetector = createBassDetector();
let nextKick = 0;
let nextKickTime = -Infinity;
let lastAudioFrame = -Infinity;
let lastMusic = -Infinity;
let lastTrail = -Infinity;
let lastIdleTrail = -Infinity;
let lastLevelSample = -Infinity;
let levelReference = 0.035;
let beatCount = 0;
let emitterPhase = 0;
let idlePhase = 0;
const spectrumTarget = [0, 0, 0];
const spectrumMotion = [0, 0, 0];
const ribbonSources = [
  [[0.37, 0.38, 0.86, 0.59], [0.63, 0.62, -0.86, -0.59]],
  [[0.47, 0.31, 0.29, 0.94], [0.53, 0.31, -0.29, 0.94]],
  [[0.24, 0.40, 0.94, 0.34], [0.76, 0.60, -0.94, -0.34]]
];
let backdrop = wallpaperMoods.Vibrant[0];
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
  if (!Object.hasOwn(fluidSettings, name) || fluidSettings[name] === value) return false;
  const type = typeof fluidSettings[name];
  if (typeof value !== type || (type === "number" && !Number.isFinite(value)) ||
      (type === "string" && !/^#[0-9a-f]{6}$/i.test(value))) return false;
  fluidSettings[name] = value;
  if (name === "palette" || type === "string") refreshFluidPalette();
  if (name === "audioReact") resetFluidAudio();
  if (name === "beatStyle") nextKick = 0;
  return true;
}

function resetFluidAudio() {
  bassDetector.reset();
  nextKick = 0;
  lastAudioFrame = lastMusic = lastLevelSample = nextKickTime = -Infinity;
  levelReference = 0.035;
  spectrumTarget.fill(0);
  spectrumMotion.fill(0);
}

function fluidAudioInput(samples, now) {
  if (!fluidSettings.audioReact) return;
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
  if (fluidSettings.beatStyle !== 3 && bands.kick > 0) {
    nextKick = bands.kick;
    nextKickTime = now;
  }
}

function fluidInk(index, intensity) {
  const first = Math.floor(index);
  const blend = index - first;
  const start = inkColors[first % inkColors.length];
  const end = inkColors[(first + 1) % inkColors.length];
  const energy = intensity / 255;
  const color = start.map((value, channel) => (value + (end[channel] - value) * blend) * energy);
  return { r: color[0], g: color[1], b: color[2] };
}

function makeBassHit(energy, emit) {
  if (fluidSettings.beatStyle === 3) return;
  const index = beatCount++;
  const centerX = 0.5;
  const centerY = 0.5;
  const thrust = fluidSettings.kickForce / 100 * (490 + 1570 * energy);
  const ink = fluidSettings.inkIntensity / 100 * (0.24 + 0.43 * energy);
  const diameter = (0.10 + fluidSettings.kickSize * 0.007) * (0.60 + energy * 0.64);
  const hue = index % 3;

  if (fluidSettings.beatStyle === 1) {
    for (const side of [-1, 1]) {
      emit(0.5 + side * 0.30, 0.49 + side * 0.14 * Math.sin(index),
        -side * thrust, side * thrust * 0.33, fluidInk(hue + (side + 1) / 2, ink), diameter);
      emit(0.5 + side * 0.22, 0.51 + side * 0.08,
        -side * thrust * 0.76, -side * thrust * 0.53, fluidInk(hue + 2, ink * 0.57), diameter * 0.55);
    }
    return;
  }

  const spiral = fluidSettings.beatStyle === 2;
  const count = spiral ? 5 : 4;
  for (let arm = 0; arm < count; arm++) {
    const angle = (arm / count + index * 0.137) * Math.PI * 2;
    const direction = angle + (spiral ? 1.12 : 0.16);
    const radius = spiral ? 0.13 + 0.014 * arm : 0.09;
    emit(centerX + Math.cos(angle) * radius, centerY + Math.sin(angle) * radius,
      Math.cos(direction) * thrust, Math.sin(direction) * thrust,
      fluidInk(hue + arm * 0.81, ink), diameter);
  }
}

function updateFluidEffects(now, dt, emit) {
  if (nextKick > 0) {
    if (now - nextKickTime <= 85) makeBassHit(nextKick, emit);
    nextKick = 0;
  }
  const fresh = now - lastAudioFrame < 220;
  const smoothing = fluidSettings.audioSmoothing / 100;
  for (let index = 0; index < spectrumMotion.length; index++) {
    const target = fresh ? spectrumTarget[index] : 0;
    const time = target > spectrumMotion[index] ? 0.019 + smoothing * 0.083 : 0.072 + smoothing * 0.21;
    spectrumMotion[index] += (target - spectrumMotion[index]) * (1 - Math.exp(-dt / time));
  }
  const [bass, mids, highs] = spectrumMotion;
  const level = Math.max(bass * 0.92, mids * 0.79, highs * 0.56);
  const flow = fluidSettings.audioFlow / 100 * Math.max(0, level - 0.026);
  if (flow > 0.008) {
    emitterPhase = (emitterPhase + dt * (0.12 + fluidSettings.colorChangeSpeed * 0.012) * level) % 3;
    if (now - lastTrail >= 34) {
      lastTrail = now;
      emitRibbons(flow, bass, mids, highs, emit);
    }
  }
  if (fluidSettings.autoFlow === 2 || (fluidSettings.autoFlow === 1 && now - lastMusic >= 1100)) {
    emitIdleDrift(now, dt, emit);
  }
  return (bass * 42 + mids * 13) * flow;
}

function emitRibbons(flow, bass, mids, highs, emit) {
  const hue = (emitterPhase + highs * 0.71) % 3;
  const force = (110 + 555 * mids + 650 * bass) * Math.sqrt(flow);
  const ink = (0.035 + flow * 0.46 + bass * flow * 0.30) * fluidSettings.inkIntensity / 100;
  const width = 0.10 + flow * 0.19 + bass * flow * 0.47;
  const anchors = ribbonSources[fluidSettings.ribbonLayout] ?? ribbonSources[0];
  for (const [index, [x, y, dx, dy]] of anchors.entries()) {
    const bend = (index === 0 ? 1 : -1) * bass * 0.16;
    emit(x, y, (dx - dy * bend) * force, (dy + dx * bend) * force,
      fluidInk(hue + index * 1.18, ink), width);
  }
}

function emitIdleDrift(now, dt, emit) {
  const speed = fluidSettings.autoSpeed / 100;
  if (speed <= 0) return;
  idlePhase += dt * speed * 0.65;
  if (now - lastIdleTrail < 180) return;
  lastIdleTrail = now;
  for (const side of [-1, 1]) {
    const angle = idlePhase + side * 1.31;
    emit(0.5 + side * 0.24 * Math.cos(angle), 0.5 + 0.16 * Math.sin(angle * 1.22),
      -side * Math.sin(angle) * speed * 430, Math.cos(angle * 1.2) * speed * 360,
      fluidInk((idlePhase + (side + 1) / 2) % 3, speed * fluidSettings.inkIntensity / 120),
      0.10 + speed * 0.11);
  }
}

refreshFluidPalette();
