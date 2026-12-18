# Last Train Home v1.2 - Native 4K

A quiet rooftop station above a rainy neon city. A warm empty shelter, wet platform tiles and a distant skyline form a companion to Neon Heights. The atmosphere stays relaxed: smooth light movement, no random flickering and no sudden city flashes.

## Install

Drag **LastTrainHome-v1.2-4K-Lively.zip** into Lively Wallpaper, select **Last Train Home v1.2 - 4K**, and open **Customize**. All assets are bundled for offline playback.

## Fog fix in v1.1

Removed the tall rectangular tower masks that made clear vertical strips in the city behind the handrail. Fog depth now uses a broad, continuous fade toward the foreground. The existing control is named **Fog depth toward the railing**; all values are retained. The station and platform stay protected from skyline fog.

## Music and lighting

System audio arrives through Lively. Bass gently raises the shelter's light and the matching warm reflections in the pavement. Response smoothing defaults to **65**, music influence to **80**, and kick accent to **0**. The shelter stays lit in silence. There is no automatic demo pulse unless you enable it.

Use **Test lighting for 8 seconds** to check the response without music. It generates visual beats and makes no sound. If that works but real music does not, choose the active playback device in Lively's Audio / Visualizer Audio Source settings.

**Noise gate** rejects bass below a threshold; higher ignores more quiet sounds. **Kick accent** adds an optional extra brightness boost when bass rises quickly; zero leaves only the smoother response. These controls affect visuals, not speaker volume. Palettes and custom colors change the shelter and its reflections while preserving the city palette.

## Continuous movement

- A soft highlight and trailing glow travel along the magenta platform safety strip.
- Another chase follows the cyan canopy trim and selected distant tower lights.
- Fog drifts between city towers while staying behind the shelter and platform.
- A small, slow shimmer moves through existing warm puddle highlights.
- Fine rain falls in the distance; separate droplets bead and run down the viewing glass.

The traveling-light default is about a **22-second** cycle. Breathing and chase speed are separate. The tower direction control affects the vertical city strips; platform and canopy lights follow their own continuous paths. All motion fades smoothly.

The fog uses the corrected compositing from Neon Heights v2.6: consistent transmission across lights and walls, and a smooth Gaussian emission field. Bright neon does not punch holes in the fog, and the glow does not use shifted copies of signs.

**Preview background movement for 12 seconds** temporarily emphasizes the motion, then restores the saved values. The preview indicator disappears automatically. **Reduced motion** freezes rain/fog and disables chases, breathing, puddle shimmer, color cycling and parallax; audio response is softened.

## Rain and rendering defaults

| Control | Default |
| --- | --- |
| Background rainfall | 100 |
| Rain speed | 70 |
| Rain wind | 35 |
| Glass droplets | 72 |
| Droplet size | 13 |
| Water distortion | 4 |
| Background softness | 0 |
| Water trail persistence | 3 |
| Effect resolution | Native |
| Frame rate cap | 30 FPS |

Rain and droplets are independent. Water distortion zero removes the glass lens effect and its added highlights. Rain speed zero freezes both rain layers. Low or Balanced effect resolution reduces GPU work; Native matches the display's rendering resolution. Set Lively to pause during fullscreen games. The wallpaper implements native pause/resume and stops scheduling frames while paused.

## Control help and browser preview

All adjustable controls and test buttons have plain-language hover help in Lively's Customize menu. In the optional browser preview, hover, focus or tap a question-mark button. Press Escape or click outside to close it.

To use that preview, extract the ZIP, serve the folder locally (for example, `python -m http.server 8765`) and open `http://localhost:8765/preview.html`. A regular browser does not receive Lively system audio; use the lighting test. The installed wallpaper shows only the scene and no controls panel.

## Artwork, source and sharing

Original AI-generated artwork and custom wallpaper source by Matt / Zeigler Studios. All required artwork, JavaScript, GLSL and controls are included. There are no network requests during playback. This is an illustrated scene with animated lighting and weather, not a fully modeled 3D station or a video loop.

The new FLUX master is **5456 x 3072**, downsampled to **3840 x 2160 lossless WebP** for true UHD playback. Lighting maps are rebuilt from this artwork. Source dimensions, generation ID, model, seed and source hash are recorded in asset-info.json.

This standalone Lively ZIP can be included beside Neon Heights in a wallpaper pack. Import each wallpaper ZIP separately. It does not replace or modify an installed copy of Neon Heights.

## Validation

The exact shader is compiled and rendered offscreen through ANGLE on the RTX 3060. Checks cover shelter audio response and matching pavement reflections, frame masking, platform/canopy chases, smooth adjacent frames, visible skyline fog drift, fog isolation from the platform/shelter, zero-speed freeze and puddle shimmer. A fog regression check verifies that neon pixels cannot alter fog transmission at the same depth. Integration checks cover host audio, controls, rendering size, frame scheduling, pause/resume, animation clocks, temporary preview restoration and reduced motion. Metadata, help coverage, package assets and ZIP integrity are checked.

No separate preview exports are included. Checks are functional tests, not a sustained performance benchmark or an end-to-end test of Lively's live audio capture.
