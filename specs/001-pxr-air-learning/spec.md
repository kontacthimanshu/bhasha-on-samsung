# Feature Specification: PXR Air Learning Engine — Initial Release

**Feature Branch**: `001-pxr-air-learning` (proposed)

**Created**: 2026-12-09

**Status**: Draft

**Input**: User description: "PXR Air Learning Engine — Initial Release. A child draws letters,
characters and numbers in the air with an index finger in front of a camera; a native Samsung
Smart TV application tracks the fingertip, draws the actual trail, recognizes the symbol through
PXR pixel data and temporal stroke evidence, and responds with native-language speech and
educational animation. English, Hindi and numbers 0–100, offline, privacy-first."

**Authority**: `.specify/memory/constitution.md` (PXR Air Learning Engine Constitution v1.0.0,
ratified 2026-12-09) governs this specification.

**Scope**: Initial production release, including the mandatory physical-hardware feasibility
gates and extension contracts for future languages.

## Overview

The PXR Air Learning Engine SHALL enable a child standing in front of a camera, alone or with
parents/guardians, to draw letters, characters and numbers in the air with an index finger. A
native Samsung Smart TV application shall show the live camera view when enabled, track the
active learner's fingertip, draw the actual writing trail in real time, reconstruct disconnected
and continuous strokes, recognize the resulting handwritten symbol using PXR pixel data and
temporal stroke evidence, and respond with native-language speech and educational animation.

The initial release shall support English and Hindi, including numbers 0–100 inclusive using
Western Arabic and Devanagari numerals. The experience shall work without public internet
connectivity. A compatible webcam and a validated DSLR or equivalent digital-camera capture
configuration are mandatory release outcomes. A supported local companion device is permitted
when a television cannot directly expose live camera pixels.

The central computational contract is PXR-first recognition, not merely converting an image to
PXR for storage after recognition. Decoded camera pixels and reconstructed writing canvases shall
have canonical PXR representations; algorithms shall derive recognition evidence from those
representations and associated temporal information. The child's actual drawing and the
canonical educational glyph shall remain distinct.

This is a release-level specification rather than a replacement constitution or implementation
plan. Story priorities describe delivery order, not permission to omit initial-release
requirements. All mandatory requirements and gates must be satisfied before release.

## User Scenarios & Testing *(mandatory)*

### User Story 1 - Connect a camera and start a safe TV learning session (Priority: P1)

As a parent, I want to connect a compatible webcam or DSLR/digital camera and start the native TV
application so my child can interact with it without a touchscreen or handheld controller.

**Why this priority**: Physical camera acquisition and native TV rendering are prerequisites for
the product.

**Independent Test**: On a declared physical Samsung TV configuration, start a session, authorize
camera use, display actual moving camera imagery and stop capture. Repeat using a validated
webcam and a DSLR or equivalent digital-camera configuration, directly or via an authenticated
local companion.

**Acceptance Scenarios**:

1. **Given** a supported camera is connected, **When** a parent authorizes access and selects it,
   **Then** the application discovers its capabilities, negotiates a supported format and displays
   live imagery in the native TV application.
2. **Given** a DSLR does not expose a usable USB webcam mode, **When** a supported alternative
   capture path is configured, **Then** the same learning experience operates without changing the
   core learning engine.
3. **Given** direct camera access is unavailable on a supported TV configuration, **When** an
   authorized companion is paired, **Then** the TV receives live imagery and the system can process
   decoded pixels locally.
4. **Given** authorization is denied or no compatible camera is detected, **When** the parent
   starts a camera session, **Then** the application explains the limitation and offers a safe
   recovery path without substituting simulated live input.
5. **Given** capture is active, **When** the parent disables the camera or ends the session,
   **Then** capture stops, the camera indicator changes appropriately and temporary frame
   resources are released when no longer needed.

---

### User Story 2 - See the actual index-finger drawing appear in real time (Priority: P1)

As a child, I want to see the line that my finger draws in the air so I can understand and
correct what I am writing.

**Why this priority**: The live feedback loop is the product's central interaction.

**Independent Test**: Have a real learner draw a line, a curve and a disconnected multi-stroke
character on physical camera/TV hardware; compare the visible trail against observed fingertip
movement and measure responsiveness.

**Acceptance Scenarios**:

1. **Given** the learner is selected and calibrated, **When** they start writing with the
   configured virtual-pen action, **Then** a visible trail follows their index fingertip without
   waiting for recognition to complete.
2. **Given** the learner ends a stroke and repositions their hand, **When** they start another
   stroke, **Then** the new stroke begins separately without connecting the gap.
3. **Given** mirrored or cropped preview is enabled, **When** the child draws, **Then** the overlay
   follows the same display mapping as the video and recognition preserves the intended
   orientation of the character.
4. **Given** a parent moves their hand in view, **When** the selected child is writing, **Then**
   the parent's incidental motion is not added to the child's canvas.
5. **Given** the writing hand becomes occluded or tracking confidence is lost, **When** tracking
   resumes, **Then** no invented connecting stroke is drawn across the interruption.
6. **Given** the child chooses undo, clear or cancel through a supported interaction, **When** the
   action completes, **Then** the corresponding stroke or attempt is removed from the active
   drawing and recognition input.
7. **Given** the child chooses canvas-only mode or disables preview, **When** they write, **Then**
   actual writing feedback and recognition remain available while live video is not shown.

---

### User Story 3 - Recognize actual air-written characters through PXR (Priority: P1)

As a child, I want the application to recognize the character I actually write, even if its
shape or stroke order differs reasonably from a printed example.

**Why this priority**: Genuine algorithmic recognition using PXR is non-negotiable.

**Independent Test**: Capture real writing attempts, reconstruct their timestamped strokes into
PXR matrices and classify them independently of any expected lesson answer; inspect
pixel-equality and recognition evidence.

**Acceptance Scenarios**:

1. **Given** decoded camera RGB/RGBA pixels, **When** they are converted to and decoded from the
   existing PXR representation, **Then** every decoded pixel matches its input value.
2. **Given** a completed physical drawing, **When** recognition is triggered, **Then** its
   reconstructed PXR canvas and relevant stroke/temporal evidence determine ranked candidates and
   confidence.
3. **Given** the same valid character is written at different scales or using alternative valid
   stroke orders, **When** the attempts are recognized, **Then** the engine can classify them as
   the same character within its documented evaluation tolerance.
4. **Given** an incomplete, ambiguous or unsupported drawing, **When** confidence is inadequate,
   **Then** the system requests further input or a retry rather than forcing a supported identity.
5. **Given** a guided exercise asks for A but a child draws B, **When** recognition completes,
   **Then** the system does not announce A solely because A is the expected answer.
6. **Given** a character is recognized, **When** the educational glyph is shown, **Then** it is
   distinguishable from the actual reconstructed drawing.

---

### User Story 4 - Learn English letters through speech and animation (Priority: P1)

As an English learner, I want to write uppercase and lowercase letters and hear and see
meaningful examples of the letters I produce.

**Why this priority**: English is one of the two mandatory first-release languages.

**Independent Test**: In English mode, perform real air-writing attempts across A–Z and a–z and
exercise the complete reviewed English content inventory independently of Hindi.

**Acceptance Scenarios**:

1. **Given** the English alphabet mode is active, **When** A is recognized confidently, **Then**
   the application shows A, speaks a reviewed association such as "A for Apple," and plays the
   associated animation.
2. **Given** B is recognized, **When** feedback plays, **Then** it may show a bouncing ball and
   pronounce "B for Ball."
3. **Given** the child writes a lowercase letter, **When** recognition succeeds, **Then** the
   actual lowercase identity is represented correctly rather than automatically converted into
   uppercase.
4. **Given** multiple reviewed associations are available for a letter, **When** a different
   example is selected, **Then** speech and animation use that example without changing the
   recognized identity.
5. **Given** a lesson teaches a letter name or introductory phonetic sound, **When** the audio is
   played, **Then** the content distinguishes the letter name from its context-dependent sound.
6. **Given** public internet is unavailable, **When** a supported letter is recognized, **Then**
   its core learning response remains available.

---

### User Story 5 - Learn Hindi through genuine Devanagari recognition (Priority: P1)

As a Hindi-speaking child, I want to draw Hindi characters, including their relevant signs and
components, and receive accurate Hindi learning feedback.

**Why this priority**: Hindi is a mandatory initial language and requires script-specific
recognition rather than translated English behavior.

**Independent Test**: Exercise the approved Hindi inventory with real air writing, including
independent vowels, consonants, vowel signs and approved multi-component combinations; verify
rendered text and Hindi audio against educator-reviewed references.

**Acceptance Scenarios**:

1. **Given** Hindi mode is active, **When** अ is recognized, **Then** the application displays the
   correct Devanagari character and provides an example such as "अ से अनार।" with the associated
   animation.
2. **Given** a character requires a headline and disconnected components, **When** a learner
   produces the required components in a valid alternative order, **Then** the engine evaluates
   the complete spatial composition.
3. **Given** a learner writes a consonant with a supported मात्रा, **When** recognition completes,
   **Then** the engine identifies the intended supported combination and renders its properly
   shaped form, including signs positioned before, after, above or below the consonant as
   appropriate.
4. **Given** a supported conjunct or introductory sign is written, **When** it is recognized,
   **Then** the output preserves its correct Unicode representation and reviewed pronunciation.
5. **Given** a similar-looking but different Hindi character is written, **When** recognition
   evaluates the evidence, **Then** the engine does not discard distinguishing components or
   substitute the expected lesson answer.
6. **Given** the TV has no public internet connection, **When** a supported Hindi character is
   recognized, **Then** Hindi text, audio and core animation remain available.

---

### User Story 6 - Write and understand every whole number from 0 through 100 (Priority: P1)

As a child, I want to draw a number in the air and see and hear what quantity it represents in
my selected language.

**Why this priority**: Numerical learning is a core initial-release commitment alongside language
learning.

**Independent Test**: Exercise both digit scripts across the entire 0–100 content inventory;
verify recognition of representative physical attempts and complete automated
value/quantity/content tests for all 101 values in each script.

**Acceptance Scenarios**:

1. **Given** number mode is active, **When** a child writes 5, **Then** the system identifies five,
   speaks a reviewed number phrase and animates exactly five countable objects.
2. **Given** the child writes 1 and then 5 before number completion, **When** the full number is
   committed, **Then** the result can be 15 rather than two automatically finalized exercises.
3. **Given** १५ is written, **When** the number is recognized, **Then** the displayed script
   representation is preserved and the numeric value is 15.
4. **Given** a child writes 100 or १००, **When** the number is recognized, **Then** the application
   pronounces one hundred in the selected language and represents exactly 100 objects,
   potentially grouped for clarity.
5. **Given** 0 or ० is recognized, **When** counting feedback plays, **Then** the represented
   quantity is zero, with an age-appropriate explanation rather than an erroneous object count.
6. **Given** a number outside 0–100 is drawn, **When** recognition determines the unsupported value
   or cannot establish a supported value, **Then** the system explains the range or asks for a
   retry without clipping or substituting another number.
7. **Given** a completed supported number, **When** introductory place-value or grouping feedback
   is selected, **Then** the groups and displayed value agree with the recognized number.

---

### User Story 7 - Receive engaging, accurate, replayable learning feedback (Priority: P1)

As a child, I want to hear a clear pronunciation and see an engaging animation after a successful
attempt, and be able to repeat the example.

**Why this priority**: Recognition without educational feedback does not meet the learning
objective.

**Independent Test**: Supply verified recognized character and number results to the educational
engine and observe actual audio and animation on the TV, including offline operation.

**Acceptance Scenarios**:

1. **Given** a recognized symbol has an approved association, **When** the feedback starts,
   **Then** the selected example, audio, canonical glyph and animation all correspond to the same
   identity or number value.
2. **Given** feedback is playing, **When** replay is requested or another result arrives, **Then**
   the system applies controlled playback sequencing without uncontrolled overlapping speech.
3. **Given** reduced-motion preferences are enabled, **When** an animation is presented, **Then**
   equivalent learning information remains available without relying on unnecessary motion.
4. **Given** a stroke demonstration is selected, **When** it is shown, **Then** it is identifiable
   as a demonstration and does not replace the child's own drawing.
5. **Given** a language pack lacks required or valid content, **When** activation is attempted,
   **Then** the invalid content is not silently used as a correct educational response.

---

### User Story 8 - Choose a learning mode and configure a parent-assisted experience (Priority: P2)

As a parent or guardian, I want to select the appropriate language, exercise and interaction
settings so my child can learn comfortably and progressively.

**Why this priority**: The modes organize the core writing and recognition capabilities into an
accessible learning experience; all six remain required for initial release.

**Independent Test**: On the TV, select each learning mode, change parent settings, calibrate the
writing area and complete exercises with a child or authorized test participant.

**Acceptance Scenarios**:

1. **Given** a session is ready, **When** Free Writing is selected, **Then** the learner can
   independently draw supported symbols and receive actual recognition-based feedback without a
   fixed answer.
2. **Given** Guided Learning is selected, **When** a target is demonstrated, **Then** the child can
   reproduce it and the resulting drawing is evaluated on its own evidence.
3. **Given** Alphabet Learning or Number Learning is selected, **When** an exercise starts,
   **Then** its symbol inventory and feedback follow the selected mode and language.
4. **Given** Tracing Mode is selected, **When** the child follows an outline, **Then** the visible
   trace is derived from their own fingertip movement and the outline remains distinct.
5. **Given** Parent-Assisted Mode is selected, **When** a parent chooses an exercise or assists
   with controls, **Then** incidental parental motion does not become the child's writing.
6. **Given** a learner cannot comfortably use the default gesture, **When** an alternative is
   selected, **Then** the learner can start, stop and complete writing with the supported
   alternative.
7. **Given** a parent changes language, difficulty, camera, active learner, writing area,
   sensitivity, tolerance, volume, duration, animation or privacy settings, **When** the relevant
   action is applied, **Then** the session honors the setting without corrupting or misattributing
   writing.
8. **Given** the learner needs a break, **When** pause or terminate is selected, **Then**
   interaction stops appropriately and the user can distinguish pause from camera shutdown.

---

### User Story 9 - Learn privately, safely and offline (Priority: P1)

As a guardian, I want camera-based learning to operate locally with clear controls and no
unnecessary retention of my child's personal data.

**Why this priority**: Camera privacy and child safety are foundational, not deferred
enhancements.

**Independent Test**: Disconnect public internet, inspect camera authorization, network traffic,
persisted files and diagnostics during a full learning session; attempt unauthorized access to
any companion stream.

**Acceptance Scenarios**:

1. **Given** the parent has not authorized capture, **When** the application opens, **Then**
   camera acquisition does not begin.
2. **Given** a normal learning session is underway, **When** storage and network activity are
   inspected, **Then** no default recording, stored photos, raw-frame history, biometric identity
   database or camera upload is present.
3. **Given** a companion device is in use, **When** an unauthorized client attempts to retrieve the
   stream, **Then** access is denied.
4. **Given** public internet connectivity is lost but the required local camera connection
   remains, **When** the child writes English, Hindi or supported numbers, **Then** the complete
   core experience still functions.
5. **Given** the parent ends capture, **When** the session shuts down, **Then** no new frames are
   acquired and temporary frame/trajectory resources are released according to their required
   lifetimes.
6. **Given** a recognition attempt is unsuccessful, **When** the application responds, **Then** it
   offers supportive retry or correction without shaming or punitive language.
7. **Given** the default microphone configuration, **When** normal educational speech plays,
   **Then** microphone capture remains disabled.

---

### User Story 10 - Extend languages and educational material without rewriting the engine (Priority: P2)

As an educator or product maintainer, I want to add or correct reviewed language content and
extend script-aware recognition through defined contracts without changing the generic camera,
PXR and stroke engines.

**Why this priority**: The long-term goal is a universal writing-system framework; the first two
language implementations must not constrain it.

**Independent Test**: Load a valid content revision and an isolated test language/script
extension; verify existing English/Hindi functionality and confirm that unchanged core libraries
can process their defined extension contracts. A test extension is not a claim of production
support for a third language.

**Acceptance Scenarios**:

1. **Given** a reviewed content package changes an association, **When** the validated package is
   activated, **Then** the new example is used without modifying recognition or UI event handlers.
2. **Given** a script definition uses several Unicode code points for a logical character,
   **When** it is represented and rendered, **Then** the system does not truncate it to a single
   code point.
3. **Given** an extension declares a different writing direction or script-specific recognizer,
   **When** it is registered in an isolated verification environment, **Then** the core contracts
   can represent it without a redesign of camera acquisition or PXR.
4. **Given** a package is invalid or has incompatible assets, **When** validation runs, **Then**
   activation is rejected with a useful diagnostic.
5. **Given** existing English and Hindi content, **When** an extension is installed or an
   association is updated, **Then** regression tests confirm the existing capabilities are
   unaffected.

---

### User Story 11 - Recover from faults and verify the physical learning system (Priority: P1)

As a parent or support maintainer, I want the application to recover from common failures and
provide trustworthy diagnostics so it can be used reliably on supported hardware.

**Why this priority**: Real hardware integration, performance and recovery are mandatory release
gates.

**Independent Test**: On declared reference hardware, interrupt camera/network connectivity,
overload processing, run a continuous session and inspect privacy-preserving diagnostics and
resource behavior.

**Acceptance Scenarios**:

1. **Given** a camera disconnects mid-stroke, **When** the application detects it, **Then** writing
   is suspended, no phantom lines are created, and recovery is offered.
2. **Given** the processing workload exceeds available resources, **When** new frames arrive,
   **Then** bounded buffering and controlled dropping protect the responsive TV interaction and
   avoid unbounded memory growth.
3. **Given** a companion connection fails, **When** the system loses the authenticated stream,
   **Then** it stops relying on stale imagery and offers recovery without bypassing
   authentication.
4. **Given** an hour-long physical-hardware session, **When** telemetry is collected, **Then**
   performance results and resource behavior are documented against the constitutional targets.
5. **Given** a developer claims a supported TV/camera configuration, **When** release verification
   occurs, **Then** its actual physical test results and capability profile are available;
   emulator-only evidence is not sufficient.

---

### Edge Cases

| Condition | Required behavior / acceptance oracle |
|-----------|---------------------------------------|
| Camera absent, denied, busy or incompatible | Explain the condition; do not start fake acquisition; permit authorized retry or alternative supported capture. |
| Unsupported resolution, pixel format or frame rate | Negotiate a supported mode or report failure; record the actual mode and format. |
| DSLR provides file transfer but no accessible live view | Do not claim webcam compatibility; use a validated alternative path or identify it as unsupported. |
| Camera rotated, mirrored, scaled or letterboxed | Apply documented coordinate transforms; exclude inappropriate drawing regions; preserve recognition orientation. |
| Learner left-handed, short/tall, slow or fast | Calibrate writing region and sensitivity; do not require a fixed handedness or physically demanding pose. |
| Several people/hands, or child and parent overlap | Keep the selected learner; on uncertainty suspend drawing and permit re-selection rather than transfer the pen implicitly. |
| Finger absent, occluded, confidence drops or frames arrive late | Suspend/segment affected strokes; no line across unobserved discontinuities. |
| Hand moves without drawing activation | No stroke is added. |
| Valid character has disconnected strokes or delayed headline/matra | Permit further strokes before final completion; configurable completion rules. |
| Undo while a candidate is being computed | Invalidate stale results so feedback corresponds only to the current attempt. |
| Ambiguous characters (e.g., O/0, I/l/1) | Use selected recognition context and actual evidence; reject unresolved ambiguity rather than pretend certainty. |
| Unknown, incomplete or unsupported glyph | Ask for more input or supportive retry; do not substitute a fixed lesson answer. |
| Hindi combining sequence or alternative valid stroke order | Preserve component geometry and logical Unicode sequence; shape appropriately. |
| Digits written sequentially, including 100/१०० | Keep the number open until completion; retain order and evaluate numeric value. |
| 0, out-of-range number or unclear digit grouping | Correct zero quantity; reject unsupported values or request clarification; no truncation. Mixed-script and leading-zero policy resolved in planning (DEP-010). |
| New session, language, camera or learner selected mid-attempt | Cancel or explicitly resolve the previous attempt; do not carry unrelated strokes or feedback forward. |
| Preview disabled, paused or session ended | Distinguish hidden video from stopped capture; keep camera indicator truthful; stop/release capture when disabled or terminated. |
| Public internet unavailable | Continue all core functions locally; companion LAN may still be required. |
| Local companion disconnects or authentication fails | Suspend affected processing, report error and reconnect securely only. |
| Audio/asset missing or corrupt | Reject invalid package or report a recoverable content fault; do not invent unreviewed educational material. |
| CPU/GPU overload, slow inference or frame backlog | Bound queue, drop frames as appropriate, preserve UI responsiveness and report degradation; never fabricate tracking observations. |
| Application suspension, shutdown or crash/restart | Stop or securely clean up resources according to lifecycle; do not silently re-enable camera without appropriate authorization. |
| Reduced-motion/high-contrast needs | Preserve information without colour-only, audio-only or hazardous flashing feedback. |

## Requirements *(mandatory)*

Every FR is mandatory unless explicitly described as optional or preferred. Group headings
identify the governing constitutional principles or sections. A suggested implementation
mechanism is not a substitute for the stated capability. Platform names (Samsung Smart TV,
Tizen.NUI, C#/.NET) appear only where the constitution mandates them (Principle III).

### Functional Requirements

#### PXR canonical pixel representation — Principle I

- **FR-001**: The system MUST reuse the authoritative existing PXR specification, including its
  encoding, decoding, compression and pixel-order semantics; record the exact source/version
  before implementation.
- **FR-002**: The system MUST represent decoded RGB/RGBA input as exact two-dimensional PXR
  matrices with explicit width, height, colour format and pixel ordering, and preserve pixel
  equality on round trip.
- **FR-003**: The PXR codec MUST deterministically encode/decode and support the existing lossless
  compression mechanisms. It MUST NOT claim recovery of information lost before PXR conversion
  through camera compression, colour conversion or sensor limitations.
- **FR-004**: The engine MUST support memory-efficient binary PXR matrices and independent
  operations on full frames, regions of interest, hand regions, stroke masks and character
  canvases without requiring full-frame hexadecimal serialization.
- **FR-005**: Source pixels MUST remain distinct from derived grayscale, binary, normalized, feature
  or tensor representations; derived representations MUST retain a documented relationship to
  source PXR data throughout their required processing lifetime.
- **FR-006**: Reconstructed writing MUST be rasterized into genuine PXR character matrices before
  classification; pixel-level evidence and relevant temporal/stroke evidence MUST participate in
  recognition. An opaque or decorative PXR export after classification is not sufficient.
- **FR-007**: Any required PXR format extension MUST have independent versioning and approval; this
  feature MUST NOT silently redefine the existing contract.

#### Camera input and supported hardware — Principles II, IV

- **FR-008**: The system MUST provide a common camera acquisition contract covering USB webcams,
  compatible UVC cameras, Samsung-compatible external cameras, accessible integrated cameras, DSLR
  cameras, mirrorless digital cameras and supported network-connected cameras. Compatibility is
  conditional on validated capture paths; universal plug-and-play support is not implied.
- **FR-009**: The application MUST discover, enumerate, select and switch usable cameras, inspect
  capabilities, initialize and dispose resources, and negotiate supported resolution and frame
  rate.
- **FR-010**: Camera input MUST expose timestamped frames, actual resolution and pixel format,
  orientation/mirroring configuration, connection/disconnection events and actionable
  error/recovery information.
- **FR-011**: The first release MUST validate at least one real webcam configuration and one real
  DSLR or equivalent digital-camera configuration. DSLR support MAY use USB webcam mode,
  manufacturer live-view interfaces/SDKs, HDMI capture, an external acquisition service or
  supported local video streaming; USB attachment alone is not evidence of support.
- **FR-012**: Direct TV camera acquisition SHALL be preferred when supported; the same core workflow
  MUST operate with an authenticated, authorized local companion when direct decoded pixel access
  is unavailable.
- **FR-013**: Physical TV capability verification MUST cover camera enumeration, live-frame access,
  decoded buffers, privileges, continuous acquisition, real-time video, overlay compositing,
  audio/speech, packaging/deployment and CPU/GPU/memory usage before selecting the production
  acquisition path.
- **FR-014**: The system MUST maintain a documented capability matrix identifying TV model,
  firmware, runtime/SDK, camera model, capture path, tested capabilities, limitations and evidence
  of actual validation.
- **FR-015**: Only supported platform interfaces and authorized integration mechanisms MUST be
  used; rooting, privilege bypass and undocumented security circumvention MUST NOT be
  prerequisites.

#### Native application and live rendering — Principles III, V, §3.1–3.3

- **FR-016**: The delivered TV experience MUST be a genuine C#/.NET/Tizen.NET/Tizen.NUI application
  installed and demonstrated on supported physical Samsung Smart TV hardware; a browser-only or
  desktop substitute is unacceptable.
- **FR-017**: The application MUST use the TV-supported platform SDK/API level and runtime; prefer
  the latest stable compatible runtime version rather than assuming the latest release runs on TV
  hardware.
- **FR-018**: The application MUST display actual live camera video, including the learner,
  guardians and surroundings when visible; it MUST support mirrored and non-mirrored previews,
  full-screen video, graphical overlays, independent canvas mode, split-screen learning mode and
  optional background dimming.
- **FR-019**: The learner MUST be able to hide the camera preview without disabling authorized
  recognition. The application MUST clearly distinguish hidden preview from stopped capture.
- **FR-020**: The actual index-finger writing trail MUST be drawn during movement, independently of
  recognition completion, and spatially aligned with the displayed video when overlay mode is
  used.
- **FR-021**: Video and trail MUST share consistent mappings for orientation, scaling, cropping,
  positioning and mirroring. Display transformations MUST NOT change intended character identity.
  Coordinate conventions and calibration MUST be documented and tested.
- **FR-022**: The application MUST keep the learner's reconstructed drawing distinct from canonical
  glyphs and tracing/formation demonstrations; it MUST NOT substitute a synthetic completed glyph
  for the live trail.

#### Hand tracking and active learner — Principle VI

- **FR-023**: The engine MUST detect hands and identify index fingertip positions using hand
  landmarks or equivalent geometric analysis from real camera observations.
- **FR-024**: Tracking MUST support left and right hands, timestamped temporal association,
  tracking confidence, temporary occlusion detection and recovery.
- **FR-025**: The system MUST handle multiple visible people/hands and allow selection and continued
  association of the active learner, excluding incidental parent or other person's motion.
- **FR-026**: Deliberate writing MUST be distinguished from ordinary movement. Tracking MUST
  accommodate documented variation in lighting, skin tones, hand sizes, clothing, backgrounds and
  writing styles; exclusive skin-colour thresholding is insufficient.
- **FR-027**: Tracking MUST NOT require persistent facial recognition, biometric identification or a
  mandatory external AI vendor/service. Validated mathematical, computer-vision, ML or hybrid
  approaches MAY be used.

#### Virtual pen and state machine — Principle VII, §3.5

- **FR-028**: The virtual pen MUST expose distinct drawing/non-drawing semantics and support stroke
  start, continuation, end and disconnected stroke creation.
- **FR-029**: The system MUST support configurable character and multi-digit number completion,
  including waiting for additional disconnected strokes or digits before committing an attempt.
- **FR-030**: The learner or assisting parent MUST be able to undo the previous stroke, clear the
  canvas and cancel an incomplete attempt.
- **FR-031**: The system MUST provide a configurable writing-control interaction and an alternative
  accessible mechanism; gestures, pinch, writing-area actions, dwell and remote/parent controls
  are permitted options, not all required implementations.
- **FR-032**: The state machine MUST suspend or end affected stroke segments on tracking
  discontinuity and MUST NOT draw arbitrary connections between unrelated observations.
- **FR-033**: Recognition MUST be invoked through explicit state transitions on completion, not
  uncontrolled repeated invocation on each camera frame; state handling MUST prevent canceled or
  stale attempts from producing unrelated educational feedback.

#### Temporal reconstruction — Principle VIII

- **FR-034**: The engine MUST reconstruct actual writing from a sequence of timestamped observed
  fingertip positions, not from a single isolated image.
- **FR-035**: Stroke evidence MUST retain ordering, disconnected segments, direction, speed,
  duration, straight/curved geometry, open/closed contours, intersections and confidence.
- **FR-036**: Reconstruction MUST support configurable smoothing, jitter reduction, appropriate
  interpolation and explicit tracking discontinuities; filtering MUST NOT unnecessarily remove
  distinguishing character features or bridge unrelated observations.
- **FR-037**: Raw trajectory, filtered trajectory, reconstructed strokes, rasterized PXR
  representation, recognized identity and canonical glyph MUST be distinguishable; the raw
  trajectory MUST be available for verification/reprocessing during the active recognition
  operation.
- **FR-038**: Reconstruction and recognition MUST accommodate alternative valid stroke
  orders/directions and multiple components without requiring every learner to reproduce a single
  template sequence.

#### Character recognition — Principle IX

- **FR-039**: The recognition engine MUST consume actual reconstructed PXR and relevant
  stroke/temporal evidence through replaceable algorithm interfaces.
- **FR-040**: The engine MUST permit investigation and implementation of pixel matrix comparison,
  binary image analysis, connected components, contours, boundary analysis, shape descriptors,
  skeletonization, stroke geometry, curvature, intersections, spatial relationships, template
  matching, statistical classification, neural classification and hybrid methods. Selection of the
  production algorithm is deferred to measured planning/prototyping; implementing every candidate
  algorithm is not a release requirement.
- **FR-041**: Recognition MUST support translation/size normalization, aspect-ratio preservation,
  configurable orientation tolerance and stroke-thickness normalization while retaining
  distinguishing features.
- **FR-042**: Recognition MUST handle handwriting variability, incomplete symbols and similar-looking
  candidates, returning ranked candidates and confidence with an explicit unknown/uncertain
  outcome.
- **FR-043**: The system MUST support deterministic mathematical recognition where practical;
  validated ML MAY supplement it. Production methods MUST be evaluated on representative
  real-world evidence.
- **FR-044**: Inadequate confidence MUST result in supportive correction, waiting for more input or
  retry; the engine MUST NOT force every drawing into a known class.
- **FR-045**: Free, guided and tracing modes MUST recognize actual drawings; an expected lesson
  answer MUST NOT override contradictory recognition evidence.

#### Universal language and script contracts — Principles X, XXIV

- **FR-046**: The system MUST distinguish language, locale, writing system, script, character,
  grapheme, glyph, diacritic, character combination, numerical symbol, direction, pronunciation and
  educational association.
- **FR-047**: Unicode MUST represent standard text wherever applicable; logical character identities
  MUST support multiple code points, combining marks, ligatures, conjuncts and contextual glyphs.
- **FR-048**: Extension contracts MUST accommodate alphabetic systems, abugidas, abjads, syllabaries
  and logographic systems, with left-to-right, right-to-left and vertical direction metadata and
  script-specific recognition/rendering capabilities.
- **FR-049**: Language packs, script definitions, recognition profiles and educational content MUST
  be independently extensible without rewriting camera acquisition, PXR, stroke reconstruction or
  the core learning workflow. A new pack MAY supply script-specific algorithms and rendering.
- **FR-050**: Future extensions MUST preserve PXR semantics, native application commitment, privacy
  and existing language behavior; non-initial language implementations are not required at
  release.

#### English learning — Principle XI

- **FR-051**: The system MUST support all 26 uppercase and 26 lowercase English letters, printed
  handwritten variations and common age-appropriate single- and multi-stroke forms.
- **FR-052**: The English package MUST provide letter names, appropriate introductory phonetic
  sounds, reviewed example words, spoken examples and animated associations for every supported
  letter.
- **FR-053**: English examples MUST be data-driven and support multiple alternatives per letter;
  letter names MUST remain distinct from context-dependent phonetic sounds. Representative
  associations include A/Apple, B/Ball, C/Cat, D/Dog, E/Elephant and F/Fish.

#### Hindi and Devanagari — Principle XII

- **FR-054**: The first Hindi package MUST cover an explicitly documented, educator-reviewed
  introductory inventory including independent vowels (स्वर), consonants (व्यंजन), dependent vowel
  signs (मात्राएँ), common consonant-vowel combinations, common introductory conjuncts, anusvara,
  chandrabindu, visarga, relevant introductory signs and Devanagari numerals.
- **FR-055**: Recognition MUST account for शिरोरेखा, signs above/below/before/after consonants,
  disconnected and connected strokes, multi-component spatial structure, composition, visually
  similar characters and alternative valid stroke orders.
- **FR-056**: Hindi display MUST use appropriate Devanagari fonts and complex-script shaping;
  identity, grapheme composition and glyph rendering MUST NOT be conflated.
- **FR-057**: Each supported Hindi educational character/combination MUST have reviewed
  pronunciation and educational association data. Examples include अ से अनार, आ से आम, इ से इमली,
  ई से ईख, उ से उल्लू, क से कबूतर, ख से खरगोश, ग से गमला, च से चम्मच and म से मछली.
- **FR-058**: The Hindi module MUST be a genuine script-aware recognition implementation, not merely
  translated English teaching content.

#### Numbers and mathematical learning — Principle XIII

- **FR-059**: The system MUST recognize and teach all 101 whole-number values from 0 through 100
  inclusive, with Western Arabic digits 0–9 and Devanagari digits ०–९.
- **FR-060**: Recognition MUST support single-digit, two-digit and three-digit (100/१००) values,
  sequential digit entry, multi-stroke digits, grouping, segmentation and explicit completion of
  the full number.
- **FR-061**: The system MUST preserve the recognized textual numeral/script separately from numeric
  value; 15 and १५ map to 15, and 100 and १०० map to 100.
- **FR-062**: Numerical feedback MUST include reviewed number names and pronunciation in the selected
  language, counting, quantity visualization, object examples, grouping, introductory place value
  and comparison of written numeral with quantity.
- **FR-063**: Animated countable objects MUST correspond exactly to the recognized value, including
  zero and 100; grouped animations MUST preserve total quantity and clearly represent what is
  being counted.
- **FR-064**: Unsupported/out-of-range numbers MUST be explicitly rejected or handled as uncertain
  without silently changing values. Future mathematical operations MUST be possible without
  redesigning numerical recognition, but are outside the initial scope.

#### Speech and educational audio — Principle XIV

- **FR-065**: Every successfully recognized educational character or number MUST have an appropriate
  audible learning response, including native pronunciation, character names and sounds where
  appropriate, number names, reviewed example words/phrases, encouragement and instructions.
- **FR-066**: Speech MUST support replay, configurable speed and volume, and language-specific voice
  selection; playback MUST be coordinated to avoid uncontrolled overlaps.
- **FR-067**: Core English and Hindi audio MUST be available offline through local text-to-speech or
  validated prerecorded audio; downloadable voices or authorized providers MAY supplement offline
  coverage.
- **FR-068**: Speech providers MUST be replaceable without modifying recognition; pronunciation MUST
  be validated for the intended language and locale.

#### Animation and visualization — Principle XV

- **FR-069**: Successful recognition MUST trigger an appropriate educational animation/visual
  experience associated with the actual recognized symbol or value.
- **FR-070**: The animation capability MUST support animated letters/numbers, associated objects,
  counting, formation and stroke-order demonstrations, transitions, positive reinforcement,
  visual/spoken instructions and replay.
- **FR-071**: Educational animation MUST remain independent of camera and recognition internals.
  Assets MUST be reusable and SHOULD support parameters such as count, colour, dimensions,
  orientation, movement, timing and position.
- **FR-072**: The child MUST be able to compare the original drawing with the canonical symbol during
  feedback. Native graphics, raster/vector/PXR-derived assets, procedural/particle animation,
  authored animation and supported video MAY be used subject to platform verification.

#### Structured educational content — Principle XVI, §4.7

- **FR-073**: Versioned content packages MUST contain language/script/character identifiers, Unicode
  forms, names, sounds, pronunciation, example words/phrases, numeric values, associated objects,
  audio/animation references, difficulty, drawing demonstrations and locale variants as
  applicable.
- **FR-074**: Content MUST support multiple examples per character and number; educators MUST be
  able to update educational material without recognition or UI handler changes.
- **FR-075**: Packages MUST be validated before activation for completeness, identifier consistency,
  correct quantity and educational associations, compatible fonts/assets and required offline
  coverage.
- **FR-076**: All introductory material MUST receive age/language-appropriate review; speech MUST be
  validated by competent speakers or educators; assets/fonts MUST have documented licensing,
  ownership and redistribution rights.
- **FR-077**: Ordinary learning sessions MUST NOT present unreviewed generated educational
  explanations; incorrect quantities, associations or pronunciations are defects.

#### Parent controls, learning modes and accessibility — Principles XVII, XVIII, XXIII

- **FR-078**: The learner experience MUST be intuitive, age-appropriate, friendly, visually engaging
  and accessible; uncertain attempts MUST receive encouraging, non-shaming feedback.
- **FR-079**: Parent-assisted configuration MUST include language, learning mode, difficulty,
  camera, active learner, writing area, gesture sensitivity, recognition tolerance, speech volume,
  session duration, animation preferences and privacy settings.
- **FR-080**: The application MUST provide Free Writing, Guided Learning, Alphabet Learning, Number
  Learning, Tracing and Parent-Assisted modes, with actual recognition in each relevant mode.
- **FR-081**: Free Writing MUST allow supported independent character/number input; Guided Learning
  MUST demonstrate a target and evaluate actual attempts; Tracing MUST display an outline
  separately from the child's trace.
- **FR-082**: Alphabet/Number modes MUST provide their appropriate language and numeric learning
  inventory; Parent-Assisted Mode MUST permit exercise selection and assisted interaction without
  accidental parent-stroke attribution.
- **FR-083**: Pause and session termination MUST be accessible from every learning screen and MUST
  be clearly distinguishable from each other. (Immediate camera stop is required by FR-086.)
- **FR-084**: The application MUST provide adjustable writing-area calibration and gesture
  sensitivity, accommodating reasonable variation in height, hand size, speed, scale, handedness,
  stroke direction/order, movement precision and sustained-gesture ability.
- **FR-085**: Large readable text, high-contrast graphics and essential information available
  without exclusive reliance on colour/audio MUST be provided; hazardous flashing and physically
  demanding or unsafe movement requirements MUST be avoided. Reduced motion SHOULD be supported.

#### Privacy, security and offline operation — Principles XIX, XXII

- **FR-086**: Camera activation MUST require appropriate authorization and have a visible
  active-capture indicator; parent camera-stop control MUST terminate acquisition immediately. The
  microphone MUST be disabled unless separately authorized and genuinely needed.
- **FR-087**: By default, camera processing MUST remain on the TV or authorized local companion;
  children's video, photos, complete frame histories and voice recordings MUST NOT be retained, and
  camera frames MUST NOT be uploaded to cloud services.
- **FR-088**: By default, the application MUST NOT perform persistent facial identification, create
  biometric identity databases, use children's camera data to train external models, engage in
  behavioral advertising or sell/disclose children's personal information.
- **FR-089**: Temporary PXR buffers and hand-tracking/trajectory information MUST be released once
  no longer necessary; default diagnostics MUST NOT persist images, raw frames, identifying
  biometrics or sensitive movement histories.
- **FR-090**: Any optional diagnostic collection involving a child MUST have separate justification,
  appropriate consent, minimization, security and explicit retention/deletion rules; it MUST NOT be
  silently enabled by ordinary camera authorization.
- **FR-091**: TV-to-companion communication MUST be authenticated and appropriately secured; no
  unauthenticated camera stream endpoints are permitted. Failed authorization or a lost secure
  connection MUST NOT trigger insecure fallback.
- **FR-092**: Applicable child privacy, data protection and television distribution requirements
  MUST be assessed before public release; jurisdiction-specific compliance remains a separate
  release review.
- **FR-093**: Core camera acquisition, live video, finger tracking, air writing, PXR, reconstruction,
  English/Hindi recognition, number recognition, educational examples, core animations and audible
  feedback MUST work without public internet. A local network MAY be needed for a companion
  device.
- **FR-094**: Optional updates and internet services MUST NOT become dependencies for ordinary core
  learning; loss of public internet MUST NOT make the core experience unusable.

#### Diagnostics, lifecycle and reliability — Principles IV, XX, XXI, §4.6

- **FR-095**: The system MUST support asynchronous acquisition, cancellation, recovery, non-blocking
  rendering and bounded frame processing under sustained workload; parallel analysis and hardware
  acceleration MAY be used where supported.
- **FR-096**: The system MUST support buffer pooling/reuse, efficient binary PXR, configurable frame
  sampling, region-of-interest processing and controlled frame dropping; no unbounded PXR frame
  history or repetitive full-frame hexadecimal serialization is permitted.
- **FR-097**: Privacy-preserving diagnostics MUST cover initialization/capabilities, acquisition
  rates, frame/PXR latency, tracking performance, state transitions, stroke reconstruction,
  recognition candidates/confidence, audio, animation, CPU/memory, dropped frames, network
  interruptions and recoverable errors.
- **FR-098**: The system MUST release platform and processing resources appropriately on
  cancellation, camera switch, session termination and application lifecycle changes, and offer
  safe recovery from camera/network failures.
- **FR-099**: Logical responsibilities MUST be independently testable/replaceable, with dependencies
  toward stable domain abstractions and no circular dependencies. Platform-independent modules
  SHOULD be reusable libraries; a modular monolith is preferred except where physical
  capture/runtime constraints justify companion deployment.
- **FR-100**: Production implementation MUST use genuine camera observations, PXR processing,
  writing reconstruction, recognition and actual feedback. Mock sources, synthetic trajectories and
  simulators are restricted to clearly labeled development/testing and cannot satisfy
  physical-hardware gates.

### Non-Functional Requirements

| ID | Requirement | Acceptance evidence |
|----|-------------|---------------------|
| NFR-001 | Reference camera acquisition target: at least 720p at 30 FPS. | Measured negotiated and delivered frame mode on declared reference hardware. |
| NFR-002 | Writing overlay rendering target: at least 30 FPS; 60 FPS preferred for the drawing surface. | Measured actual presentation rate during representative writing. |
| NFR-003 | Tracking target: at least 20 fingertip updates per second. | Measured valid tracking updates during visible writing, with missing/invalid updates separately reported. |
| NFR-004 | End-to-end writing feedback latency below 150 ms at p95; below 75 ms preferred. | Timestamped capture-to-visible-trail measurements on physical hardware, including companion transfer if used. |
| NFR-005 | Completed-character recognition within 500 ms at p95. | Measured from committed completion event to available classification outcome; completion dwell separately recorded. |
| NFR-006 | Initial educational audio or animation feedback within 1 second of confirmed recognition. | Measured from accepted result to actual audible or visible feedback onset. |
| NFR-007 | Continuous operation for at least 60 minutes without uncontrolled memory growth. Initial acceptance threshold (revisable under DEP-009): after a 10-minute warm-up, steady-state growth ≤ 5 MB/hour (managed heap + process RSS) and queues always within their configured bounds (research.md R12). | Resource trend, queue occupancy, errors and session responsiveness on physical reference hardware; baseline, warm-up and steady state reported. |
| NFR-008 | Pursue at least 95% top-candidate recognition accuracy for supported English, Hindi introductory symbols and numerals on representative held-out data. | Separate per-language, per-script and category evaluations, with per-character breakdown and rejection metrics. Constitutional SHOULD target, not an existing result. |
| NFR-009 | Exact PXR preservation of decoded RGB/RGBA pixels, with deterministic codec behavior and existing lossless compression. | Pixel-by-pixel equality and deterministic encode/decode tests; no claim of restoring upstream losses. |
| NFR-010 | Default local processing, no unauthorized capture or retained prohibited personal data, and secure companion access. | Permission tests, inspection of persisted data and traffic, attempted unauthorized access, plus cleanup evidence. |
| NFR-011 | All core features operate without public internet access; local LAN permitted. | Full offline test with actual hardware, both initial languages and both numeral scripts. |
| NFR-012 | Native TV experience compatible with the actual selected TV profile/CPU/runtime. | Physical installation and lifecycle test, capability matrix and dependency compatibility record. |
| NFR-013 | Accessible, age-appropriate and safe UI; alternatives to unavailable gestures; no hazardous flashing. | Accessibility/usability review, alternative interaction test, educational review. Reduced motion preferred. |
| NFR-014 | Maintainable, modular, replaceable and testable core; no circular dependencies or unnecessary service proliferation. | Architecture/dependency review and automated core tests without running a TV UI. |
| NFR-015 | All third-party dependencies evaluated for platform and CPU compatibility, runtime, memory, licensing/redistribution, offline use, security and maintainability. | Dependency register and validation evidence before release. |
| NFR-016 | All constitutional performance targets MUST be measured on declared physical hardware and configurations; infeasible targets MUST be supported by measurements and reviewed, not silently removed. | Reviewed benchmark report and documented owner-approved deviation if required. |

The latency measurement boundaries above are proposed operational definitions for the
constitution's targets, not measured results. The plan shall define instrumentation, sample
counts, workload, lighting/camera placement, reference hardware, timing synchronization and the
memory-growth assessment before benchmarking.

### Processing and Lifecycle Contracts

#### Recognition pipeline (constitution §3.4)

Stages may be fused or parallelized when contracts and observable results remain intact. The
completion state machine governs when classification becomes a committed educational result.

1. Camera frame acquisition.
2. Video decoding and pixel normalization.
3. PXR frame representation.
4. Region-of-interest determination.
5. Hand detection.
6. Index fingertip localization.
7. Active learner association.
8. Writing-state determination.
9. Temporal trajectory acquisition.
10. Stroke reconstruction.
11. PXR character rasterization.
12. Character normalization.
13. Script-aware feature extraction.
14. Character or digit classification.
15. Confidence evaluation.
16. Character or number completion.
17. Educational knowledge lookup.
18. Speech and animation generation.
19. Educational feedback.
20. Preparation for the next learning interaction.

Provisional candidate analysis, if used, shall not issue final educational feedback before
completion and accepted recognition. For number mode, completion applies to the full digit
sequence, not just individual digits.

#### Coordinate system contract (constitution §3.3)

Document mappings among camera sensor, decoded frame, PXR matrix, normalized tracking, writing
canvas and display coordinates; allow optional future 3D world coordinates. Maintain consistent
crop, aspect, scale, orientation, mirror and region mappings. A monocular camera may project onto
a 2D writing plane; no unsupported absolute depth accuracy claim is permitted. Calibration must
define the active writing region and how intended writing orientation is preserved across
preview modes. Verify with known points, mirrored/unmirrored displays and actual air-written
symbols.

#### Air-writing state machine (constitution §3.5)

The constitution's representative states are retained; the transitions below express expected
behavior rather than prescribing an exact enumeration or threading architecture.

| State or state group | Event / next behavior |
|----------------------|-----------------------|
| Uninitialized → Camera initialization | Authorized session start; query and initialize selected capture path. |
| Camera ready → Waiting for learner → Learner calibration | Select active learner and validate writing region. |
| Waiting for writing gesture → Tracking fingertip | Observe selected hand; do not draw until virtual-pen activation. |
| Stroke in progress | Accept valid observed drawing points and update visible trail; stop action ends stroke. |
| Stroke suspended | Tracking loss/occlusion or interruption; preserve existing segments, do not invent continuity; resume only after valid association and writing state. |
| Stroke completed → Waiting for additional strokes | Permit disconnected parts, matras, headline or remaining digits; undo/clear/cancel supported. |
| Character completion evaluation | Evaluate configured completion condition for current mode; if incomplete, wait for further input. |
| Character recognition / Number recognition | Evaluate the committed attempt with PXR plus temporal evidence, rank candidates and determine acceptance. |
| Recognition uncertain | Supportive retry or additional-input request; do not issue a false definitive lesson result. |
| Recognition successful → Educational feedback | Resolve reviewed association and play actual speech/animation. |
| Waiting for next interaction | Retain current drawing for comparison until next action; then clear/release attempt resources as appropriate. |
| Paused | Stop accepting drawing input; apply documented authorized capture behavior and truthful indicator. |
| Recoverable error | Suspend affected activity; report reason; recover only via a valid provider/authorization path. |
| Session terminated | Stop capture, invalidate pending work, release temporary resources. |

**Invariant**: Ending a stroke does not necessarily complete a character or number. Preview
changes, invalid tracking, canceled attempts and unrelated people must not trigger artificial
handwriting or stale feedback. Exact gestures and timing thresholds are planning decisions
requiring physical tests.

#### Logical module boundaries (constitution Principle XXI)

Preserve the constitution's 26 logical modules; do not infer that each requires a separate
service or project. The plan may group them into reusable libraries and native platform adapters.

| Responsibility | Required logical modules |
|----------------|--------------------------|
| Pixel core | PXR Core Library; PXR Codec and Pixel Processing Library. |
| Acquisition | Camera Acquisition Abstraction; Webcam Provider; DSLR and Digital Camera Provider; Companion Camera Service. |
| Real-world observations | Frame Processing Engine; Hand Detection Engine; Index Finger Tracking Engine; Gesture Recognition Engine. |
| Air writing | Air Writing State Machine; Stroke Reconstruction Engine; Character Rasterization Engine. |
| Recognition and scripts | Character Recognition Engine; Numerical Recognition Engine; Script and Language Framework; English Language Package; Hindi Language Package. |
| Educational response | Educational Knowledge Engine; Speech Engine; Educational Animation Engine. |
| Product/session | Learning Session Engine; Parent Configuration Module; Privacy and Security Module; Diagnostics and Performance Module; Tizen.NUI Presentation Application. |

The companion may host acquisition or necessary local processing when TV limitations require it,
but the primary educational UI remains the native TV application. No platform-specific dependency
may leak unnecessarily into the reusable domain abstractions.

### Key Entities *(include if feature involves data)*

Logical domain representations from constitution §3.2, expanded only to make required behaviors
testable. They are not database tables or class prescriptions. Sensitive session data is
transient by default.

- **Camera Device**: Provider/device reference, category, connection and availability; not a
  persistent identity of a person.
- **Camera Capabilities**: Supported capture modes, formats, frame rates, dimensions, controls,
  privileges and capture path.
- **Captured Video Frame**: Frame sequence/time, decoded pixel buffer, format, dimensions,
  orientation and resource ownership/lifetime.
- **PXR Pixel Matrix**: Width, height, colour format, pixel ordering, canonical binary pixels and
  authoritative PXR format/version.
- **Pixel Region of Interest**: Bounds/mask and mapping to the originating frame/matrix.
- **Hand Landmarks**: Observed hand geometry, handedness where available, observation timestamp and
  confidence.
- **Fingertip Position**: Index fingertip coordinates, coordinate system, observation time,
  confidence and transient active-learner association.
- **Timestamped Trajectory Point**: Position, time, confidence, drawing state, discontinuity marker
  and raw/filtered provenance.
- **Writing Stroke**: Ordered points, start/end, segment boundaries and derived geometry; no
  implicit bridge across unrelated observations.
- **Stroke Collection**: Ordered strokes, attempt reference, completion status, editing/undo state.
- **Character Canvas**: Reconstructed PXR matrix, stroke reference, extent, normalization/coordinate
  mapping and derived masks.
- **Recognition Candidate**: Candidate symbol or sequence, confidence/score, script profile and
  evidence provenance.
- **Recognition Confidence**: Score semantics, confidence/rejection decision and applicable
  recognition profile; not necessarily a calibrated probability.
- **Recognized Character**: Language/script context, symbol identity, Unicode sequence,
  grapheme/glyph reference and accepted candidate.
- **Recognized Number**: Observed textual digits/script, ordered digit identities, normalized
  numeric value and acceptance status.
- **Script Definition**: Script ID, character/grapheme inventory, composition, direction,
  rendering/recognition extension rules.
- **Language Definition**: Language and locale IDs, supported scripts, pronunciation and education
  context.
- **Language Pack**: Versioned script, recognition, content, fonts and audio/animation asset
  references with validation state.
- **Educational Association**: Recognized symbol/value reference, reviewed word/phrase, object,
  locale, difficulty and associated feedback references.
- **Animation Definition**: Reusable visual behavior, supported parameters, object quantity, assets
  and accessibility variant where applicable.
- **Speech Definition**: Reviewed spoken text/audio reference, language/locale, voice and playback
  metadata.
- **Learning Session**: Transient session/attempt state, selected language/mode, active learner
  selection, settings and current feedback.
- **Device Capability Profile**: TV model/firmware, SDK/runtime/CPU, camera configuration, supported
  capabilities and verification evidence.
- **Parent Configuration**: Language, mode, difficulty, camera, learner, calibration, sensitivities,
  tolerance, speech, duration, animation and privacy preferences.

**Relationships and invariants**: A frame may expose multiple regions, hands and observations;
only the selected learner's authorized drawing observations feed a stroke. An attempt contains
ordered strokes and a derived character canvas, with traceable source transformations. A
recognition result may resolve one supported logical character or a complete numeral;
identity/value selects reviewed educational associations, speech and animation. Recognition
evidence and educational content remain separate. Default diagnostics and persisted settings must
never become a historical child-identification or raw-movement repository.

## Success Criteria *(mandatory)*

### Measurable Outcomes

- **SC-001**: A native TV application is installed and runs on at least one declared supported
  physical Samsung TV configuration. *(Gate C and capability record.)*
- **SC-002**: At least one validated webcam and one validated DSLR or equivalent digital-camera
  capture configuration deliver actual live pixels. *(Gate A, evidence for both configurations.)*
- **SC-003**: 100% of decoded RGB/RGBA pixel values survive PXR round trip exactly; identical
  supported inputs produce identical codec outputs. *(Gate B, equality/codec tests.)*
- **SC-004**: The active learner's actual air-writing trail is visible and correctly aligned in
  mirrored and non-mirrored modes; pen-up and tracking interruptions create zero phantom lines.
  *(Gate D, coordinate and physical interaction scenarios.)*
- **SC-005**: All 52 English letter identities have recognition support and reviewed educational
  content, with representative physical recognition evidence. *(Gate E; inventory and per-symbol
  evaluation.)*
- **SC-006**: All entries in the reviewed introductory Hindi inventory have genuine recognition
  support, proper script rendering and reviewed feedback. *(Gate F; inventory, composition and
  per-symbol evaluation.)*
- **SC-007**: All 101 values 0–100 are represented and supported in both numeral scripts;
  multi-digit recognition and 100/१०० are physically demonstrated. *(Gate G; full numeric inventory
  and segmentation tests, representative real writing evaluation.)*
- **SC-008**: Every supported value has correct count/quantity feedback; automated count checks
  cover all values 0–100 and verify grouping totals, with physical rendering checks.
  *(Content/animation tests.)*
- **SC-009**: Every supported educational symbol/value has approved offline audio and core visual
  feedback in the applicable language, with controlled replay and pronunciation review. *(Gate H,
  content completeness and audiovisual tests.)*
- **SC-010**: All six learning modes and parent settings function, including an alternative to the
  default writing gesture. *(US8 acceptance tests on target TV.)*
- **SC-011**: Full core workflows work without public internet, and unauthorized capture/companion
  access and prohibited default retention are prevented. *(Gate I, offline/privacy/security
  tests.)*
- **SC-012**: The performance targets of NFR-001–007 are achieved, or measured infeasibility is
  documented and constitutionally reviewed; actual results and preferred-target status are
  reported. *(Gate I, reference-hardware benchmark and review.)*
- **SC-013**: At least 95% top-candidate accuracy is pursued per constitutional recognition category
  on representative held-out data; actual per-symbol and per-category outcomes, false
  acceptance/rejection and unknown rejection are reported. *(NFR-008, recognition evaluation
  report; no averaging away failures.)*
- **SC-014**: A reviewed content change and an isolated script extension can be validated without
  rewriting generic camera, PXR, stroke or learning workflow modules; English/Hindi regressions
  pass. *(US10, extension/dependency tests.)*
- **SC-015**: No core production objective is satisfied only through mock/synthetic camera,
  coordinates, fixed answers, fake playback or emulator-only physical validation. *(Release audit
  against constitution §4.5; all gates A–I reviewed.)*

### Recognition Evaluation Protocol

- Use documented, representative, appropriately authorized real-world writing data with held-out
  evaluation; separate evaluation from training/template tuning, preferably by writer to avoid
  leakage. Synthetic/recorded fixtures support deterministic tests but are not sole evidence of
  real-world accuracy.
- Cover different writers, speeds, handedness, scale, stroke orders, lighting, backgrounds, camera
  positions, multiple people, occlusion, incomplete/unsupported/ambiguous drawings, incidental
  movement and interruptions.
- Report per-character, per-language, per-script and numeric accuracy; top-candidate accuracy;
  false acceptance and false rejection; unknown-character rejection; tracking reliability; and
  recognition latency. Separate single-digit from full-number recognition, and Western Arabic from
  Devanagari numerals.
- Report counts and denominators for each metric, including unknown/invalid attempts. Define
  top-candidate accuracy separately from accepted-result accuracy so rejection does not
  artificially inflate accuracy. Report thresholds and test conditions.
- Review accuracy/rejection trade-offs, weak individual symbols and any missed targets with the
  project owner. The 95% target is a SHOULD, not permission to report unsupported performance or
  force classifications.
- Dataset collection, consent, retention and access must obey Principle XIX. Default production
  sessions must not become training-data collection sessions.

### Mandatory Feasibility Gates and Release Verification

All gates are required before commitment to full-scale development (constitution §4.2). Gates A–D
(camera, PXR, native rendering, tracking) are the **feasibility checkpoint**: they must pass on
physical hardware, or have an owner-approved, documented failure review, before recognition,
language, number, feedback and mode work proceeds beyond prototypes. Gates E–H are first
demonstrated by representative-subset prototypes and then in full before release. Early
prototypes may demonstrate representative subsets; the final release must satisfy the complete
requirements. A failed gate triggers documented investigation and architectural review;
simulation is not evidence of a passed physical gate.

| Gate | Required demonstration | Requirements / evidence |
|------|------------------------|-------------------------|
| A — Physical Camera Acquisition | Real frames from at least one supported webcam and one supported DSLR/digital-camera configuration. | FR-008–015; SC-002; actual configuration and capture evidence. |
| B — PXR Integration | Conversion of decoded camera pixels into the existing PXR format with verified pixel equality. | FR-001–007; NFR-009; SC-003; authoritative PXR codec/spec and equality results. |
| C — Tizen.NUI Live Rendering | Actual camera preview or supported local stream in the deployed native application on a physical Samsung TV. | FR-016–022; NFR-012; SC-001; physical deployment evidence. |
| D — Real-Time Finger Tracking | Actual index fingertip tracking and spatially aligned writing trail. | FR-023–038; SC-004; physical observation and latency measurements. |
| E — English Recognition | Actual recognition of representative single-stroke, multi-stroke and visually similar English symbols. | FR-039–045, FR-051–053; SC-005. |
| F — Hindi Recognition | Actual recognition of representative Devanagari vowels, consonants, vowel signs and multi-component symbols. | FR-054–058; SC-006; correct rendering and educator inventory. |
| G — Numerical Recognition | Actual recognition of single-digit, two-digit and 100 values, with both scripts addressed in release verification. | FR-059–064; SC-007–008. |
| H — Educational Feedback | Actual language-specific speech and animations corresponding to recognized identities/values. | FR-065–077; SC-009; content/pronunciation/count checks. |
| I — Child Privacy and Performance | Data minimization, authorization, secure companion communication, memory stability and responsiveness verified on target hardware. | FR-086–098; NFR-001–016 as applicable; SC-011–013. |

**Gate status**: A–I are NOT RUN. This specification makes no hardware, runtime, camera, PXR
conformance, performance or recognition claim.

### Required Testing Matrix (constitution §4.3)

| Test group | Mandatory categories | Verification mode |
|------------|----------------------|-------------------|
| Pixel core | PXR encoding/decoding, pixel equality, lossless compression. | Automated unit/property/round-trip tests against the authoritative contract. |
| Acquisition | Camera-provider contracts, disconnection, network interruption. | Automated contract/fault tests plus real hardware and authenticated local connection. |
| Display | Coordinate transformations, video mirroring, physical TV integration. | Automated transform tests plus physical overlay/compositing verification. |
| Observation | Fingertip tracking, gesture recognition. | Deterministic fixtures plus appropriately authorized real-world tests. |
| Writing | State transitions, stroke reconstruction, multi-stroke characters, character normalization. | Automated state/trajectory/PXR canvas tests plus actual writing attempts. |
| Language | English recognition, Hindi recognition, Devanagari composition. | Automated inventory and recognition tests plus representative held-out real-world evaluation. |
| Numeric | Numerical recognition, multi-digit segmentation, number range validation. | Automated all-value/edge tests and physical examples for both scripts. |
| Education | Educational content, pronunciation verification, animation object-count verification. | Automated completeness/count tests and human speaker/educator review; actual playback. |
| Privacy | Privacy and permission tests. | Automated access/cleanup checks plus runtime storage/network/authorization inspection. |
| Performance | Performance and memory tests. | Physical hardware benchmark, sustained operation and overload recovery. |

Automated testing is mandatory for critical computational components, not optional. Human review
and physical hardware tests complement automation. Feature acceptance requires evidence, not mere
presence of test files. Tests for recognized educational results must verify the association
with actual identity/value rather than lesson prompts.

## Assumptions

- An authorized guardian can configure the camera and learner.
- The learner's hand is visible enough for the declared operating conditions.
- A suitable physical TV and capture configuration can be obtained.
- The project documents limitations rather than guaranteeing all cameras or all handwriting
  conditions.
- No device/API availability or recognition accuracy has been verified in authoring this
  specification.

### Dependencies and Open Planning Decisions

The constitution's Sync Impact Report records two unresolved inputs (DEP-001, DEP-002). They are
deliberately not invented here.

| ID | Dependency / decision | Impact and resolution gate |
|----|-----------------------|----------------------------|
| DEP-001 | Authoritative PXR specification location/version and reference codec/test vectors are not provided (`TODO(PXR_SPEC_LOCATION)`). | Blocking for definitive encoding/decoding, compression and Gate B. Obtain the existing contract, verify its version and build conformance tests. Do not infer PXR syntax or redefine it. |
| DEP-002 | Physical reference hardware (TV model, firmware, platform API level, supported runtime/CPU, webcam, DSLR/capture configuration, companion hardware if needed) is unspecified (`TODO(REFERENCE_HARDWARE)`). | Blocking for Gates A/C and physical performance/compatibility claims. Verify with physical units and publish capability matrix. |
| DEP-003 | Exact educator-approved introductory Hindi grapheme/sign/conjunct inventory and pronunciation examples. | Resolve before defining Hindi completeness and held-out test labels. Retain all required categories; no silent reduction to vowels/consonants only. |
| DEP-004 | Direct camera API support, privilege requirements, frame pixel access and supported overlay/audio mechanisms on the declared TV. | Gate A/C proof; use a supported authenticated local companion if needed. No assumption that mobile-profile camera APIs work on TV. |
| DEP-005 | Tracking and recognition approach, model availability/runtime/licensing, confidence calibration, unknown rejection and per-script normalization. | Select through measured prototypes and representative held-out testing; no hardcoded lesson-answer shortcut. |
| DEP-006 | Virtual-pen gesture, alternative controls, writing-plane calibration, mirror conventions, multi-stroke/number completion timing and pause/camera behavior. | Resolve during planning and usability/hardware validation. All required observable interactions must remain achievable. |
| DEP-007 | Validated speech assets/providers, language-specific voices, compatible fonts, audio speed controls and licensed animations. | Complete content inventory, pronunciation review and offline Gate H. |
| DEP-008 | Authorized evaluation participants/data, consent process, held-out evaluation protocol and privacy-compliant diagnostic policies. | Resolve before collecting any child-specific diagnostic or evaluation data; release review under Principle XIX. |
| DEP-009 | Benchmark instrumentation, reference workloads, sample sizes, memory acceptance interpretation and recognition/rejection thresholds. | Resolve before formal measurement; preserve source targets and report failures. |
| DEP-010 | Handling of mixed numeral scripts and leading zeros; free-writing symbol disambiguation and supported character boundaries. | Define/test mode-specific behavior without changing recognized values or violating the 0–100 contract. No additional language inventory implied. |
| DEP-011 | Target distribution jurisdictions, applicable child privacy/data protection and Samsung distribution policies. | Assess before public release; this specification is not legal or platform certification. |

### Scope Boundaries

**In scope — initial production release**:

- Native deployable Samsung TV application; compatible runtime; validated webcam and DSLR or
  equivalent camera paths; optional authenticated local companion as needed.
- Real camera preview and configurable display modes, index tracking, virtual pen, actual live
  writing overlay, PXR pixel/trajectory reconstruction and genuine recognition.
- English A–Z/a–z, reviewed introductory Hindi Devanagari inventory, all numbers 0–100, Western
  Arabic and Devanagari numeral scripts, language-appropriate speech and educational animations.
- All six learning modes, parent controls, learner selection, alternative accessible interaction,
  offline learning, privacy/security, recovery, diagnostics, camera/TV capability records,
  automated and physical testing.
- Extension contracts for global writing systems, script-specific recognition/rendering and new
  language/content packages; all physical feasibility gates and constitutional governance checks.

**Out of scope — initial production release**:

- Production language packs beyond English and Hindi; exhaustive support of every writing system;
  advanced Hindi vocabulary/word/sentence recognition beyond the reviewed introductory inventory.
- Word writing, spelling, sentence formation, vocabulary expansion, advanced arithmetic and
  mathematical expressions, geometric drawing and additional subjects.
- Mandatory depth cameras, multiple simultaneous cameras, precise monocular 3D reconstruction,
  alternative TV platforms, or pronunciation providers beyond what initial coverage requires.
- Mandatory implementation of every candidate recognition algorithm, cloud dependency, face
  identity recognition or persistent video recording.
- Unsupported TVs/camera models or unvalidated DSLR connections advertised as compatible.

Out-of-scope items must remain possible through the constitutional extension boundaries, but must
not be implemented at the expense of the mandatory release.

## Constitution Compliance and Traceability

| Principle / section | Covered by requirements and verification |
|---------------------|------------------------------------------|
| I — PXR-First (NON-NEGOTIABLE) | FR-001–007, NFR-009, US3, SC-003, Gate B |
| II — Real-World Camera Input | FR-008–012, US1, SC-002, Gate A |
| III — Tizen.NUI/.NET (NON-NEGOTIABLE) | FR-016–017, FR-099, NFR-012/015, US1, Gate C |
| IV — Platform Capability Verification | FR-013–015, FR-095–098, NFR-016, US11, Gates A/C/I |
| V — Real-Time Video/Feedback | FR-018–022, NFR-002/004, US2, Gate D |
| VI — Hand/Index Finger Tracking | FR-023–027, NFR-003, US2, Gate D |
| VII — Virtual Pen/Air Writing | FR-028–033, US2/6/8, state machine contract |
| VIII — Temporal Stroke Reconstruction | FR-034–038, US2/3, pipeline and state machine contracts |
| IX — Algorithmic Recognition (NON-NEGOTIABLE) | FR-039–045, NFR-008, US3, Gates E/F/G |
| X — Language Independence | FR-046–050, US10, SC-014 |
| XI — English | FR-051–053, US4, SC-005, Gate E |
| XII — Hindi/Devanagari | FR-054–058, US5, SC-006, Gate F |
| XIII — Numerical Learning | FR-059–064, US6, SC-007/008, Gate G |
| XIV — Speech | FR-065–068, US7, SC-009, Gate H |
| XV — Animation | FR-069–072, US7, SC-008/009, Gate H |
| XVI — Structured Educational Knowledge | FR-073–077, US10, SC-009/014 |
| XVII — Child/Parent Experience | FR-078–079, FR-083, US8/9 |
| XVIII — Learning Modes | FR-080–082, FR-045, US8, SC-010 |
| XIX — Child Privacy (NON-NEGOTIABLE) | FR-086–092, NFR-010, US9, Gate I |
| XX — Performance | FR-095–096, NFR-001–007/016, US11, Gate I |
| XXI — Modular Architecture | FR-099, NFR-014, module boundaries, SC-014 |
| XXII — Offline First | FR-093–094, NFR-011, US9, SC-011 |
| XXIII — Accessibility | FR-031, FR-084–085, NFR-013, US8 |
| XXIV — Future Extensibility | FR-049–050/064, US10, Scope Boundaries, SC-014 |
| §3.1–3.5 — Technical Constraints | FR-016–017/099, NFR-012/014/015, Key Entities, Processing and Lifecycle Contracts |
| §4.1 — Spec-Driven Development | Specification Governance, plan/task constitution checks |
| §4.2 — Feasibility | Mandatory Feasibility Gates A–I |
| §4.3 — Testing | Required Testing Matrix, mandatory test tasks |
| §4.4 — Recognition Quality | NFR-008, SC-013, Recognition Evaluation Protocol |
| §4.5 — No Substitute Implementations | FR-100, SC-015, Specification Governance |
| §4.6 — Diagnostics | FR-089/097, US11 |
| §4.7 — Educational/Asset Quality | FR-073–077, US7/10 |
| Initial Release Scope | Scope Boundaries, SC-001–015, US1–11 |
| Governance | Specification Governance, constitution v1.0.0 |

## Specification Governance and Handoff

- This feature specification is subordinate to the ratified constitution. It does not amend it,
  change PXR semantics, or approve deviations. All non-negotiable principles remain binding.
- Planning MUST include a constitution check, dependency/capability register, design and testing
  strategy, identified unresolved decisions and required physical feasibility prototypes. No
  feature plan may override a constitutional principle.
- All substantial work MUST have feature specifications, scenarios, acceptance criteria, plans,
  dependencies, constitution checks, implementable tasks and verification criteria. Decompose the
  release into independently verifiable increments without omitting scope.
- `/speckit-plan` should resolve the recorded dependencies, specify the project/runtime boundaries
  and make evidence-based camera, tracking, recognition and content decisions. `/speckit-tasks`
  must schedule automated testing for critical computational modules and all physical gates as
  mandatory tasks.
- Review the Spec Kit plan/spec/tasks templates flagged by the constitution's Sync Impact Report;
  ensure constitution checks, physical validation, privacy and required tests are not optional.
  This specification does not modify those templates.
- Before implementation and feature acceptance, review compliance with all 24 principles, initial
  release scope and applicable gates. Any deviation requires documented justification,
  risk/impact assessment and project-owner approval. An amendment must address technical,
  educational, privacy/security, migration and dependent specification/implementation impact, and
  use the constitution's semantic versioning rules.
- Release evidence MUST distinguish actual implementations from mocks and simulations.
  Hardcoded/random answers, lesson-prompt substitutions, mouse/touch-only writing, static photos in
  place of camera input, fabricated fingertip coordinates/trails, decorative PXR support, fake
  speech/animation events and emulator-only camera claims are prohibited as production
  fulfillment.

**Draft completion note**: All 24 constitutional principles, architecture constraints, required
test categories, nine feasibility gates and initial release scope are mapped. No hardware
validation or implementation is represented as completed. Priorities, measurement definitions,
edge-case acceptance behaviors and illustrative extension tests are specification elaborations,
not constitutional amendments. Resolve DEP-001–011 during clarification/planning at the relevant
gate.
