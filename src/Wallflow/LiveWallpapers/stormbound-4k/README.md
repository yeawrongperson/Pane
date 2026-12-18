# Stormbound v1.2 - Native 4K

A small warm cabin in a rain-soaked pine forest. Amber windows, a porch lantern, dark wet timber, a winding woodland path and low drifting mist create a quieter companion to the city wallpapers. There are no neon chases, lightning flashes, fire effects or random light flickers.

## Install

Drag **Stormbound-v1.2-4K-Lively.zip** into Lively Wallpaper, select **Stormbound v1.2 - 4K**, and open **Customize**. All assets are bundled for offline playback.

## Foreground mist fix in v1.1

Removed the cabin and step cutout masks that made fog stop in straight lines at the support and porch. Low mist now passes continuously in front of the scene. **Foreground mist softness** replaces the old cabin-protection control, widening the banks and reducing their peak opacity. All numeric preset values are retained.

## Music and cabin lighting

Bass gently strengthens the two cabin windows and their warm reflections on wet porch boards, steps and puddles. **Music in the porch lantern** separately sets the lantern's response and its soft pool of light on the wall. Idle window and lantern brightness are independent. The forest does not pulse with the music.

Music influence defaults to **80**, response smoothing to **70**, noise gate to **6**, and kick accent to **0**. The cabin remains lit in silence. Automatic demo beats and automatic color cycling are off. Warm amber is the default palette; other palettes and custom colors are available.

**Noise gate** rejects bass below a minimum level; too high can miss quieter beats. **Kick accent** adds an optional extra brightness boost when bass suddenly rises. It is off by default to keep the response relaxed. These controls affect the visuals, not speaker volume.

Use **Test lighting for 8 seconds** to generate simulated visual beats without sound. If the test works but real music does not, choose the active playback device in Lively's Audio / Visualizer Audio Source settings. This wallpaper receives audio through Lively and cannot select a Windows capture device itself.

## Forest, rain and reflections

Low mist drifts between trees and softly across the front of the cabin support, porch and steps. It has no object-shaped cutouts or light-shaped holes. Foreground puddles remain outside the mist's vertical range. Mist amount, height, drift speed, direction and billowing are adjustable.

**Gentle ambient lamp breathing** adds a restrained, continuous slow rise and fall to resting light. Its default amount is small; disable it for steady idle illumination while retaining music response. It never uses random flickering. Ambient breathing speed also sets the slow reflection-shimmer and puddle-ripple rhythm, from about 48 to 18 seconds per cycle.

**Slow reflection shimmer** changes existing warm wet highlights slightly. **Slow puddle ripples** bends only reflections within two foreground puddles; the cabin, stones, porch and steps stay still. The puddle effects are illustrated optical effects, not a fluid simulation.

Fine rain falls through the scene, while separate small droplets bead and run down the viewing glass. Water distortion is low by default. The wallpaper contains no thunder audio or storm soundscape and does not play any sound.

## Defaults

| Control | Default |
| --- | --- |
| Background rainfall | 100 |
| Rain speed | 65 |
| Rain wind | 32 |
| Glass droplets | 70 |
| Droplet size | 13 |
| Water distortion | 4 |
| Background softness | 0 |
| Trail persistence | 3 |
| Mist amount | 58 |
| Foreground mist softness | 100 |
| Effect resolution | Native |
| Frame rate cap | 30 FPS |

Zero rain speed freezes both rain layers and the distant gust pattern. Zero mist speed freezes its transport and shape. Set reflection shimmer and puddle ripples to zero to stop both reflection motions. Zero water distortion removes the added glass lens effect and water-edge highlights. Reduced motion freezes weather, disables ambient breathing, reflection motion, color cycling and parallax, and softens audio response.

**Preview background movement for 12 seconds** temporarily emphasizes mist and gentle ambient lighting, then restores the saved values. A small countdown indicates the preview. Reduced motion must be off.

## Controls and performance

Every adjustable control and test button has a plain-language hover explanation in Lively's Customize menu. In the browser preview, hover, focus or tap a question-mark button. Escape or a click outside closes the help.

Native effect resolution matches the display's rendering dimensions. Low or Balanced reduces GPU work. Set Lively to pause during fullscreen games. The native pause handler stops frame scheduling and clears stale audio.

For the optional browser preview, extract the ZIP, serve the folder locally (for example `python -m http.server 8765`) and open `http://localhost:8765/preview.html`. Regular browsers do not receive Lively system audio; use Test lighting. The installed wallpaper displays only the scene.

## Artwork and source

Original AI-generated artwork and custom wallpaper source by Matt / Zeigler Studios. All required artwork, JavaScript, GLSL, controls and help are included. Playback makes no network requests. This is an illustrated environment with animated light and weather, not a fully modeled 3D cabin or a video loop.

The new FLUX master is **5456 x 3072**, downsampled to **3840 x 2160 lossless WebP** for true UHD playback. Lighting maps are rebuilt from this artwork. Source dimensions, generation ID, model, seed and source hash are recorded in asset-info.json.

The standalone ZIP can be included beside the other wallpapers in a pack. Import each wallpaper ZIP separately. Installing this scene does not modify the existing wallpapers.

## Validation

The exact shader is compiled and rendered offscreen through ANGLE on the RTX 3060. Checks cover cabin window audio, independent lantern response, warm wet reflections, forest isolation from music, smooth adjacent frames, continuous phase wrapping, puddle-only distortion, protected cabin/porch/stone areas, visible mist drift, continuous fog across support/porch boundaries and near-puddle protection and zero-speed weather freezes. A fog regression check verifies transmission does not depend on bright source pixels and fog transmission has no discontinuity at the former support and porch mask boundaries.

Engine checks cover host audio, safe control bounds, native resolution, frame caps, pause/resume, animation clocks, temporary preview restoration, scene-specific lantern/ripple controls and reduced motion. Package checks cover matching source and controls, help coverage, metadata, asset dimensions and ZIP integrity. These are functional checks, not a sustained performance benchmark or an end-to-end test of Lively's live audio capture.