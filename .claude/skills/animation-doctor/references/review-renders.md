# Review Renders

All of this is temporary: store and restore engine, resolution, shading, view settings, object colours and material slots.

## ID colours (finds layer intersections)
Workbench, `scene.display.shading`: `light='FLAT'`, `color_type='OBJECT'`, no shadows, no cavity. Give each mesh a saturated `object.color` (hose red, body green, skirt blue, gambeson cyan, boots yellow, belt magenta). Render 640 px stills from four sides at the hit, mid follow-through and recovery. Any colour inside another colour's area is a poke; background colour inside the figure is a hole.

## Contact sheet
Workbench `color_type='SINGLE'`, camera `CAM_<Shot>_ThreeQuarter` (35 mm, figure ~55 % of frame height, whole blade arc inside). Ten frames: start, mid wind-up, coil, strike ×3, follow ×2, recovery, end. Stitch with numpy or ffmpeg `tile`.

## Slow-motion orbit
- EEVEE, temporary Principled materials tinted per object, dark world, AgX medium-high contrast, exposure about −0.9, temporary floor plane.
- Camera on a pivot empty at the character, 40 mm, 90° arc from the wind-up side to the follow-through side, quintic ease, slight push-in.
- Slow motion by sub-frames: `scene.frame_set(int(t), subframe=t-int(t))` with t stepping 0.1 for 5× at 60 fps. Never duplicate frames.
- PNG sequence → `ffmpeg -framerate 60 -i f_%04d.png -c:v libx264 -crf 16 -pix_fmt yuv420p`.
- Workbench shadows on open or masked meshes create false light patches; do not judge intersections from them.
