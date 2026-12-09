# Model Cards

One entry per model file shipped or used by the engine. A model without a complete card is not used.

## Template

| Field | Value |
|-------|-------|
| Model name | |
| Purpose | |
| Source URL | |
| License | |
| File(s) | `.tflite` (TV) / `.onnx` (companion) |
| sha256 (tflite) | |
| sha256 (onnx) | |
| Input tensor(s) | name, shape, dtype, normalization |
| Output tensor(s) | name, shape, dtype, meaning |
| Conversion steps | |
| Known limitations | |

---

## palm-detection

| Field | Value |
|-------|-------|
| Model name | MediaPipe palm detection (full) |
| Purpose | Find palms on the whole frame (letterboxed); seeds and re-seeds the hand ROI |
| Source URL | ONNX: https://huggingface.co/opencv/palm_detection_mediapipe (OpenCV Zoo, `palm_detection_mediapipe_2023feb.onnx`) · TFLite: https://storage.googleapis.com/mediapipe-assets/palm_detection_full.tflite |
| License | Apache-2.0 (OpenCV Zoo licence file `LICENSE-Apache-2.0.txt`; MediaPipe models are Apache-2.0) |
| File(s) | `palm_detection_full.tflite` (TV direct path) / `palm_detection_mediapipe_2023feb.onnx` (companion) |
| sha256 (tflite) | `1b14e9422c6ad006cde6581a46c8b90dd573c07ab7f3934b5589e7cea3f89a54` |
| sha256 (onnx) | `78ff51c38496b7fc8b8ebdb6cc8c1abb02fa6c38427c6848254cdaba57fcce7c` |
| Input tensor(s) | `input_1` [1,192,192,3] float32, RGB, 0..1, letterboxed (zero padding) |
| Output tensor(s) | `Identity` [1,2016,18] float32: box cx,cy,w,h + 7 keypoints (px offsets from anchor) · `Identity_1` [1,2016,1] float32 logit score |
| Conversion steps | None done here. The ONNX file is OpenCV Zoo's published conversion of MediaPipe's 2023-02 palm model. Shapes, names and runs were verified locally with ONNX Runtime 1.20.1 (`InferenceRuntimeConformanceTests`). |
| Known limitations | ONNX and TFLite files come from two publishers, so equivalence is NOT proven yet. It is checked at Gate D by `OnnxMatchesRecordedReferenceOutputs_WithinEpsilon`, using TFLite outputs captured on the TV. Small or far hands (palm < ~8% of frame) are missed. Gloves and strong backlight degrade detection. |

## hand-landmark

| Field | Value |
|-------|-------|
| Model name | MediaPipe hand landmark (full) |
| Purpose | 21 hand landmarks on the tracked ROI; landmark 8 = index fingertip; presence score; handedness |
| Source URL | ONNX: https://huggingface.co/opencv/handpose_estimation_mediapipe (`handpose_estimation_mediapipe_2023feb.onnx`) · TFLite: https://storage.googleapis.com/mediapipe-assets/hand_landmark_full.tflite |
| License | Apache-2.0 |
| File(s) | `hand_landmark_full.tflite` / `handpose_estimation_mediapipe_2023feb.onnx` |
| sha256 (tflite) | `11c272b891e1a99ab034208e23937a8008388cf11ed2a9d776ed3d01d0ba00e3` |
| sha256 (onnx) | `db0898ae717b76b075d9bf563af315b29562e11f8df5027a1ef07b02bef6d81c` |
| Input tensor(s) | `input_1` [1,224,224,3] float32, RGB, 0..1, rotated square crop (ROI) |
| Output tensor(s) | `Identity` [1,63] landmarks x,y,z (crop px) · `Identity_1` [1,1] hand presence · `Identity_2` [1,1] handedness (right, for mirrored input) · `Identity_3` [1,63] world landmarks (metres; unused) |
| Conversion steps | As above (OpenCV Zoo conversion). Verified locally: loads, has the stated shapes, gives finite outputs and presence in [0,1], and finds no hand on an empty frame. |
| Known limitations | Equivalence to TFLite is checked at Gate D (as above). The handedness output assumes a mirrored image, so `HandTracker` flips it for un-mirrored frames. Accuracy on children's hands and across skin tones and lighting is NOT yet measured; that is required evidence for Gate D and the international release. |
