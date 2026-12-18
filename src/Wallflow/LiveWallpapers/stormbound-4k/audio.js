/* City Room audio envelope. No timers, network requests, or microphone access. */
(function (root) {
  'use strict';
  const clamp = (v, lo = 0, hi = 1) => Math.max(lo, Math.min(hi, v));
  class RoomAudio {
    constructor() { this.reset(); }
    reset() {
      this.raw = this.energy = this.average = this.kick = this.level = 0;
      this.lastInput = -Infinity; this.lastBeat = -Infinity;
      this.previous = 0; this.lastStep = null;
    }
    ingest(values, now, options) {
      if ((!Array.isArray(values) && !ArrayBuffer.isView(values)) || values.length < 2) return false;
      const end = Math.min(values.length, [4, 10, 19][options.bassRange] || 10);
      let sum = 0, weight = 0;
      for (let i = 1; i < end; i++) {
        const n = Number(values[i]);
        const v = Number.isFinite(n) ? clamp(n, 0, 4) : 0;
        const w = 1 - i / (end * 1.5);
        sum += v * v * w; weight += w;
      }
      const rms = Math.sqrt(sum / Math.max(1, weight));
      const gate = options.noiseGate / 1000;
      this.raw = clamp(Math.max(0, rms - gate) * Math.pow(10, (options.bassSensitivity - 40) / 45));
      const interval = Number.isFinite(this.lastInput) ? clamp((now - this.lastInput) / 1000, 0.001, 0.15) : .032;
      this.average += (this.raw - this.average) * (1 - Math.exp(-interval / .7));
      const rise = this.raw - this.previous;
      if (this.raw > .09 && rise > .025 && this.raw > this.average * 1.12 && now - this.lastBeat > 145) {
        this.kick = Math.max(this.kick, clamp(rise * 2.8)); this.lastBeat = now;
      }
      this.previous = this.raw; this.lastInput = now;
      return true;
    }
    step(now, options, demo = false) {
      const dt = this.lastStep === null ? 1 / 60 : clamp((now - this.lastStep) / 1000, 0, .1);
      this.lastStep = now;
      let target = now - this.lastInput < 350 && options.audioReact ? this.raw : 0;
      if (demo) {
        const phase = ((now / 1000) * 1.5) % 1;
        target = .92 * Math.exp(-phase * 7);
      }
      const smooth = options.audioSmoothing / 100;
      const tau = target > this.energy ? .012 + smooth * .14 : .065 + smooth * .65;
      this.energy += (target - this.energy) * (1 - Math.exp(-dt / tau));
      this.kick *= Math.exp(-dt / (.06 + smooth * .15));
      const accent = options.audioReact || demo ? this.kick * options.kickAccent / 100 : 0;
      this.level = clamp((this.energy + accent * .55) * options.musicInfluence / 100, 0, 1.4);
      return this.level;
    }
  }
  root.RoomAudio = RoomAudio;
  if (typeof module !== 'undefined') module.exports = { RoomAudio, clamp };
})(typeof window !== 'undefined' ? window : globalThis);
