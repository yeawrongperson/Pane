# City Room - Neon Heights v2.7 - Native 4K

Four ordinary apartment windows above a neon city, with bass-reactive lighting, smooth neon chases, drifting fog and rain on the viewing glass. No flickering city lights.

## Install

1. Drag **CityRoom-NeonHeights-v2.7-4K-Lively.zip** into Lively Wallpaper.
2. Choose the new **City Room - Neon Heights v2.7 - 4K** tile for your monitor.
3. Open **Customize** to adjust the scene.

Import the new ZIP to receive this revision. Existing imported tiles do not update automatically. The package runs offline and includes Lively audio and pause arguments.

## Clearer architecture

The new FLUX master is **5456 x 3072**, downsampled to **3840 x 2160 lossless WebP** for true UHD playback. Lighting maps are rebuilt from this artwork. Source dimensions, generation ID, model, seed and source hash are recorded in asset-info.json.

Effect resolution defaults to **Native**, matching the display's physical rendering size. The city remains an illustrated image with animated effects, rather than a modeled 3D environment.

## Fog and neon compositing fix

Fog now attenuates neon cores and neighboring walls consistently at the same depth. Bright saturated pixels no longer punch holes through the fog. The old four-offset glow has been replaced by a smooth Gaussian emission field, so it does not leave shifted copies of signs and roof outlines. Dense fog softens the lights while receiving a broad colored glow from them.

The emission field is a small cached renderer texture derived from the unchanged artwork, not a second city layer. It uses one texture lookup per fragment instead of four sharp glow samples. Neon breathing and the existing core chases remain smooth. All controls and the v2.5 preset remain unchanged.

## Layered fog and wet reflections

Fog moves in banks and gaps through the distant city. Selected nearby building faces and roofs now block it, preserving foreground detail. **Keep nearby buildings clear of fog** controls this separation, defaulting to **90**. The apartment tower remains clear.

**Wet ledge and neon reflections**, default **38**, adds restrained colored reflections beneath the four windows and beside the apartment tower's neon strips. Strip reflections follow the smooth traveling light. These are painted surface highlights, not ray-traced reflections.

Mist amount, speed, direction, height and billowing remain adjustable. Setting mist speed to zero freezes transport and billowing. Direction can be right, left or rising. Continuous periodic transport avoids abrupt resets.

## Preserved settings

The package carries forward the 50 control values from your current installed wallpaper, including your audio, color, rain, fog and motion choices. user-defaults.json records these values. Newly introduced controls use their defaults above.

| Control | Packaged value |
| --- | --- |
| Effect resolution | Native |
| Frame rate | 60 FPS |
| Background softness | 0 |
| Water distortion | 4 |
| Droplet size | 13 |
| Glass droplets | 85 |
| Background rainfall | 100 |
| Rain speed | 100 |
| Rain wind | 75 |
| Water trail persistence | 3 |

Glass droplets and background rain are independent. Zero water distortion removes the glass lens effect, highlights and edge shading. Zero rain speed freezes both rain layers. Reduced motion freezes visual movement.

## Smooth city motion

Four selected cyan and pink roof outlines have moving glow heads and fading tails. Chases also follow the apartment tower's main neon strips and two distant towers. Tower direction can be downward, upward or smoothly back and forth. Brightness changes are continuous. Breathing, chase speed and chase strength are separate controls.

**Preview background movement for 12 seconds** temporarily emphasizes glow, fog and movement, then restores the saved settings. A small countdown badge indicates the preview. Reduced motion must be off.

No separate preview exports are included.

## Audio and control explanations

**Noise gate** ignores bass below a minimum threshold. Raising it rejects quiet bass; too high can miss softer beats. It does not mute your audio.

**Kick accent** adds an optional brightness boost when bass rises suddenly. It affects only the apartment lighting. Response smoothing softens rises and fades.

**Test lighting for 8 seconds** produces synthetic visual beats without sound and stops automatically. Music influence must be above zero. Continuous demo beats are off by default.

If the test works but music does not, select the playing output device in Lively's Audio / Visualizer Audio Source settings. This wallpaper receives audio from Lively and cannot choose the capture device.

All adjustable controls and preview buttons include plain-language help. Hover in Lively's Customize menu. In the optional browser preview, hover, focus or tap the question-mark button; press Escape or click outside to close it.

## Performance and optional browser preview

Native resolution at 60 FPS requires more GPU work than Balanced or Low resolution. Use Lively's fullscreen pause setting while gaming. The native pause handler stops animation scheduling and clears stale audio.

For the optional browser preview, extract the package and serve the folder locally, for example with `python -m http.server 8765`, then open `http://localhost:8765/preview.html`. A normal browser does not receive Lively audio; use the test controls. The installed wallpaper shows only the scene.

## Source and validation

The package includes editable JavaScript and GLSL, matching native/browser control definitions, help text and asset metadata. No third-party JavaScript libraries, CDN dependencies or outgoing data requests are used.

Validation uses the exact GLSL shader rendered offscreen through ANGLE on the RTX 3060. Checks cover visible distant fog drift, foreground fog occlusion, localized reflections, roof/tower chases, source-independent fog transmission, smooth neighboring frames, seamless phase wrapping, apartment audio response and glass optics. JavaScript integration checks cover audio, native rendering size, pause/resume, frame scheduling, animation clocks and temporary preview restoration. Package checks cover matching controls, preserved preferences, asset dimensions, metadata and ZIP integrity. These are functional checks, not a sustained performance benchmark. Lively's live audio capture and browser Canvas2D path require checking after import.
