window.CITY_PROPERTIES = {
  "audioSection": {
    "type": "label",
    "value": "Music and bass"
  },
  "audioReact": {
    "type": "checkbox",
    "text": "React to system audio",
    "value": true,
    "help": "Lets music and other sounds playing on your PC drive the shelter lights. Off keeps the shelter at its idle brightness. It does not change your speaker volume."
  },
  "bassSensitivity": {
    "type": "slider",
    "text": "Bass sensitivity",
    "value": 70,
    "min": 0,
    "max": 100,
    "step": 1,
    "help": "How easily the wallpaper reacts to bass. Raise it for quiet music; lower it if the shelter lights stay bright between beats. It changes the visual response, not the sound."
  },
  "musicInfluence": {
    "type": "slider",
    "text": "Music influence",
    "value": 80,
    "min": 0,
    "max": 100,
    "step": 1,
    "help": "How much the lights change with the music overall. Higher means bigger changes. Zero keeps the shelter at its idle brightness, including during the lighting test."
  },
  "audioSmoothing": {
    "type": "slider",
    "text": "Response smoothing",
    "value": 65,
    "min": 0,
    "max": 100,
    "step": 1,
    "help": "How quickly the lights brighten and fade. Lower follows beats sharply. Higher gives a softer rise and a longer fade; very high values can blend nearby beats together."
  },
  "noiseGate": {
    "type": "slider",
    "text": "Noise gate",
    "value": 6,
    "min": 0,
    "max": 120,
    "step": 1,
    "help": "Ignores bass below a minimum level, so faint background sounds do not keep the shelter lights glowing. Higher ignores more quiet bass; too high can miss soft beats. Lower picks up quieter sounds. It does not mute your audio."
  },
  "bassRange": {
    "type": "dropdown",
    "text": "Frequency range",
    "value": 1,
    "items": [
      "Deep sub bass",
      "Bass / kick",
      "Bass and low mids"
    ],
    "help": "Which low sounds drive the lights. Deep sub bass follows low rumble; Bass / kick follows more low-end thumps; Bass and low mids includes a wider range, which can react more often."
  },
  "kickAccent": {
    "type": "slider",
    "text": "Kick accent",
    "value": 0,
    "min": 0,
    "max": 100,
    "step": 1,
    "help": "An optional additional brightness boost when bass rises suddenly. Zero uses only the smooth bass response. This changes the visual effect, not the sound. The default is zero for a relaxed atmosphere."
  },
  "roomSection": {
    "type": "label",
    "value": "Shelter and wet platform"
  },
  "idleBrightness": {
    "type": "slider",
    "text": "Idle shelter brightness",
    "value": 50,
    "min": 0,
    "max": 100,
    "step": 1,
    "help": "How bright the shelter glass panels stay when no music is playing. Lower makes the shelter darker between beats; higher keeps more light on all the time."
  },
  "lightIntensity": {
    "type": "slider",
    "text": "Light intensity",
    "value": 70,
    "min": 0,
    "max": 100,
    "step": 1,
    "help": "Strength of the lighting effect. Higher gives stronger bass-driven brightness and glow; lower makes the changes more subtle. Idle shelter brightness sets the resting light separately."
  },
  "palette": {
    "type": "dropdown",
    "text": "Light palette",
    "value": 0,
    "items": [
      "Amber / candlelight",
      "Dusty rose",
      "Ice blue",
      "Violet / cyan",
      "Custom colors"
    ],
    "help": "Chooses the shelter's light colors. Select Custom colors to use the two color pickers below. This does not replace the city skyline's own neon colors."
  },
  "customLight": {
    "type": "color",
    "text": "Custom main light",
    "value": "#ad7cff",
    "help": "Main shelter light color when Light palette is set to Custom colors. Choose that palette first, then pick a color here."
  },
  "customAccent": {
    "type": "color",
    "text": "Custom accent light",
    "value": "#43d7f3",
    "help": "Second shelter light color when Light palette is set to Custom colors. It blends in more toward the right-hand shelter panels. Choose Custom colors in Light palette to use it."
  },
  "colorMix": {
    "type": "slider",
    "text": "Color influence",
    "value": 45,
    "min": 0,
    "max": 100,
    "step": 1,
    "help": "How strongly the chosen palette recolors the shelter. Lower preserves more of the artwork's original lighting; higher pushes the shelter lights toward your selected colors."
  },
  "bloom": {
    "type": "slider",
    "text": "Glow around the shelter",
    "value": 38,
    "min": 0,
    "max": 100,
    "step": 1,
    "help": "A soft glow around the shelter, strongest when its lighting responds to bass. Higher strengthens this halo. Shelter brightness is controlled separately."
  },
  "reflections": {
    "type": "slider",
    "text": "Music in the puddle reflections",
    "value": 65,
    "min": 0,
    "max": 100,
    "step": 1,
    "help": "How much the shelter light changes its existing warm reflections in the wet platform when music plays. Wet platform reflections must be above zero. Higher makes the response stronger."
  },
  "wetReflections": {
    "type": "slider",
    "text": "Wet platform reflections",
    "value": 70,
    "min": 0,
    "max": 100,
    "step": 1,
    "help": "Strength of added wet-platform reflection lighting below the shelter and beside the magenta safety strip. Zero removes these added reflection changes while retaining the artwork."
  },
  "puddleMotion": {
    "type": "slider",
    "text": "Slow puddle shimmer",
    "value": 32,
    "min": 0,
    "max": 100,
    "step": 1,
    "help": "A slow, subtle shimmer in existing warm puddle highlights. Higher makes the surface feel more active. Zero keeps those reflections still. Reduced motion also disables this shimmer."
  },
  "colorCycle": {
    "type": "checkbox",
    "text": "Slowly cycle the light colors",
    "value": false,
    "help": "Slowly changes the shelter's light colors automatically. It overrides the selected palette while enabled. Turn it off to keep your chosen palette or custom colors steady."
  },
  "cycleSpeed": {
    "type": "slider",
    "text": "Color cycle speed",
    "value": 20,
    "min": 0,
    "max": 100,
    "step": 1,
    "help": "How quickly the shelter colors change when Slowly cycle the light colors is enabled. Lower changes them slowly; higher changes them faster. It has no effect when color cycling is off."
  },
  "atmosphereSection": {
    "type": "label",
    "value": "City and atmosphere"
  },
  "cityBrightness": {
    "type": "slider",
    "text": "City brightness",
    "value": 80,
    "min": 20,
    "max": 150,
    "step": 1,
    "help": "Brightness of the skyline and station exterior. Higher reveals more scene detail. Shelter lighting is controlled separately."
  },
  "neonSection": {
    "type": "label",
    "value": "Living city lights"
  },
  "cityAnimation": {
    "type": "checkbox",
    "text": "Animate the city neon",
    "value": true,
    "help": "Smooth, slow breathing and traveling glow on the city neon, even without music. All motion uses continuous fades. Turn it off to keep the ambient city lights steady. The separate city bass-response switch remains available."
  },
  "neonBreathing": {
    "type": "slider",
    "text": "Gentle neon breathing",
    "value": 25,
    "min": 0,
    "max": 100,
    "step": 1,
    "help": "Very gentle changes in neon brightness. Higher makes the slow breathing more noticeable; zero keeps it steady. The lights stay lit throughout the cycle. Animate the city neon must be enabled."
  },
  "neonSpeed": {
    "type": "slider",
    "text": "Neon breathing speed",
    "value": 25,
    "min": 0,
    "max": 100,
    "step": 1,
    "help": "Speed of the gentle neon breathing. Lower takes about 48 seconds per cycle; higher takes about 18 seconds. Both ends stay slow and smooth. Traveling glow has a separate speed control."
  },
  "roofChase": {
    "type": "checkbox",
    "text": "Soft chase along the platform edge",
    "value": true,
    "help": "A smooth highlight and soft tail travel along the magenta platform safety strip. The base light stays lit. Animate the city neon must be enabled. No abrupt flashes or flickering."
  },
  "stripChase": {
    "type": "checkbox",
    "text": "Soft chase along canopy and city lights",
    "value": true,
    "help": "A smooth highlight travels along the shelter canopy trim and selected distant tower lights. The lights remain lit throughout. Animate the city neon must be enabled."
  },
  "chaseStrength": {
    "type": "slider",
    "text": "Traveling glow strength",
    "value": 75,
    "min": 0,
    "max": 100,
    "step": 1,
    "help": "Contrast of the moving neon highlight against the lit part of the strip behind it. Higher makes the head and soft trail easier to follow. Zero restores steady neon on the selected paths. The fades remain smooth."
  },
  "chaseSpeed": {
    "type": "slider",
    "text": "Traveling glow speed",
    "value": 28,
    "min": 0,
    "max": 100,
    "step": 1,
    "help": "Speed of the continuous traveling light. Lower takes about 28 seconds per cycle; higher takes about 8 seconds. This scene defaults to a relaxed cycle of about 22 seconds."
  },
  "stripDirection": {
    "type": "dropdown",
    "text": "City tower glow direction",
    "value": 2,
    "items": [
      "Downward",
      "Upward",
      "Up and down"
    ],
    "help": "Moves the highlight down the tower, up the tower, or smoothly down and back up. Up and down eases to a stop at each end before reversing direction."
  },
  "neonGlow": {
    "type": "slider",
    "text": "City neon glow",
    "value": 55,
    "min": 0,
    "max": 150,
    "step": 1,
    "help": "Extra brightness and soft glow from the cyan and magenta city lights. Higher makes the skyline more luminous. Zero removes the added glow; the artwork's neon and any enabled neon animation remain."
  },
  "neonHaze": {
    "type": "slider",
    "text": "Neon light in the haze",
    "value": 20,
    "min": 0,
    "max": 100,
    "step": 1,
    "help": "Soft cyan and magenta light in the distant atmosphere. Fog also catches a broad glow from the actual skyline lights, while consistently softening both neon cores and building details. Higher adds more ambient colored haze."
  },
  "neonPulse": {
    "type": "checkbox",
    "text": "Let the city neon also respond to bass",
    "value": false,
    "help": "Lets music gently influence the city's added glow through a separately smoothed response. Off leaves the ambient breathing and traveling glow unchanged. It is independent of the shelter panels' bass response."
  },
  "weatherSection": {
    "type": "label",
    "value": "Distant rainfall"
  },
  "rainAmount": {
    "type": "slider",
    "text": "Background rainfall",
    "value": 100,
    "min": 0,
    "max": 100,
    "step": 1,
    "help": "Rain falling in the city behind the viewing glass. Higher makes it more visible; zero removes this background rain. Glass droplets are controlled separately."
  },
  "rainSpeed": {
    "type": "slider",
    "text": "Rain speed",
    "value": 70,
    "min": 0,
    "max": 100,
    "step": 1,
    "help": "How fast both the distant rain and foreground droplets move. Higher is faster. Zero freezes them in place rather than removing them."
  },
  "rainWind": {
    "type": "slider",
    "text": "Background rain wind",
    "value": 35,
    "min": -75,
    "max": 75,
    "step": 1,
    "help": "Slant of the distant rainfall. Negative and positive values push it in opposite directions; values farther from zero give more slant. Small changing gusts add variation. Glass droplets still run downward."
  },
  "mistSection": {
    "type": "label",
    "value": "Drifting city mist"
  },
  "mist": {
    "type": "slider",
    "text": "Mist amount",
    "value": 62,
    "min": 0,
    "max": 100,
    "step": 1,
    "help": "Density of fog banks drifting between distant city towers. The station and platform remain clear. Higher softens more of the skyline; zero removes moving fog."
  },
  "mistSpeed": {
    "type": "slider",
    "text": "Mist drift speed",
    "value": 45,
    "min": 0,
    "max": 100,
    "step": 1,
    "help": "How quickly the fog banks travel through the city. Higher moves the wisps faster; zero freezes their current positions and shapes. It does not change rain speed or neon chase speed."
  },
  "mistDirection": {
    "type": "dropdown",
    "text": "Mist direction",
    "value": 0,
    "items": [
      "Across to the right",
      "Across to the left",
      "Rising through the city"
    ],
    "help": "Chooses whether mist drifts to the right, to the left, or slowly rises through the city. It changes the movement of the mist rather than moving the buildings or camera."
  },
  "mistHeight": {
    "type": "slider",
    "text": "How high the mist reaches",
    "value": 78,
    "min": 0,
    "max": 100,
    "step": 1,
    "help": "How far up the city the mist can reach. Lower keeps it near the bottom of the skyline; higher lets it spread farther upward. Mist amount controls its thickness separately."
  },
  "mistBillow": {
    "type": "slider",
    "text": "Mist billowing and fading",
    "value": 70,
    "min": 0,
    "max": 100,
    "step": 1,
    "help": "How much the fog separates into changing wisps, thick patches and clearer gaps. Higher gives more visible billowing. Lower makes a smoother, more uniform fog bank."
  },
  "fogDepth": {
    "type": "slider",
    "text": "Fog depth toward the railing",
    "value": 90,
    "min": 0,
    "max": 100,
    "step": 1,
    "help": "Gently reduces fog toward the foreground railing, creating depth without cutting clear columns through the skyline. Higher strengthens this gradual fade. The station and platform remain in front of the fog."
  },
  "glassSection": {
    "type": "label",
    "value": "Rain on the viewing glass"
  },
  "glassAmount": {
    "type": "slider",
    "text": "Glass droplets",
    "value": 72,
    "min": 0,
    "max": 100,
    "step": 1,
    "help": "How much water beads and runs down the foreground viewing window. Higher adds more droplets; zero removes them. It is independent of Background rainfall."
  },
  "dropSize": {
    "type": "slider",
    "text": "Droplet size",
    "value": 13,
    "min": 0,
    "max": 100,
    "step": 1,
    "help": "Size of the droplets on the viewing glass. Higher makes larger water lenses and broader runners; lower makes smaller beads. Changing it resets the current droplet pattern."
  },
  "glassRefraction": {
    "type": "slider",
    "text": "Water distortion",
    "value": 4,
    "min": 0,
    "max": 100,
    "step": 1,
    "help": "How strongly droplets bend and distort the city behind them. Higher creates a stronger wet-glass lens effect; zero removes the optical distortion and added water-edge highlights."
  },
  "glassBlur": {
    "type": "slider",
    "text": "Background softness",
    "value": 0,
    "min": 0,
    "max": 100,
    "step": 1,
    "help": "Softens the background behind wet glass. Higher gives a more out-of-focus view; zero keeps it sharp apart from droplet distortion. Droplets remain slightly clearer than the area around them."
  },
  "trailPersistence": {
    "type": "slider",
    "text": "Water trail persistence",
    "value": 3,
    "min": 0,
    "max": 100,
    "step": 1,
    "help": "How long thin water trails stay after droplets run down the glass. Higher keeps trails visible longer; lower makes them fade sooner. It does not change the droplets' falling speed."
  },
  "framingSection": {
    "type": "label",
    "value": "Framing"
  },
  "vignette": {
    "type": "slider",
    "text": "Darken the edges",
    "value": 32,
    "min": 0,
    "max": 100,
    "step": 1,
    "help": "Darkens the edges of the screen to draw attention toward the scene. Higher makes the edges darker; zero removes this edge shading."
  },
  "zoom": {
    "type": "slider",
    "text": "Camera zoom",
    "value": 0,
    "min": 0,
    "max": 35,
    "step": 1,
    "help": "Moves the view closer by cropping the edges of the artwork. Higher zooms in; zero shows the widest view that fills your monitor. Use Horizontal framing to choose which area stays visible."
  },
  "cameraFocus": {
    "type": "slider",
    "text": "Horizontal framing",
    "value": 70,
    "min": 0,
    "max": 100,
    "step": 1,
    "help": "Which part of the picture stays visible when the scene is cropped. Lower favors the left; higher favors the shelter on the right. It is most noticeable when zoomed in or using a narrow monitor."
  },
  "mouseParallax": {
    "type": "checkbox",
    "text": "Subtle mouse parallax",
    "value": false,
    "help": "Adds a very small camera shift as you move the mouse, giving the view a little depth. Off keeps the camera still. Reduced motion also disables it."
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
    ],
    "help": "Maximum number of animation frames each second. 24 or 30 FPS uses less rendering work; 60 FPS can look smoother but needs more GPU time. This does not change your monitor's refresh rate."
  },
  "quality": {
    "type": "dropdown",
    "text": "Effect resolution",
    "value": 2,
    "items": [
      "Low / 960 px",
      "Balanced / 1600 px",
      "Native"
    ],
    "help": "Resolution used to draw the animated effects. Low or Balanced reduces GPU work; Native uses your display's pixel resolution. Higher settings may look sharper but cost more performance."
  },
  "reducedMotion": {
    "type": "checkbox",
    "text": "Reduced motion",
    "value": false,
    "help": "Freezes rain and fog, disables neon chases, breathing, puddle shimmer, mouse parallax and color cycling, and softens audio-driven shelter lighting."
  },
  "testSection": {
    "type": "label",
    "value": "Preview and diagnostics"
  },
  "testLighting": {
    "type": "button",
    "text": "Test lighting for 8 seconds",
    "value": "Test",
    "help": "Plays eight seconds of simulated visual beats so you can check the lights without music. It makes no sound and stops automatically. Music influence must be above zero to see it."
  },
  "testBackground": {
    "type": "button",
    "text": "Preview background movement for 12 seconds",
    "value": "Preview",
    "help": "Shows the background movement for 12 seconds using temporarily stronger glow and fog, with a little extra motion. Your saved settings are restored automatically. Reduced motion must be off."
  },
  "demoMode": {
    "type": "checkbox",
    "text": "Continuous demo beats (no music needed)",
    "value": false,
    "help": "Continuously generates simulated visual beats without needing music. It makes no sound. Turn it off when you want the lights to follow your real audio instead."
  }
};
