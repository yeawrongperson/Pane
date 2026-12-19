# City Room - Neon Heights v2

Legacy scene source. The current Pane gallery uses [Neon Heights 4K](../neon-heights-4k/README.md). Existing Setups using this older built-in entry migrate to the 4K scene. The instructions below describe the older standalone Lively package.

A regular apartment partway up a huge residential tower. Four ordinary windows glow over a dense cyan-and-magenta city. Curtains, plants and a lamp give only a glimpse of the home inside.

## Install

1. Drag **CityRoom-NeonHeights-v2-Lively.zip** into Lively Wallpaper.
2. Choose **City Room - Neon Heights v2** for your monitor.
3. Right-click its tile, open **Customize**, and click **Test lighting for 8 seconds**.
4. Play music with **React to system audio** enabled.

Use the ZIP so Lively reads the included audio and pause arguments. The wallpaper runs offline without microphone permission, accounts, API keys or package installation. Import it as the new v2 tile; the old imported wallpaper does not update automatically when a downloaded ZIP changes.

## What changed

- Replaced the old brick building with a high-rise residential tower and neon cyberpunk skyline.
- Four separate, normal apartment windows replace the large open room. Only those windows and a little nearby light spill respond to bass by default.
- Added controls for city neon glow and colored atmospheric haze. Optional city audio response is off by default.
- Replaced the old particle-style rain with a foreground water simulation: beads of different sizes, uneven runners, brief pauses, merging droplets, thin trails, and view distortion.
- Kept a separate layer of distant rainfall, with varied positions, lengths, speeds, opacity and wind.
- Retained the original audio, palette, framing and performance controls.

## Rain controls

| Control | Default | Effect |
| --- | --- | --- |
| Glass droplets | 64 | Number of beads and runners on the viewing window |
| Droplet size | 66 | Size of the water lenses and rivulets |
| Water distortion | 52 | Strength of the optical refraction through drops |
| Background softness | 14 | Softness behind the wet glass; zero keeps it sharp |
| Water trail persistence | 48 | How long runners leave trails |
| Background rainfall | 32 | Rain falling through the city, independent of the glass |
| Rain speed | 40 | Speed of both rain layers; zero freezes them |
| Background rain wind | 22 | Slant of the distant rain, with small changing gusts |

For a stronger wet-window look, try glass droplets 80, droplet size 80, water distortion 65, and background rainfall 20. If the glass is distracting, reduce its amount or distortion. Reduced motion freezes rain and mist and softens the audio response.

## Audio and lighting

Defaults: bass sensitivity 60, music influence 80, response smoothing 28, noise gate 18, kick accent 30. Start with **Bass / kick**. Lower smoothing for sharper light pulses; raise it for slower fades. If the windows stay bright continuously, reduce sensitivity. Raise the noise gate to ignore faint background sounds.

The apartment returns to its idle brightness when music stops, including when audio callbacks stop arriving. Continuous demo beats and color cycling are off by default. The test button generates eight seconds of synthetic beats.

Use the light palette, two custom colors, color influence, light intensity, window glow and light-spill controls to tune the apartment. City brightness, neon glow and neon haze are independent controls. The city stays steady unless **Let the city neon also respond to bass** is enabled.

If test lighting works but music does not, check Lively's **Settings > Audio > Visualizer Audio Source** (wording may vary). Choose the device actually playing music, such as **Speakers (High Definition Audio Device)**. This wallpaper receives audio from Lively and cannot select the Windows capture device itself.

## Performance

Default: 30 FPS and Balanced effect resolution. 24 FPS and Low resolution are also available. Native resolution and 60 FPS cost more GPU time. Set Lively to pause wallpapers when a fullscreen game is running. The included pause callback stops animation scheduling and clears stale audio.

The GPU shader was compiled and rendered offscreen through ANGLE on the RTX 3060. This is a functional rendering check, not a sustained performance benchmark. Lively installation, device selection and live capture still need to be checked after import.

## Optional browser preview

Extract the ZIP. In that folder, run a local static server such as `python -m http.server 8765`. Open `http://localhost:8765/preview.html`. The preview has a control panel; the installed wallpaper shows only the scene. A normal browser does not receive Lively audio: use the test button or demo mode. Browser preview settings are temporary; Lively stores its own settings.

## Source

- `index.html`, `style.css`: wallpaper and optional preview panel.
- `audio.js`: bass envelope, noise gate, smoothing, kick detection and stale-audio handling.
- `rain.js`: seeded droplet simulation, collisions, trails and water-height texture.
- `engine.js`: Lively callbacks, texture uploads, scene framing and rendering.
- `scene.frag`: editable GLSL shader for lighting, neon, distant rain and wet-glass optics.
- `shader.js`: the same shader embedded for offline loading without an extra network request.
- `LivelyProperties.json`, `properties.js`: matching native and browser control definitions.
- `LivelyInfo.json`: metadata and `--audio --pause-event true`.
- `scene.jpg`, `thumbnail.jpg`: original generated artwork. The background is 1672 x 941 and scales to fill the monitor; it is a still architectural image with animated effects, not a modeled 3D city.

All custom source is included for you to use and modify. There are no third-party JavaScript libraries, CDNs, online assets or outgoing data requests. Lively Rain informed the desired wet-glass behavior; this package uses its own rain simulation and shader.

## Validation

Checked JavaScript syntax, JSON and script consistency, required assets, flat ZIP import layout and ZIP integrity. Audio tests cover bass isolation, sensitivity, silence, stale data, disabled audio and malformed values. Integration checks cover host callbacks, pause/resume, resolution, framing, and 24/30 FPS scheduling. Rain checks cover varied sizes and speeds, trails, merges, bounded population, freeze and reduced motion.

The exact GLSL shader was compiled and rendered on the GPU. Pixel comparisons checked that bass changes the four windows, the city remains steady with city audio response off, and glass distortion changes the view independently of distant rain. The offscreen height-map fixture reproduces the simulated drop positions; it does not exercise a browser's Canvas2D implementation or Lively capture.
