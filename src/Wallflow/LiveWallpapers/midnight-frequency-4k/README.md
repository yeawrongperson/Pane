# Midnight Frequency v1.1 - Native 4K

A small record shop beside a quiet canal after midnight. Warm window light, a circular pink record sign, long water reflections and a deep blue city form a companion to Neon Heights and Last Train Home. All ambient lights move smoothly; there is no random flickering.

## Install

Drag **MidnightFrequency-v1.1-4K-Lively.zip** into Lively Wallpaper, select **Midnight Frequency v1.1 - 4K**, and open **Customize**. All assets are bundled for offline playback.

## Music response

Bass raises the shop's light and its existing warm pavement reflections. Two additional controls set **Music in the record sign** and **Music in canal reflections** independently. Water audio changes light, not ripple speed. The skyline can optionally follow audio through a separate, slower response; that option is off by default.

Music influence defaults to **80**, response smoothing to **65**, noise gate to **6**, and kick accent to **0**. The shop stays lit in silence; automatic demo beats are off. Palettes and custom colors affect the shop and warm pavement reflections, while the city's own colors remain.

**Noise gate** rejects quiet bass below a threshold; too high can miss softer beats. **Kick accent** is an optional extra brightness boost on sudden bass rises. Both change visuals, not your audio. The default kick accent is zero to retain the relaxed mood.

Use **Test lighting for 8 seconds** to generate synthetic visual beats without sound. If the test works but music does not, choose the active playback device in Lively's Audio / Visualizer Audio Source settings. This wallpaper receives audio through Lively and cannot select Windows capture devices itself.

## Ambient movement

- A highlight and soft tail travel around the circular record sign. Clockwise, counterclockwise and smoothly reversing directions are available.
- Continuous chases follow the shop canopy, right facade strip and selected distant towers.
- Small ripples bend only canal reflections. The quay edges, shop and skyline remain still.
- A separate subtle shimmer moves through existing warm pavement highlights.
- Mist drifts through the skyline and over the distant canal; near pavement and shop remain clear.
- Fine distant rain and small independent droplets animate on the viewing glass.

The default chase cycle is about **23 seconds**. **Animate the city neon** governs chases and breathing, while canal ripples have their own motion control. Zero canal movement stops the ripples. Zero fog speed freezes its transport and shape. Zero rain speed freezes rain and droplets. Reduced motion disables ambient movement and softens audio response.

Fog uses continuous depth fading and a smooth Gaussian emission field. There are no rectangular tower cutouts or neon-shaped holes. Dense mist softens the lights and catches diffuse color rather than leaving stamped outlines.

**Preview background movement for 12 seconds** temporarily emphasizes mist and neon, then restores the saved values. A small countdown identifies the preview. Reduced motion must be off.

## Default rain and performance

| Control | Default |
| --- | --- |
| Background rainfall | 100 |
| Rain speed | 65 |
| Rain wind | 40 |
| Glass droplets | 70 |
| Droplet size | 13 |
| Water distortion | 4 |
| Background softness | 0 |
| Trail persistence | 3 |
| Effect resolution | Native |
| Frame rate cap | 30 FPS |

Water distortion zero removes the added glass lens effect and water-edge highlights. Native resolution matches the display's rendering dimensions. Low or Balanced effect resolution reduces GPU work. Set Lively to pause during fullscreen games; the wallpaper supports native pause/resume and stops scheduling frames while paused.

## Help and optional browser preview

All adjustable controls and test buttons have plain-language hover explanations in Lively's Customize menu. In the browser preview, hover, focus or tap a question-mark button. Escape or a click outside closes the explanation.

To use the browser preview, extract the ZIP, serve the folder locally (for example `python -m http.server 8765`) and open `http://localhost:8765/preview.html`. Regular browsers do not receive Lively audio; use Test lighting. The installed wallpaper displays only the scene.

## Artwork and source

Original AI-generated artwork and custom wallpaper source by Matt / Zeigler Studios. All required artwork, JavaScript, GLSL, controls and help are included. No network requests occur during playback. This is an illustrated environment with animated lighting, water and weather, not a fully modeled 3D city or a video loop.

The new FLUX master is **5456 x 3072**, downsampled to **3840 x 2160 lossless WebP** for true UHD playback. Lighting maps are rebuilt from this artwork. Source dimensions, generation ID, model, seed and source hash are recorded in asset-info.json.

The standalone Lively ZIP can be included alongside the other wallpapers in a pack. Import each wallpaper ZIP separately. Installing this scene does not modify the other wallpapers.

## Validation

The exact shader is compiled and rendered offscreen through ANGLE on the RTX 3060. Checks cover shop audio and matching pavement reflections, record-sign response and circular chase, canopy chase, neighboring-frame continuity, phase wrapping, water movement restricted to the canal, protected quay/building edges, visible mist drift, shop/pavement fog isolation and zero-speed freezes. A fog regression check verifies source-independent fog transmission and continuous depth fading without clear vertical columns.

Engine checks cover audio callbacks, safe control bounds, native resolution, pause/resume, frame caps, animation clocks, preview restoration, new water/sign controls and reduced motion. Package checks cover matching source/controls, help, metadata, asset dimensions and ZIP integrity. These are functional checks, not a sustained performance benchmark or an end-to-end test of Lively's live audio capture.