window.CITY_PROPERTIES = {
  "audioSection": {
    "type": "label",
    "value": "Music and bass"
  },
  "audioReact": {
    "type": "checkbox",
    "text": "React to system audio",
    "value": true,
    "help": "Lets music and other sounds playing on your PC drive the shop lights. Off keeps the shop at its idle brightness. It does not change your speaker volume."
  },
  "bassSensitivity": {
    "type": "slider",
    "text": "Bass sensitivity",
    "value": 70,
    "min": 0,
    "max": 100,
    "step": 1,
    "help": "How easily the wallpaper reacts to bass. Raise it for quiet music; lower it if the shop lights stay bright between beats. It changes the visual response, not the sound."
  },
  "musicInfluence": {
    "type": "slider",
    "text": "Music influence",
    "value": 80,
    "min": 0,
    "max": 100,
    "step": 1,
    "help": "How much the lights change with the music overall. Higher means bigger changes. Zero keeps the shop at its idle brightness, including during the lighting test."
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
    "help": "Ignores bass below a minimum level, so faint background sounds do not keep the shop lights glowing. Higher ignores more quiet bass; too high can miss soft beats. Lower picks up quieter sounds. It does not mute your audio."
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
    "value": "Record shop and reflections"
  },
  "idleBrightness": {
    "type": "slider",
    "text": "Idle shop brightness",
    "value": 50,
    "min": 0,
    "max": 100,
    "step": 1,
    "help": "How bright the shop glass panels stay when no music is playing. Lower makes the shop darker between beats; higher keeps more light on all the time."
  },
  "lightIntensity": {
    "type": "slider",
    "text": "Light intensity",
    "value": 70,
    "min": 0,
    "max": 100,
    "step": 1,
    "help": "Strength of the lighting effect. Higher gives stronger bass-driven brightness and glow; lower makes the changes more subtle. Idle shop brightness sets the resting light separately."
  },
  "signAudio": {
    "type": "slider",
    "text": "Music in the record sign",
    "value": 65,
    "min": 0,
    "max": 100,
    "step": 1,
    "help": "How much bass strengthens the circular neon record sign. Zero keeps its music response off while retaining its ambient traveling glow. Uses the same smoothed audio as the shop, without random flashes."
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
    "help": "Chooses the shop's light colors. Select Custom colors to use the two color pickers below. This does not replace the city skyline's own neon colors."
  },
  "customLight": {
    "type": "color",
    "text": "Custom main light",
    "value": "#ad7cff",
    "help": "Main shop light color when Light palette is set to Custom colors. Choose that palette first, then pick a color here."
  },
  "customAccent": {
    "type": "color",
    "text": "Custom accent light",
    "value": "#43d7f3",
    "help": "Second shop light color when Light palette is set to Custom colors. It blends in more toward the right-hand shop panels. Choose Custom colors in Light palette to use it."
  },
  "colorMix": {
    "type": "slider",
    "text": "Color influence",
    "value": 45,
    "min": 0,
    "max": 100,
    "step": 1,
    "help": "How strongly the chosen palette recolors the shop. Lower preserves more of the artwork's original lighting; higher pushes the shop lights toward your selected colors."
  },
  "bloom": {
    "type": "slider",
    "text": "Glow around the shop",
    "value": 35,
    "min": 0,
    "max": 100,
    "step": 1,
    "help": "A soft glow around the shop, strongest when its lighting responds to bass. Higher strengthens this halo. Shop brightness is controlled separately."
  },
  "reflections": {
    "type": "slider",
    "text": "Music in pavement reflections",
    "value": 65,
    "min": 0,
    "max": 100,
    "step": 1,
    "help": "How much bass changes the existing warm shop reflections on the wet pavement. Wet pavement reflections must be above zero. Canal reflections have their own music control."
  },
  "wetReflections": {
    "type": "slider",
    "text": "Wet pavement reflections",
    "value": 70,
    "min": 0,
    "max": 100,
    "step": 1,
    "help": "Strength of added warm light in the existing pavement reflections below the shop. Zero keeps the artwork reflections unchanged by this added effect. Canal movement has separate controls."
  },
  "puddleMotion": {
    "type": "slider",
    "text": "Slow pavement shimmer",
    "value": 25,
    "min": 0,
    "max": 100,
    "step": 1,
    "help": "A slow subtle shimmer in the warm pavement reflections. It does not bend the buildings or move the walkway. Zero stops it. Reduced motion also disables it."
  },
  "waterMotion": {
    "type": "slider",
    "text": "Canal ripple movement",
    "value": 40,
    "min": 0,
    "max": 100,
    "step": 1,
    "help": "Slowly bends the existing canal reflections into small ripples. Higher makes them wider. It affects only the water; quay edges and buildings stay still. Zero stops the ripples. Reduced motion also disables them."
  },
  "waterAudio": {
    "type": "slider",
    "text": "Music in canal reflections",
    "value": 30,
    "min": 0,
    "max": 100,
    "step": 1,
    "help": "Gently adds the smoothed music response to existing colored reflections on the canal. Zero leaves the canal independent of audio. It changes light only, not wave speed or speaker volume."
  },
  "colorCycle": {
    "type": "checkbox",
    "text": "Slowly cycle the light colors",
    "value": false,
    "help": "Slowly changes the shop's light colors automatically. It overrides the selected palette while enabled. Turn it off to keep your chosen palette or custom colors steady."
  },
  "cycleSpeed": {
    "type": "slider",
    "text": "Color cycle speed",
    "value": 20,
    "min": 0,
    "max": 100,
    "step": 1,
    "help": "How quickly the shop colors change when Slowly cycle the light colors is enabled. Lower changes them slowly; higher changes them faster. It has no effect when color cycling is off."
  },
  "atmosphereSection": {
    "type": "label",
    "value": "City and atmosphere"
  },
  "cityBrightness": {
    "type": "slider",
    "text": "City brightness",
    "value": 85,
    "min": 20,
    "max": 150,
    "step": 1,
    "help": "Brightness of the city and exterior scene, including canal reflections. Shop lighting has its own idle brightness and music controls."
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
    "text": "Traveling glow around the record sign",
    "value": true,
    "help": "A continuous highlight and soft tail travel around the circular record sign. Its base stays lit. Animate the city neon must be enabled. There are no random flickers or abrupt flashes."
  },
  "stripChase": {
    "type": "checkbox",
    "text": "Soft chase along canopy and city lights",
    "value": true,
    "help": "A soft highlight moves along the cyan shop canopy, the far-right facade trim and two distant towers. Their base lights stay on. Animate the city neon must be enabled."
  },
  "chaseStrength": {
    "type": "slider",
    "text": "Traveling glow strength",
    "value": 72,
    "min": 0,
    "max": 100,
    "step": 1,
    "help": "Contrast of the moving neon highlight against the lit part of the strip behind it. Higher makes the head and soft trail easier to follow. Zero restores steady neon on the selected paths. The fades remain smooth."
  },
  "chaseSpeed": {
    "type": "slider",
    "text": "Traveling glow speed",
    "value": 24,
    "min": 0,
    "max": 100,
    "step": 1,
    "help": "Speed of the continuous traveling light. Lower takes about 28 seconds per cycle; higher takes about 8 seconds. This scene defaults to a relaxed cycle of about 23 seconds."
  },
  "stripDirection": {
    "type": "dropdown",
    "text": "Record glow direction",
    "value": 0,
    "items": [
      "Clockwise",
      "Counterclockwise",
      "Back and forth"
    ],
    "help": "Direction of the light traveling around the record sign. Back and forth smoothly slows and reverses. The distant vertical tower chases also follow the chosen direction."
  },
  "neonGlow": {
    "type": "slider",
    "text": "City neon glow",
    "value": 45,
    "min": 0,
    "max": 150,
    "step": 1,
    "help": "Extra brightness and soft glow from the cyan and magenta city lights. Higher makes the skyline more luminous. Zero removes the added glow; the artwork's neon and any enabled neon animation remain."
  },
  "neonHaze": {
    "type": "slider",
    "text": "Neon light in the haze",
    "value": 18,
    "min": 0,
    "max": 100,
    "step": 1,
    "help": "Soft cyan and magenta light in the distant atmosphere. Fog also catches a broad glow from the actual skyline lights, while consistently softening both neon cores and building details. Higher adds more ambient colored haze."
  },
  "neonPulse": {
    "type": "checkbox",
    "text": "Let the city neon also respond to bass",
    "value": false,
    "help": "Lets music gently influence the city's added glow through a separately smoothed response. Off leaves the ambient breathing and traveling glow unchanged. It is independent of the shop panels' bass response."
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
    "value": 65,
    "min": 0,
    "max": 100,
    "step": 1,
    "help": "How fast both the distant rain and foreground droplets move. Higher is faster. Zero freezes them in place rather than removing them."
  },
  "rainWind": {
    "type": "slider",
    "text": "Background rain wind",
    "value": 40,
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
    "value": 45,
    "min": 0,
    "max": 100,
    "step": 1,
    "help": "Amount of drifting mist between city buildings and just above the distant canal. Higher veils more of the skyline. Zero removes it. The shop and near pavement stay clear."
  },
  "mistSpeed": {
    "type": "slider",
    "text": "Mist drift speed",
    "value": 38,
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
    "value": 72,
    "min": 0,
    "max": 100,
    "step": 1,
    "help": "How far up the city the mist can reach. Lower keeps it near the bottom of the skyline; higher lets it spread farther upward. Mist amount controls its thickness separately."
  },
  "mistBillow": {
    "type": "slider",
    "text": "Mist billowing and fading",
    "value": 68,
    "min": 0,
    "max": 100,
    "step": 1,
    "help": "How much the fog separates into changing wisps, thick patches and clearer gaps. Higher gives more visible billowing. Lower makes a smoother, more uniform fog bank."
  },
  "fogDepth": {
    "type": "slider",
    "text": "Fog depth toward the canal",
    "value": 80,
    "min": 0,
    "max": 100,
    "step": 1,
    "help": "A broad gradual depth fade toward the canal foreground. Higher keeps near-water mist thinner without carving clear vertical columns through the city. The shop and quay remain outside the skyline mist."
  },
  "glassSection": {
    "type": "label",
    "value": "Rain on the viewing glass"
  },
  "glassAmount": {
    "type": "slider",
    "text": "Glass droplets",
    "value": 70,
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
    "value": 30,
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
    "value": 72,
    "min": 0,
    "max": 100,
    "step": 1,
    "help": "Which part of the picture stays visible when the scene is cropped. Lower favors the left; higher favors the shop on the right. It is most noticeable when zoomed in or using a narrow monitor."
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
    "help": "Freezes rain and mist, disables chases, breathing, canal ripples, pavement shimmer, color cycling and parallax, and softens the remaining audio response."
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
