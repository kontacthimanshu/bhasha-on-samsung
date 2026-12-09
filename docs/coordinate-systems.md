# Coordinate Systems (§3.3, data-model.md §8)

Implemented in `src/AirLearning.Core/Coordinates/`. Property tests:
`tests/AirLearning.Core.Tests/CoordinateTransformPropertyTests.cs`.

| Space | Origin / units | Produced by |
|-------|----------------|-------------|
| CameraSensor | sensor pixels | camera |
| DecodedFrame | frame pixels, top-left, after orientation fix | decoder |
| PxrPixel | PXR matrix indices (= DecodedFrame unless cropped) | PXR conversion |
| NormalizedTracking | 0..1 × 0..1 of the decoded frame, **un-mirrored** | hand tracking |
| WritingCanvas | 0..1 of the calibrated writing region, **writer's perspective** | `WritingCanvasTransform` |
| NuiDisplay | screen pixels (1920×1080) | `DisplayTransform` |

## DecodedFrame ↔ NormalizedTracking

`n = (x / frameWidth, y / frameHeight)`.

Example: in a 1280×720 frame, pixel (320, 180) → (0.25, 0.25).

## NormalizedTracking → WritingCanvas (`WritingCanvasTransform`)

With calibrated region `R = (rx, ry, rw, rh)` in normalized space:

```
u = (n.x − rx) / rw,   v = (n.y − ry) / rh
canvas = (1 − u, v)    when the camera faces the writer (default)
canvas = (u, v)        otherwise
```

A camera facing the child sees their writing reversed, so the x axis is flipped. Without this, a
"b" written in the air would reach the recognizer as a "d".

Example: R = (0.25, 0.10, 0.50, 0.60). The fingertip at n = (0.70, 0.40) gives u = 0.90,
v = 0.50, so canvas = (0.10, 0.50): near the writer's left edge, which is the start of a word.

Preview mirroring **never** changes canvas coordinates; recognition sees only canvas space.

## DecodedFrame → NuiDisplay (`DisplayTransform`)

1. **Crop**: `c = (cx, cy, cw, ch)` in frame pixels.
2. **Scale**: Letterbox `s = min(vw / cw, vh / ch)`; Fill `s = max(...)`.
3. **Center**: `VideoRect = (vx + (vw − cw·s)/2, vy + (vh − ch·s)/2, cw·s, ch·s)`.
4. **Mirror** (optional): `x' = VideoRect.Width − x` inside the video rectangle.

Example: a 640×480 frame, no crop, letterboxed into 1920×1080: s = 2.25, VideoRect =
(240, 0, 1440, 1080). Frame (0, 0) → display (240, 0); with mirroring → (1680, 0).

**One `DisplayTransform` instance draws both the video and the trail** (FR-021). The trail
converts NormalizedTracking points back through `NormalizedToDisplay`, and the property test
`VideoAndTrail_ShareOneMapping` proves the two paths agree. Trail points for frame `seq` are
drawn with the transform that rendered preview frame `seq` (companion protocol).
