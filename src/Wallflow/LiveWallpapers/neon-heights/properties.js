window.CITY_PROPERTIES = {
  "audioSection": {
    "type": "label",
    "value": "Music and bass"
  },
  "audioReact": {
    "type": "checkbox",
    "text": "React to system audio",
    "value": true
  },
  "bassSensitivity": {
    "type": "slider",
    "text": "Bass sensitivity",
    "value": 60,
    "min": 0,
    "max": 100,
    "step": 1,
    "help": "Raise this for quiet music. Lower it if the room stays bright between beats."
  },
  "musicInfluence": {
    "type": "slider",
    "text": "Music influence",
    "value": 80,
    "min": 0,
    "max": 100,
    "step": 1,
    "help": "How much the room changes with the music. Zero keeps the room at its idle brightness."
  },
  "audioSmoothing": {
    "type": "slider",
    "text": "Response smoothing",
    "value": 28,
    "min": 0,
    "max": 100,
    "step": 1,
    "help": "Low: fast, distinct pulses. High: softer, longer fades."
  },
  "noiseGate": {
    "type": "slider",
    "text": "Noise gate",
    "value": 18,
    "min": 0,
    "max": 120,
    "step": 1,
    "help": "Rejects low background audio. Values are thousandths of the incoming level."
  },
  "bassRange": {
    "type": "dropdown",
    "text": "Frequency range",
    "value": 1,
    "items": [
      "Deep sub bass",
      "Bass / kick",
      "Bass and low mids"
    ]
  },
  "kickAccent": {
    "type": "slider",
    "text": "Kick accent",
    "value": 30,
    "min": 0,
    "max": 100,
    "step": 1,
    "help": "Extra light on sudden bass hits. Zero uses only the smooth audio level."
  },
  "roomSection": {
    "type": "label",
    "value": "Room lighting"
  },
  "idleBrightness": {
    "type": "slider",
    "text": "Idle apartment brightness",
    "value": 46,
    "min": 0,
    "max": 100,
    "step": 1,
    "help": "The apartment stays at this brightness when the music stops."
  },
  "lightIntensity": {
    "type": "slider",
    "text": "Light intensity",
    "value": 75,
    "min": 0,
    "max": 100,
    "step": 1,
    "help": "Maximum strength of the lighting effect."
  },
  "palette": {
    "type": "dropdown",
    "text": "Light palette",
    "value": 1,
    "items": [
      "Amber / candlelight",
      "Dusty rose",
      "Ice blue",
      "Violet / cyan",
      "Custom colors"
    ]
  },
  "customLight": {
    "type": "color",
    "text": "Custom main light",
    "value": "#ad7cff"
  },
  "customAccent": {
    "type": "color",
    "text": "Custom accent light",
    "value": "#43d7f3"
  },
  "colorMix": {
    "type": "slider",
    "text": "Color influence",
    "value": 65,
    "min": 0,
    "max": 100,
    "step": 1,
    "help": "How strongly the selected colors replace the original warm light."
  },
  "bloom": {
    "type": "slider",
    "text": "Glow around the windows",
    "value": 34,
    "min": 0,
    "max": 100,
    "step": 1
  },
  "reflections": {
    "type": "slider",
    "text": "Light spilling below the windows",
    "value": 65,
    "min": 0,
    "max": 100,
    "step": 1
  },
  "colorCycle": {
    "type": "checkbox",
    "text": "Slowly cycle the light colors",
    "value": false
  },
  "cycleSpeed": {
    "type": "slider",
    "text": "Color cycle speed",
    "value": 20,
    "min": 0,
    "max": 100,
    "step": 1
  },
  "atmosphereSection": {
    "type": "label",
    "value": "City and atmosphere"
  },
  "cityBrightness": {
    "type": "slider",
    "text": "City brightness",
    "value": 88,
    "min": 20,
    "max": 150,
    "step": 1
  },
  "neonGlow": {
    "type": "slider",
    "text": "City neon glow",
    "value": 65,
    "min": 0,
    "max": 150,
    "step": 1,
    "help": "Enhances the cyan and magenta lights in the distant city."
  },
  "neonHaze": {
    "type": "slider",
    "text": "Neon light in the haze",
    "value": 40,
    "min": 0,
    "max": 100,
    "step": 1,
    "help": "Soft colored atmospheric glow between the skyscrapers."
  },
  "neonPulse": {
    "type": "checkbox",
    "text": "Let the city neon also respond to bass",
    "value": false
  },
  "rainAmount": {
    "type": "slider",
    "text": "Background rainfall",
    "value": 32,
    "min": 0,
    "max": 100,
    "step": 1,
    "help": "Rain falling through the city, separate from the droplets on the viewing glass."
  },
  "rainSpeed": {
    "type": "slider",
    "text": "Rain speed",
    "value": 40,
    "min": 0,
    "max": 100,
    "step": 1,
    "help": "Zero freezes the rain. Higher values make the rain fall faster."
  },
  "rainWind": {
    "type": "slider",
    "text": "Background rain wind",
    "value": 22,
    "min": -75,
    "max": 75,
    "step": 1,
    "help": "Direction and slant of the distant rain. Gusts add slight variation."
  },
  "mist": {
    "type": "slider",
    "text": "Moving city mist",
    "value": 15,
    "min": 0,
    "max": 100,
    "step": 1
  },
  "vignette": {
    "type": "slider",
    "text": "Darken the edges",
    "value": 38,
    "min": 0,
    "max": 100,
    "step": 1
  },
  "glassSection": {
    "type": "label",
    "value": "Rain on the viewing glass"
  },
  "glassAmount": {
    "type": "slider",
    "text": "Glass droplets",
    "value": 64,
    "min": 0,
    "max": 100,
    "step": 1,
    "help": "Water beading and running down the foreground glass. Independent from background rainfall."
  },
  "dropSize": {
    "type": "slider",
    "text": "Droplet size",
    "value": 66,
    "min": 0,
    "max": 100,
    "step": 1,
    "help": "Larger drops form broader lenses and rivulets."
  },
  "glassRefraction": {
    "type": "slider",
    "text": "Water distortion",
    "value": 52,
    "min": 0,
    "max": 100,
    "step": 1,
    "help": "How strongly droplets bend the city and room behind the glass."
  },
  "glassBlur": {
    "type": "slider",
    "text": "Background softness",
    "value": 14,
    "min": 0,
    "max": 100,
    "step": 1,
    "help": "Slightly softens the view behind wet glass. Zero keeps the city sharp."
  },
  "trailPersistence": {
    "type": "slider",
    "text": "Water trail persistence",
    "value": 48,
    "min": 0,
    "max": 100,
    "step": 1,
    "help": "How long the thin trails behind running drops stay on the glass."
  },
  "framingSection": {
    "type": "label",
    "value": "Framing"
  },
  "zoom": {
    "type": "slider",
    "text": "Camera zoom",
    "value": 0,
    "min": 0,
    "max": 35,
    "step": 1
  },
  "cameraFocus": {
    "type": "slider",
    "text": "Horizontal framing",
    "value": 66,
    "min": 0,
    "max": 100,
    "step": 1,
    "help": "Chooses which part of the scene stays visible on narrow monitors or when zoomed in."
  },
  "mouseParallax": {
    "type": "checkbox",
    "text": "Subtle mouse parallax",
    "value": false
  },
  "performanceSection": {
    "type": "label",
    "value": "Performance"
  },
  "frameRate": {
    "type": "dropdown",
    "text": "Frame rate cap",
    "value": 1,
    "items": [
      "24 FPS",
      "30 FPS",
      "60 FPS"
    ]
  },
  "quality": {
    "type": "dropdown",
    "text": "Effect resolution",
    "value": 1,
    "items": [
      "Low / 960 px",
      "Balanced / 1600 px",
      "Native"
    ]
  },
  "reducedMotion": {
    "type": "checkbox",
    "text": "Reduced motion",
    "value": false
  },
  "testSection": {
    "type": "label",
    "value": "Preview and diagnostics"
  },
  "testLighting": {
    "type": "button",
    "text": "Test lighting for 8 seconds",
    "value": "Test"
  },
  "demoMode": {
    "type": "checkbox",
    "text": "Continuous demo beats (no music needed)",
    "value": false
  }
};
