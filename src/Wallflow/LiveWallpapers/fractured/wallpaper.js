"use strict";

const canvas = document.getElementById("wallpaper");
const context = canvas.getContext("2d", { alpha: false });
const settings = {
  autoPath: 1, autoSpeed: 30, followMouse: true, mousePull: 85, meshMotion: 0,
  audioMode: 3, audioBand: 0, audioStrength: 43, audioSmooth: 45, palette: 0,
  baseColor: "#080b11", keyColor: "#b3c6dd", fillColor: "#405a82",
  accentColor: "#8c63ab", baseColorTwo: "#100818", keyColorTwo: "#85f1ef",
  fillColorTwo: "#744fcc", accentColorTwo: "#f87b76",
  keyStrength: 65, fillStrength: 28, lightSize: 38, meshDensity: 290,
  meshDepth: 37, edgeStrength: 0, frameRate: 1, renderScale: 0,
  fillMode: 1, colorDrift: 0
};

const palettes = [
  null,
  ["#07101d", "#75c8ff", "#2452b1", "#b4eaff"],
  ["#071318", "#5bffd6", "#6149c9", "#e070ed"],
  ["#180d12", "#ffad60", "#a4448a", "#f84d3e"],
  ["#110a1c", "#d3a6ff", "#5e47dc", "#d460dd"],
  ["#0b0c0d", "#d6dce3", "#6d747e", "#b3c5d7"],
  ...Object.values(wallpaperMoods)
];
const customTwoIndex = palettes.length;
const resolutionScales = [1, 0.75, 0.5];
const frameRates = [30, 60];
const bandRanges = [[0, 0.09], [0.09, 0.38], [0.38, 1], [0, 1]];
const clamp = (value, low, high) => Math.max(low, Math.min(high, value));
const mix = (start, end, amount) => start + (end - start) * amount;
const ease = (seconds, timeConstant) => 1 - Math.exp(-seconds / timeConstant);

let width = 1;
let height = 1;
let pixelRatio = 1;
let vertices = [];
let triangles = [];
let baseColor;
let keyColor;
let fillColor;
let accentColor;
let meshDirty = true;
let resolutionDirty = true;
let paintDirty = true;
let paused = false;
let frameRequest = 0;
let lastFrame = null;
let nextFrameTime = null;
let clock = 0;
let pathPhase = 0;
let lightX = 0.54;
let lightY = 0.44;
let audioEnergy = 0;
let lastAudioTime = -Infinity;
const audioBands = [0, 0, 0, 0];
const mouse = { x: 0.54, y: 0.44, time: -Infinity };

function updatePalette() {
  const custom = settings.palette === customTwoIndex
    ? [settings.baseColorTwo, settings.keyColorTwo, settings.fillColorTwo, settings.accentColorTwo]
    : [settings.baseColor, settings.keyColor, settings.fillColor, settings.accentColor];
  [baseColor, keyColor, fillColor, accentColor] = (palettes[settings.palette] ?? custom).map(wallpaperRgb);
}

function resizeCanvas() {
  width = Math.max(1, window.innerWidth);
  height = Math.max(1, window.innerHeight);
  pixelRatio = (window.devicePixelRatio || 1) * resolutionScales[settings.renderScale];
  canvas.width = Math.max(1, Math.round(width * pixelRatio));
  canvas.height = Math.max(1, Math.round(height * pixelRatio));
  context.setTransform(canvas.width / width, 0, 0, canvas.height / height, 0, 0);
  context.lineJoin = "round";
}

function buildMesh() {
  // A stable seed preserves the pattern across reloads at the same aspect ratio.
  let seed = 77497;
  function random() {
    seed = (Math.imul(seed, 1664525) + 1013904223) >>> 0;
    return seed / 4294967296;
  }

  const margin = height * 0.12;
  const left = -margin;
  const right = width + margin;
  const top = -margin;
  const bottom = height + margin;
  const points = [[left, top], [right, top], [right, bottom], [left, bottom]];
  const count = clamp(Math.round(settings.meshDensity * width / height / (16 / 9)), 12, 1900);

  for (let index = 0; index < count; index++) {
    points.push([mix(left, right, random()), mix(top, bottom, random())]);
  }

  const spacing = Math.sqrt(width * height / count);
  vertices = points.map(([x, y]) => ({
    x, y, z: 0,
    elevation: (random() - 0.5) * spacing,
    phase: x / height * 5.2 + y / height * 3.7
  }));
  const indices = Delaunay.triangulate(points);
  triangles = [];

  for (let index = 0; index < indices.length; index += 3) {
    const a = vertices[indices[index]];
    let b = vertices[indices[index + 1]];
    let c = vertices[indices[index + 2]];
    if ((b.x - a.x) * (c.y - a.y) < (b.y - a.y) * (c.x - a.x)) {
      [b, c] = [c, b];
    }
    const path = new Path2D();
    path.moveTo(a.x, a.y);
    path.lineTo(b.x, b.y);
    path.lineTo(c.x, c.y);
    path.closePath();
    triangles.push({
      a, b, c, path,
      x: (a.x + b.x + c.x) / 3,
      y: (a.y + b.y + c.y) / 3,
      ux: b.x - a.x, uy: b.y - a.y, vx: c.x - a.x, vy: c.y - a.y,
      tone: 0.89 + random() * 0.22
    });
  }
}

function autoLightPosition(phase) {
  switch (settings.autoPath) {
    case 1:
      return [0.5 + 0.29 * Math.sin(phase), 0.48 + 0.23 * Math.sin(phase * 0.69 + 0.8)];
    case 2:
      return [0.5 + 0.31 * Math.cos(phase), 0.5 + 0.3 * Math.sin(phase)];
    case 3:
      return [0.5 + 0.43 * Math.sin(phase), 0.48 + 0.12 * Math.sin(2 * phase + 1)];
    default:
      return [0.54, 0.44];
  }
}

function readAudioBand(samples, range) {
  const start = Math.floor(samples.length * range[0]);
  const end = Math.max(start + 1, Math.ceil(samples.length * range[1]));
  let sum = 0;
  let peak = 0;
  for (let index = start; index < end; index++) {
    const sample = clamp(Number(samples[index]) || 0, 0, 1);
    sum += sample * sample;
    peak = Math.max(peak, sample);
  }
  return Math.sqrt(sum / (end - start)) * 0.67 + peak * 0.33;
}

function lightAt(triangle, nx, ny, nz, z, lx, ly, lz, radius) {
  const dx = lx - triangle.x;
  const dy = ly - triangle.y;
  const dz = lz - z;
  const distance = Math.sqrt(dx * dx + dy * dy + dz * dz);
  const lambert = clamp((nx * dx + ny * dy + nz * dz) / (distance || 1), 0, 1);
  return (0.1 + 0.9 * lambert) / (1 + (dx * dx + dy * dy) / (radius * radius));
}

function fillPosition(pulse) {
  switch (settings.fillMode) {
    case 2:
      return [0.50 + 0.35 * Math.cos(clock * 0.39 + Math.PI), 0.50 + 0.32 * Math.sin(clock * 0.46)];
    case 3: {
      const side = lightX <= 0.5 ? 1 : -1;
      return [0.5 + side * (0.08 + pulse * 0.31), 0.73 - pulse * 0.53];
    }
    default:
      return [1 - lightX * 0.73, 0.90 - lightY * 0.44];
  }
}

function draw(wave, pulse, movement) {
  context.fillStyle = `rgb(${baseColor.join(",")})`;
  context.fillRect(0, 0, width, height);
  const travel = clock * 2.2;
  const depth = settings.meshDepth / 100;
  const mainX = (lightX + Math.cos(clock * 1.9) * movement * 0.17) * width;
  const mainY = (lightY + Math.sin(clock * 1.5) * movement * 0.22) * height;
  const radius = height * mix(0.09, 1.25, settings.lightSize / 100);
  const mainHeight = height * (0.13 + settings.lightSize * 0.002);
  const mainGain = (settings.keyStrength / 100) * (1.11 + pulse * 0.95);
  const fillGain = settings.fillMode === 0 ? 0
    : settings.fillStrength / 100 * (0.82 + (settings.fillMode === 3 ? audioEnergy * 1.05 : 0));
  const [fillPositionX, fillPositionY] = fillPosition(audioEnergy);
  const fillX = fillPositionX * width;
  const fillY = fillPositionY * height;
  const cycle = clock * settings.colorDrift * 0.012;
  const hueMix = settings.colorDrift ? (1 - Math.cos(cycle)) * 0.5 : 0;
  const primary = keyColor.map((value, index) => mix(value, accentColor[index], hueMix));
  const secondary = fillColor.map((value, index) => mix(value, keyColor[index], hueMix * 0.72));
  const edges = settings.edgeStrength / 100;

  for (const vertex of vertices) {
    vertex.z = vertex.elevation * depth +
      Math.sin(vertex.phase - travel) * wave +
      Math.sin(vertex.phase * 1.64 + travel * 1.3) * movement * height * 0.032;
  }

  for (const triangle of triangles) {
    const { a, b, c, ux, uy, vx, vy, tone, path } = triangle;
    const uz = b.z - a.z;
    const vz = c.z - a.z;
    const crossX = uy * vz - uz * vy;
    const crossY = uz * vx - ux * vz;
    const crossZ = ux * vy - uy * vx;
    const normalLength = Math.sqrt(crossX ** 2 + crossY ** 2 + crossZ ** 2) || 1;
    const nx = crossX / normalLength;
    const ny = crossY / normalLength;
    const nz = crossZ / normalLength;
    const z = (a.z + b.z + c.z) / 3;
    const key = lightAt(triangle, nx, ny, nz, z, mainX, mainY, mainHeight, radius) * mainGain;
    const fill = fillGain ? lightAt(triangle, nx, ny, nz, z, fillX, fillY, height * 0.34, height * 0.64) * fillGain : 0;
    const r = Math.min(255, (baseColor[0] + tone * (primary[0] * key + secondary[0] * fill)) | 0);
    const g = Math.min(255, (baseColor[1] + tone * (primary[1] * key + secondary[1] * fill)) | 0);
    const bColor = Math.min(255, (baseColor[2] + tone * (primary[2] * key + secondary[2] * fill)) | 0);
    context.fillStyle = `rgb(${r},${g},${bColor})`;
    context.strokeStyle = context.fillStyle;
    context.lineWidth = 1 / pixelRatio;
    context.stroke(path);
    context.fill(path);
    if (edges > 0) {
      context.lineWidth = 0.8;
      context.strokeStyle = `rgba(0,0,0,${edges * 0.65})`;
      context.stroke(path);
    }
  }
}

function queueFrame() {
  if (!paused && !document.hidden && !frameRequest) {
    frameRequest = requestAnimationFrame(renderFrame);
  }
}

function renderFrame(now) {
  frameRequest = 0;
  if (paused || document.hidden) return;
  const interval = 1000 / frameRates[settings.frameRate];
  if (nextFrameTime !== null && now < nextFrameTime - 0.45 && !paintDirty) {
    queueFrame();
    return;
  }
  const dt = lastFrame === null ? 1 / 60 : clamp((now - lastFrame) / 1000, 0.001, 0.075);
  lastFrame = now;
  nextFrameTime = nextFrameTime === null || now < nextFrameTime - 0.45
    ? now + interval
    : Math.max(now - interval + 0.45, nextFrameTime) + interval;
  clock += dt;
  pathPhase += dt * (settings.autoSpeed / 100) * 1.3;

  if (resolutionDirty) resizeCanvas();
  if (meshDirty) buildMesh();
  resolutionDirty = false;
  meshDirty = false;

  const audioTarget = settings.audioMode > 0 && now - lastAudioTime < 250
    ? clamp((audioBands[settings.audioBand] - 0.007) * settings.audioStrength / 100 * 3.3, 0, 1)
    : 0;
  const smoothing = settings.audioSmooth / 100;
  const timeConstant = audioTarget > audioEnergy ? mix(0.018, 0.24, smoothing) : mix(0.055, 0.56, smoothing);
  const hadAudio = audioEnergy > 0;
  audioEnergy = mix(audioEnergy, audioTarget, ease(dt, timeConstant));
  if (audioEnergy < 0.001 && audioTarget === 0) audioEnergy = 0;

  const [autoX, autoY] = autoLightPosition(pathPhase);
  const mouseAge = now - mouse.time;
  const mouseWeight = settings.followMouse
    ? (settings.mousePull / 100) * (settings.autoPath ? clamp(1 - (mouseAge - 850) / 1700, 0, 1) : 1)
    : 0;
  const targetX = mix(autoX, mouse.x, mouseWeight);
  const targetY = mix(autoY, mouse.y, mouseWeight);
  const moving = Math.abs(targetX - lightX) + Math.abs(targetY - lightY) > 0.00015;
  const nextX = moving ? mix(lightX, targetX, ease(dt, 0.16)) : targetX;
  const nextY = moving ? mix(lightY, targetY, ease(dt, 0.16)) : targetY;
  const lightChanged = lightX !== nextX || lightY !== nextY;
  lightX = nextX;
  lightY = nextY;

  const wave = settings.meshMotion / 100 * height * 0.027;
  const pulse = (settings.audioMode & 1) ? audioEnergy : 0;
  const movement = (settings.audioMode & 2) ? audioEnergy : 0;
  const animated = (settings.autoPath > 0 && settings.autoSpeed > 0) || moving ||
    (settings.fillMode === 2 && settings.fillStrength > 0) || settings.colorDrift > 0 ||
    wave > 0 || (mouseWeight > 0 && settings.autoPath > 0);
  if (paintDirty || animated || lightChanged || audioEnergy > 0 || hadAudio) {
    draw(wave, pulse, movement);
  }
  paintDirty = false;
  if (animated || audioEnergy > 0) {
    queueFrame();
  } else {
    lastFrame = null;
    nextFrameTime = null;
  }
}

window.livelyPropertyListener = (name, value) => {
  if (!Object.hasOwn(settings, name)) return;
  const defaultType = typeof settings[name];
  if (defaultType === "number" && !Number.isFinite(value)) return;
  if (defaultType === "boolean" && typeof value !== "boolean") return;
  if (defaultType === "string" && !/^#[0-9a-f]{6}$/i.test(value)) return;
  if (settings[name] === value) return;
  settings[name] = value;
  if (name === "palette" || defaultType === "string") updatePalette();
  if (name === "meshDensity") meshDirty = true;
  if (name === "renderScale") resolutionDirty = true;
  if (name === "frameRate") nextFrameTime = null;
  paintDirty = true;
  queueFrame();
};

window.livelyAudioListener = samples => {
  if (paused || !settings.audioMode || !samples?.length) return;
  for (let index = 0; index < bandRanges.length; index++) {
    audioBands[index] = readAudioBand(samples, bandRanges[index]);
  }
  lastAudioTime = performance.now();
  if (audioBands[settings.audioBand] > 0.007 && settings.audioStrength > 0) queueFrame();
};

window.livelyWallpaperPlaybackChanged = data => {
  try {
    const state = typeof data === "string" ? JSON.parse(data) : data;
    if (typeof state?.IsPaused !== "boolean") return;
    paused = state.IsPaused;
    updatePlayback();
  } catch {
    // Ignore invalid notifications and keep the last known playback state.
  }
};

function updatePlayback() {
  if (paused || document.hidden) {
    if (frameRequest) cancelAnimationFrame(frameRequest);
    frameRequest = 0;
    lastFrame = null;
    nextFrameTime = null;
    audioEnergy = 0;
    lastAudioTime = -Infinity;
  } else {
    paintDirty = true;
    queueFrame();
  }
}

window.addEventListener("mousemove", event => {
  if (!settings.followMouse || settings.mousePull === 0) return;
  mouse.x = clamp(event.clientX / width, 0, 1);
  mouse.y = clamp(event.clientY / height, 0, 1);
  mouse.time = performance.now();
  queueFrame();
});

window.addEventListener("resize", () => {
  resolutionDirty = true;
  meshDirty = true;
  paintDirty = true;
  queueFrame();
});

document.addEventListener("visibilitychange", updatePlayback);
updatePalette();
queueFrame();
