# Northern Lights Outpost v4.0 — Open Lake — Native 4K

Import NorthernLightsOutpost-v4.0-OpenLake-4K-Lively.zip into Lively Wallpaper. Works offline with no account or API key for playback.

New native 3840 × 2160 FLUX Studio artwork: a broad open lake, low distant mountains, a cozy amber-lit cabin on the right, and a small timber dock. The image is newly generated, not upscaled or merged with an older landscape.

## Independent lake reflection

The reflected aurora is animated independently of the sky through its own water clock and sampling coordinates. **Animate lake reflection**, **Lake reflection speed** and **Lake reflection ripple strength** control it. Stopping sky motion does not stop the water. Zero speed holds the current ripple shape; zero strength restores calm water. Reduced motion and wallpaper pause stop the animation.

Both the sky and reflected light originate in one coherent photograph. Separation is in the animation regions and clocks, not a second generated image or composited landscape. Each fragment uses ONE final source sample. This prevents a stationary reflection from being blended beneath a displaced copy. The water envelope fades inside the lake, well away from the shoreline, dock, cabin, golden cabin reflection and foreground ice. There is no mountain/sky silhouette mask. Upper-sky motion reaches zero before the terrain.

All 43 existing saved Lively values are retained; only the two new independent water controls receive new defaults. The existing reflectionShimmer property now controls geometric ripple strength rather than brightness-only shimmer. 640 gently drifting snow/ice particles remain. Cabin bass colors remain independent of the sky and water palette. Optional aurora palette changes affect the reflected light too.

## Pane integration

Update this scene's engine.js changes, scene.frag AND shader.js, the four image assets, gallery thumbnail, asset-info.json and wallpaper description together. The engine adds reflectionPhase, the uReflectionPhase uniform, independent clock advancement and reduced-motion handling. The controls add reflectionMotion and reflectionSpeed while preserving reflectionShimmer and all older values. Merge schema/help changes from LivelyProperties.json, properties.js and control-help.json; retain existing Pane licensing and unrelated code. Do not apply an older two-file artwork hotfix or reuse the old sky-mask shader.

The existing single rendering pass and four static texture uploads are retained. The shader adds only lightweight sine calculations for the water deformation; there is no per-frame image upload or water simulation.

## Validation

Checks on the actual GPU confirm visible water motion while the sky, mountains, shore, dock, cabin and foreground ice stay fixed; sky motion leaves the lake unchanged; zero ripple strength disables movement; the water cycle wraps continuously; and cabin music colors stay independent. Engine checks cover independent clocks, on/off, zero speed, reduced motion, pause/resume, snow capacity and static upload count. All previous saved values are compared before packaging.

FLUX Studio run: e53107ff-8d52-44e0-8dcd-1f64fb7a8b7a. FLUX 3.1 Image, quality mode, exact UHD, fresh text-to-image with no references. Artwork and wallpaper for Matt / Zeigler Studios.

## Pane 0.4.13 water adjustment

Pane retains this artwork and all saved values. Its adapted shader reduces maximum sideways ripple displacement from .0032 to .00058 of image width, with smaller distant waves and gentle vertical movement. The default independent water clock is about 33 seconds per cycle. Both the scene shader and inline shader are updated together. GPU frame comparisons isolate visible water movement while protected non-water pixels remain unchanged; the engine test separately verifies that its advancing clock reaches the shader and respects pause/reduced motion.
