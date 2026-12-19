"use strict";

function createBassDetector() {
  let previous = 0;
  let average = 0;
  let peak = 0;
  let armed = true;
  let previousTime = -Infinity;
  let lastKick = -Infinity;

  function reset() {
    previous = average = peak = 0;
    armed = true;
    previousTime = lastKick = -Infinity;
  }

  function rms(samples, first, end) {
    let sum = 0;
    for (let index = first; index < end; index++) {
      const sample = Number(samples[index]);
      const level = Number.isFinite(sample) ? Math.max(0, Math.min(64, sample)) : 0;
      sum += level * level;
    }
    return Math.sqrt(sum / Math.max(1, end - first));
  }

  function sample(spectrum, now, sensitivity) {
    if (!(spectrum?.length >= 4)) return null;
    if (now - previousTime > 420) reset();
    const dt = Math.max(8, Math.min(100, now - previousTime));
    previousTime = now;
    // Lively averages adjacent FFT bins. Skip DC and the first bin it bleeds into.
    const lowStart = Math.min(2, spectrum.length - 3);
    const lowEnd = Math.max(lowStart + 1, Math.round(spectrum.length * 0.078));
    const midEnd = Math.max(lowEnd + 1, Math.round(spectrum.length * 0.31));
    const subEnd = lowStart + Math.ceil((lowEnd - lowStart) * 0.55);
    const low = 0.61 * rms(spectrum, lowStart, subEnd) + 0.39 * rms(spectrum, lowStart, lowEnd);
    const mids = rms(spectrum, lowEnd, midEnd);
    const highs = rms(spectrum, midEnd, spectrum.length);
    // Pane's loopback FFT commonly delivers bass around 0.004–0.015.
    // The former 0.014 default floor rejected most real music entirely.
    const floor = 0.0015 - sensitivity * 0.001;
    const threshold = Math.max(floor, average * (1.30 - sensitivity * 0.14) + floor * 0.18);
    const release = Math.max(floor * 0.82, peak * 0.80);
    if (low < release) armed = true;

    let kick = 0;
    const rise = low - previous;
    if (armed && now - lastKick >= 190 && low >= threshold && rise >= Math.max(floor * 0.25, low * 0.045)) {
      const contrast = (low - average) / (average + floor);
      const loudness = Math.sqrt(low / Math.max(floor * 5, average * 2));
      kick = Math.max(0.36, Math.min(1, loudness * 0.56 + Math.min(2, contrast) * 0.22));
      armed = false;
      peak = low;
      lastKick = now;
    }
    if (!armed) peak = Math.max(peak, low);
    previous = low;
    const baselineTime = low < average * 0.4 ? 200 : 525;
    average += (low - average) * (1 - Math.exp(-dt / baselineTime));
    return { kick, low, mids, highs };
  }

  return { reset, sample };
}
