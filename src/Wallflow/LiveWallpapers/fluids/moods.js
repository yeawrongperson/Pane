"use strict";

// Each mood has a backdrop and three colors, ordered from main to accent.
const wallpaperMoods = {
  "Plasma neon": ["#1c092e", "#00dfff", "#ff087e", "#7437ff"],
  "Metro":       ["#080a16", "#ff3679", "#26c5ff", "#8f4dff"],
  "Underground": ["#090c0a", "#92df35", "#244f38", "#d99b32"],
  "Scary":       ["#100308", "#f11528", "#580aa0", "#fd6930"],
  "Cool":        ["#050e17", "#41baff", "#a4ecff", "#2a66e6"],
  "Vibing":      ["#11061c", "#b869ff", "#fb6bb3", "#4f7cef"],
  "Lax":         ["#081615", "#39aeb1", "#668fbc", "#c5c0a2"],
  "High":        ["#10071a", "#ff934f", "#de5fee", "#64e9b7"],
  "Trippy":      ["#0c051d", "#d04dff", "#27ffb6", "#ffdb2d"],
  "Midnight":    ["#02060c", "#355ed8", "#173878", "#7c63d7"],
  "Golden Hour": ["#190910", "#ff9a36", "#ff5b47", "#ffd78f"],
  "Ghost":       ["#090b11", "#dfe7ec", "#667589", "#edf4ff"]
};

function wallpaperRgb(hex) {
  const value = Number.parseInt(hex.slice(1), 16);
  return [value >> 16, (value >> 8) & 255, value & 255];
}
