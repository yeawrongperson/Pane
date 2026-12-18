# Lumen Grove v1.2 - Native 4K

A colorful bioluminescent forest filled with cyan mushrooms, violet and pink plants, luminous roots and small golden flowers. A winding mossy path leads toward a welcoming lavender clearing. The scene is dry and bright, with no rain, wet-glass distortion or fog layer.

## Install

Drag **LumenGrove-v1.2-4K-Lively.zip** into Lively Wallpaper, select **Lumen Grove v1.2 - 4K**, and open **Customize**. All assets are bundled. Playback works offline without accounts, API keys, installation scripts or remote libraries. The wallpaper makes no sound.

Spores retain their separate GPU point pass, with about **104 visible by default** and up to **160** available. The artwork and plant emission map are now native UHD.

## Music and living light

Bass strengthens the existing luminous plants and their soft halos. Cyan plants, violet/pink plants and golden flowers have separate music-response controls. The bark and path retain their ordinary background lighting, with gentle added light spill near glowing plants.

Music influence defaults to **80**, response smoothing to **75**, kick accent to **0**, and automatic demo beats to **off**. The grove remains illuminated in silence. **Resting plant brightness** controls idle illumination; **Background forest brightness** separately sets ordinary forest surfaces.

**Noise gate** rejects bass below a minimum level. Raising it ignores more quiet sound; too high can miss softer beats. **Kick accent** is an optional extra brightness boost when bass rises suddenly. The default is zero to keep the scene calm. These settings affect visuals, not speaker volume.

Use **Test lighting for 8 seconds** to produce synthetic visual beats without sound. If that works but real music does not, select the active playback device in Lively's Audio / Visualizer Audio Source settings. This wallpaper receives system audio through Lively and cannot select a capture device itself.

## Ambient movement

A slow wave gently strengthens and relaxes the existing plant glow. It can travel outward from the clearing, across the grove, or toward the clearing. The default cycle is about **40 seconds**. Zero wave speed freezes its position. Disable the wave or set strength to zero for steady ambient plant illumination while retaining audio response.

About 104 soft cyan and violet glow spores drift through the air by default, with up to 160 available. They remain lit with gentle continuous brightness changes, rather than blinking. Amount, size, brightness and drift speed are adjustable. Zero amount removes them; zero drift speed leaves them still. The trees, path and mushroom geometry remain stationary.

Reduced motion freezes ambient drift and color cycling, removes the traveling brightness wave, disables parallax and softens audio response. Spores remain lit and stationary.

## Palettes and halos

**Original forest colors** is the default and preserves the artwork's luminous hues. Alternate palettes and custom colors recolor the glowing plants, while warm golden flowers retain their accent color. Palette influence applies to alternate palettes. Optional color cycling moves smoothly through a continuous color wheel and is off by default.

**Soft plant halos** controls diffuse glow around the plants. **Colored light on nearby moss** controls added spill on surrounding surfaces. Both use a smooth Gaussian light field; there are no shifted sharp copies, rectangular weather masks or light-shaped holes.

## Controls and performance

Each adjustable control and the lighting-test button includes plain-language hover help in Lively's Customize menu. Native effect resolution and **30 FPS** are the defaults. Low or Balanced effect resolution reduces GPU work; Native draws at the display's rendering dimensions. Set Lively to pause during fullscreen games. Native pause/resume and hidden-state handling stop animation scheduling and clear stale audio.

Only three static textures are uploaded during initialization: artwork, plant emission classification and diffuse glow. There is no per-frame rain or glass simulation and no weather-map upload.

## Artwork and source

Original AI-generated artwork and custom wallpaper source by Matt / Zeigler Studios. JavaScript, editable GLSL, control definitions and all required images are included. This is an illustrated environment with animated illumination and GPU-rendered glow points, not a modeled 3D forest or a video loop.

The new FLUX master is **5456 x 3072**, downsampled to **3840 x 2160 lossless WebP** for true UHD playback. Lighting maps are rebuilt from this artwork. Source dimensions, generation ID, model, seed and source hash are recorded in asset-info.json.

This standalone Lively ZIP can join the other wallpapers in a pack. Import each wallpaper ZIP separately. No separate preview exports are included.

## Validation

The exact shader is compiled and rendered offscreen through ANGLE on the RTX 3060. The separate point shader is also compiled and drawn on the GPU: checks confirm denser visible coverage, smooth motion and restored main-pass state. Functional checks cover music response in cyan and violet plants, independent group controls and halos, background isolation, traveling light, smooth adjacent frames, continuous phase wrapping, drifting spores and a fully static ambient mode.

Engine checks cover loading all three assets, audio callbacks, silence, the lighting test, safe controls, native resolution and crop bounds, palette preservation, independent plant controls, zero-speed freezes, reduced motion, pause/resume, hidden state and frame caps. They also verify that static textures are uploaded once rather than allocating a per-frame weather map. Package checks cover matching shader/controls, help, metadata, asset dimensions and ZIP integrity. These are functional checks, not a sustained performance benchmark or an end-to-end test of Lively's live audio capture.
