<!--
Sync Impact Report
==================
Version change: (unratified template) → 1.0.0
Bump rationale: Initial ratification. All template placeholders replaced with project content.

Principles (template placeholder → ratified principle):
  [PRINCIPLE_1_NAME] → I. PXR-First Architecture (NON-NEGOTIABLE)
  [PRINCIPLE_2_NAME] → II. Real-World Camera Input and Hardware Independence
  [PRINCIPLE_3_NAME] → III. Tizen.NUI and .NET Platform Commitment (NON-NEGOTIABLE)
  [PRINCIPLE_4_NAME] → IV. Platform Capability Verification
  [PRINCIPLE_5_NAME] → V. Real-Time Video Acquisition and Visual Feedback
  Added: VI–XXIV (Hand and Index Finger Tracking through Extensibility Without
  Architectural Regression)

Added sections:
  - Project Vision and Mission
  - Architectural and Technical Constraints (replaces [SECTION_2_NAME])
  - Development Workflow and Quality Gates (replaces [SECTION_3_NAME])
  - Initial Release Scope

Removed sections: none

Editorial normalizations (non-semantic):
  - "No dependency MUST be selected merely because..." → "A dependency MUST NOT be
    selected merely because..." (§3.1)
  - "must not require a running television UI" → "MUST NOT require..." (§3.2)
  - "Principle N — Title" headings → Spec Kit "### N. Title" style

Templates requiring review (not modified by this command):
  ⚠ .specify/templates/plan-template.md — "Constitution Check" gate should list the
    non-negotiable principles (I, III, IX, XIX) and Feasibility Gates A–I
  ⚠ .specify/templates/spec-template.md — consider privacy (XIX) and physical-hardware
    validation (IV) prompts in requirements
  ⚠ .specify/templates/tasks-template.md — test categories in §4.3 are mandatory, so
    test tasks are not optional for critical computational components

Follow-up TODOs:
  - TODO(PXR_SPEC_LOCATION): Principle I references "the existing PXR specification".
    It is not in this repository. Record its location and version.
  - TODO(REFERENCE_HARDWARE): §XX performance targets apply to "declared reference
    hardware". No TV model, firmware or camera is declared yet.
-->

# PXR Air Learning Engine Constitution

## Project Vision and Mission

The PXR Air Learning Engine shall be an interactive, camera-driven, touchless educational
software system that enables children to learn written languages, alphabets, characters,
mathematical numerals and elementary numerical concepts through natural physical movements.

The system shall enable a child standing in front of a camera, independently or accompanied
by parents or guardians, to use their index finger as a virtual writing instrument and draw
characters and numbers in the air.

The application shall acquire real-world video frames, represent and process relevant pixel
information using the PXR format, identify and track the child's index finger, reconstruct
its temporal movement into meaningful strokes, recognize the resulting handwritten character
or number, and respond through appropriate speech, animations and educational visualizations.

The system shall transform a television into an interactive learning environment without
requiring a touchscreen, physical writing surface, dedicated electronic pen or handheld
motion controller.

The initial implementation shall target Samsung Smart TVs using Tizen.NUI, C# and .NET.

The long-term vision shall be to support every written language and writing system of the
world through extensible recognition, rendering, pronunciation and educational content
capabilities.

## Core Principles

### I. PXR-First Architecture (NON-NEGOTIABLE)

The PXR format MUST constitute the canonical logical pixel representation underlying image
analysis, stroke reconstruction and character recognition.

The system MUST:

- Reuse the existing PXR specification and its established encoding and decoding semantics.
- Preserve exact pixel values when converting decoded RGB or RGBA pixel data into PXR.
- Support two-dimensional pixel matrices with explicit width, height, colour format and
  pixel ordering.
- Support the lossless compression mechanisms defined by the existing PXR specification.
- Maintain deterministic PXR encoding and decoding.
- Support binary, memory-efficient runtime representations of PXR matrices.
- Avoid unnecessary hexadecimal string creation during real-time processing.
- Support independent processing of complete frames, regions of interest, hand regions,
  stroke masks and character canvases.
- Preserve source pixel information separately from transformed or derived pixel
  representations.

PXR MUST NOT be replaced by an opaque image representation that prevents the recognition
engine from accessing individual pixel values.

PXR losslessness applies to the decoded source pixel values. The system MUST NOT claim to
reconstruct information previously lost through camera compression, colour conversion or
sensor limitations.

Pixel matrices MAY be transformed into grayscale, binary masks, normalized shapes, feature
vectors or model tensors for recognition, provided that their relationship with the source
PXR representation is preserved.

PXR format extensions MUST be independently versioned and governed. Existing PXR semantics
MUST NOT be silently modified to accommodate this application.

**Rationale:** The system's fundamental identity is its pixel-first computational approach.
PXR provides a consistent foundation for recognition, visualization, analysis and future
experimentation.

### II. Real-World Camera Input and Hardware Independence

The system MUST support video acquisition from real-world cameras.

Supported camera categories shall include:

- USB webcams.
- Compatible UVC cameras.
- Samsung-compatible external cameras.
- Integrated cameras, where available and accessible.
- DSLR cameras.
- Mirrorless digital cameras.
- Network-connected cameras exposed through supported video streaming interfaces.

DSLR and mirrorless camera support MAY be implemented through:

- Supported USB webcam modes.
- Manufacturer-provided live-view interfaces.
- Compatible camera SDKs.
- HDMI video capture devices.
- External camera acquisition services.
- Local network video streaming.

The system MUST NOT assume that a DSLR camera connected to a USB port automatically behaves
as a webcam.

All camera-specific dependencies MUST be isolated behind a common camera acquisition
abstraction. The abstraction MUST support:

- Camera discovery.
- Capability interrogation.
- Resolution negotiation.
- Frame-rate negotiation.
- Pixel format identification.
- Timestamped frame acquisition.
- Camera initialization and disposal.
- Connection and disconnection events.
- Error reporting and recovery.
- Camera selection and switching.
- Orientation and mirroring configuration.

Direct television-based camera acquisition SHALL be preferred whenever supported.

An external camera acquisition or processing device MAY be used when the target television
does not expose the required camera interfaces. Such a device MUST NOT require modification
of the core learning engine.

**Rationale:** Camera compatibility must evolve independently of recognition and educational
capabilities.

### III. Tizen.NUI and .NET Platform Commitment (NON-NEGOTIABLE)

The primary application MUST be developed using:

- C#.
- .NET.
- Tizen.NET.
- Tizen.NUI.
- The Tizen SDK and API versions supported by the target Samsung Smart TV.

The application MUST provide a genuine Tizen.NUI-based user experience.

A browser-only application, a web application packaged as a substitute for NUI, or a
conventional desktop application MUST NOT be considered fulfillment of the primary
application objective.

Platform-independent components MUST be implemented as reusable .NET libraries wherever
technically feasible.

Platform-specific camera access, graphics integration, audio playback, application lifecycle
management and remote-control interaction MUST be isolated from domain logic.

The latest stable .NET version compatible with the selected Tizen deployment environment
SHOULD be used.

The application MUST NOT select a .NET or Tizen API version merely because it is newer
without confirming its availability on the target hardware.

**Rationale:** The product is defined as a native Samsung TV experience; isolating platform
code keeps the core engines testable and portable.

### IV. Platform Capability Verification

No hardware capability or platform API SHALL be assumed to exist solely because it exists in
another Tizen device profile.

Before committing to a camera acquisition implementation, the development team MUST verify
on physical target hardware:

- Camera enumeration.
- Access to live video frames.
- Availability of decoded pixel buffers.
- Required application privileges.
- Continuous frame acquisition.
- Real-time rendering of acquired video.
- Video and graphical overlay compositing.
- Audio playback and speech capabilities.
- Application packaging and deployment.
- Acceptable CPU, GPU and memory utilization.

The system MUST use officially supported platform APIs and authorized integration mechanisms.

Unsupported system access, rooting, privilege bypasses and undocumented security
circumvention MUST NOT be required.

A capability matrix MUST be maintained for television models, firmware versions, camera
models and capture configurations.

Where direct capture is unavailable, the architecture MUST support an authenticated local
companion service.

**Rationale:** The educational experience must remain achievable despite differences between
television hardware and Tizen software profiles.

### V. Real-Time Video Acquisition and Visual Feedback

The application MUST be capable of displaying the live video acquired from the selected
camera. The displayed video MAY include the child, parents, guardians and other visible
surroundings.

The application MUST support:

- Live video preview.
- Mirrored preview resembling a conventional mirror.
- Non-mirrored preview.
- Full-screen video mode.
- Video with graphical overlays.
- Independent writing-canvas mode.
- Split-screen learning mode.
- Optional background dimming.
- Disabling video preview while continuing recognition.

The system MUST render the child's writing trajectory in real time as the index finger
moves. The visible trajectory MUST be spatially aligned with the camera preview.

The same coordinate transformation MUST govern mirroring, scaling, cropping and positioning
of the video and drawing overlay.

The application MUST NOT display a completed synthetic character as a substitute for
faithfully rendering the child's actual drawing. Recognized canonical characters MAY be
displayed separately for educational comparison.

**Rationale:** Seeing their own writing appear in real time is the child's primary feedback
loop; misaligned or substituted trails break trust and learning.

### VI. Hand and Index Finger Tracking

The system MUST identify and track the index fingertip of the active learner.

The tracking engine MUST support:

- Hand detection.
- Hand landmark identification or equivalent geometric analysis.
- Index fingertip localization.
- Left-handed and right-handed writing.
- Temporal association of fingertip coordinates.
- Tracking confidence.
- Temporary occlusion detection.
- Tracking recovery.
- Multiple visible hands.
- Multiple visible people.
- Selection and maintenance of the active learner.

The system MUST distinguish deliberate writing movement from incidental hand movement.

Computer vision, mathematical image processing, machine learning and hybrid recognition
techniques MAY be employed. No specific machine learning vendor or external AI service SHALL
be a mandatory architectural dependency.

The system MUST NOT depend exclusively on skin-colour thresholding.

The tracking engine MUST be designed to accommodate variation in lighting, skin tones, hand
sizes, backgrounds, clothing and writing styles.

Persistent biometric identification and facial recognition SHALL NOT be required.

**Rationale:** Tracking must work for every child in real living rooms, without vendor
lock-in or identity-based techniques.

### VII. Virtual Pen and Air Writing Semantics

The child's index finger MUST function as a virtual pen with distinct drawing and
non-drawing states.

The system MUST provide reliable mechanisms for:

- Starting a stroke.
- Continuing a stroke.
- Ending a stroke.
- Beginning a disconnected stroke.
- Completing a character.
- Completing a multi-character numeral.
- Undoing the previous stroke.
- Clearing the writing canvas.
- Cancelling an incomplete attempt.

Supported interaction mechanisms MAY include:

- Configurable hand gestures.
- Thumb-and-finger pinching.
- Entering or leaving a designated writing area.
- Dwell-based interaction.
- Remote-control confirmation.
- Parent-assisted controls.

The system MUST NOT assume that every movement of the index finger constitutes writing.

A configurable state machine SHALL govern the air-writing lifecycle (see §3.5).

Tracking loss MUST NOT result in arbitrary connecting lines between unrelated fingertip
positions.

Children who are unable to perform a particular writing-control gesture MUST be offered an
alternative supported interaction mechanism.

**Rationale:** Air writing has no physical pen-up/pen-down; explicit, accessible state
control is what turns motion into strokes.

### VIII. Temporal Stroke Reconstruction

Characters drawn in the air MUST be reconstructed from a sequence of observed fingertip
positions over time. A single isolated camera image MUST NOT be treated as a complete
representation of an air-written character.

The stroke reconstruction engine MUST support:

- Timestamped coordinate sequences.
- Stroke ordering.
- Multiple disconnected strokes.
- Movement direction.
- Movement speed.
- Stroke duration.
- Curves and straight lines.
- Intersections.
- Closed contours.
- Open contours.
- Tracking confidence.
- Configurable smoothing.
- Jitter reduction.
- Coordinate interpolation.
- Tracking discontinuities.

The system MUST maintain a distinction between:

1. Raw observed fingertip trajectory.
2. Filtered trajectory.
3. Reconstructed strokes.
4. Rasterized PXR character representation.
5. Recognized character identity.
6. Canonical educational glyph.

Filtering MUST NOT unnecessarily remove meaningful character features.

The original trajectory MUST remain available during the active recognition operation for
verification and reprocessing.

The stroke reconstruction engine MUST support writing styles that use different stroke
orders or directions to produce the same valid character.

**Rationale:** Keeping each representation layer distinct makes every transformation
verifiable and reprocessable.

### IX. Algorithmic Character Recognition (NON-NEGOTIABLE)

Character recognition MUST be performed on the actual writing produced by the child, using
the reconstructed PXR character representation together with relevant stroke and temporal
information.

The engine MUST support investigation and implementation of:

- Pixel matrix comparison.
- Binary image analysis.
- Connected-component analysis.
- Contour extraction.
- Boundary analysis.
- Shape descriptors.
- Character skeletonization.
- Stroke geometry analysis.
- Curvature analysis.
- Intersection analysis.
- Spatial relationships between strokes.
- Template matching.
- Statistical classification.
- Neural network classification.
- Hybrid recognition algorithms.

Recognition algorithms MUST be replaceable through defined interfaces.

The system MUST support deterministic mathematical recognition where practical and MAY
supplement it with appropriately validated machine learning techniques.

The engine MUST support:

- Translation normalization.
- Size normalization.
- Aspect-ratio preservation.
- Configurable orientation tolerance.
- Stroke thickness normalization.
- Incomplete character detection.
- Handwriting variability.
- Similar-looking character disambiguation.
- Recognition confidence.
- Ranked candidate characters.
- Unknown-character rejection.

Normalization MUST NOT destroy characteristics that distinguish valid characters.

The system MUST NOT force every drawing into a known character classification.

Low-confidence recognition MUST result in supportive correction, additional input collection
or a request to try again.

Recognition MUST NOT be simulated by displaying a predetermined answer based solely on the
currently active lesson.

**Rationale:** The application must genuinely understand the child's writing rather than
create the appearance of recognition.

### X. Language Independence and Worldwide Extensibility

The recognition and educational engines MUST be independent of any particular human
language. The architecture MUST support future expansion to all written languages of the
world.

The system MUST distinguish between:

- Language.
- Locale.
- Writing system.
- Script.
- Character.
- Grapheme.
- Glyph.
- Diacritic.
- Character combination.
- Numerical symbol.
- Writing direction.
- Pronunciation.
- Educational association.

Unicode MUST be used for standard textual representation wherever applicable.

The architecture MUST NOT assume that every logical written character corresponds to exactly
one Unicode code point.

The system MUST accommodate:

- Alphabetic writing systems.
- Abugidas.
- Abjads.
- Syllabaries.
- Logographic writing systems.
- Combining marks.
- Ligatures.
- Conjunct characters.
- Context-dependent glyphs.
- Left-to-right writing.
- Right-to-left writing.
- Vertical writing.

Language-specific behavior MUST be implemented through extensible language packs, script
definitions, recognition profiles and educational content packages.

Adding a language MUST NOT require rewriting the camera acquisition engine, PXR engine,
stroke reconstruction engine or core learning workflow.

Language packs MAY introduce script-specific recognition algorithms and rendering
capabilities through established extension points.

**Rationale:** The long-term vision covers every writing system; language assumptions baked
into the core would block that.

### XI. English Language Support

English SHALL be one of the first two supported languages.

The initial English implementation MUST support:

- Uppercase letters A through Z.
- Lowercase letters a through z.
- Printed handwritten character variations.
- Single-stroke letters.
- Multi-stroke letters.
- Common age-appropriate writing variations.
- Character names.
- Appropriate introductory phonetic sounds.
- Educational word associations.
- Spoken examples.
- Animated examples.

Representative educational associations include: A for Apple, B for Ball, C for Cat,
D for Dog, E for Elephant, F for Fish.

The educational content engine MUST support multiple examples for a character. A letter
MUST NOT be permanently coupled to one particular educational object.

The system MUST distinguish between letter names and context-dependent phonetic sounds.

### XII. Hindi and Devanagari Support

Hindi SHALL be the second initially supported language. Hindi recognition MUST support the
Devanagari script using language-aware recognition and rendering.

The initial Hindi curriculum MUST include:

- Independent vowels (स्वर).
- Consonants (व्यंजन).
- Dependent vowel signs (मात्राएँ).
- Common consonant and vowel combinations.
- Common conjunct characters appropriate to the introductory curriculum.
- Anusvara, chandrabindu, visarga and other relevant introductory signs.
- Devanagari numerals.
- Character pronunciation.
- Educational word associations.

Representative associations include:

- अ से अनार।
- आ से आम।
- इ से इमली।
- ई से ईख।
- उ से उल्लू।
- क से कबूतर।
- ख से खरगोश।
- ग से गमला।
- च से चम्मच।
- म से मछली।

The recognition engine MUST account for Devanagari-specific characteristics, including:

- शिरोरेखा (headline).
- Vowel signs appearing above, below, before or after consonants.
- Disconnected and connected strokes.
- Multi-component character structures.
- Character composition.
- Visually similar characters.
- Alternative valid stroke orders.

Hindi MUST NOT be treated as a translated English alphabet-learning module.

The supported character inventory MUST be explicitly documented and reviewed by competent
Hindi-language educators.

The system MUST render Devanagari using appropriate fonts and complex-script shaping.

### XIII. Numerical Recognition and Learning

The system MUST support the recognition and educational presentation of all whole numbers
from 0 through 100 inclusive.

The initial implementation MUST support:

- Western Arabic numerals: 0–9.
- Devanagari numerals: ०–९.
- Single-digit numbers.
- Two-digit numbers.
- The three-digit number 100.
- Recognition of sequentially written digits.
- Digit segmentation and grouping.
- Multiple strokes within a digit.
- Language-appropriate numerical pronunciation.

The recognition engine MUST distinguish a complete multi-digit number from a partially
completed number. For example, writing 1 followed by 5 MUST permit recognition of 15 rather
than automatically finalizing two unrelated exercises for 1 and 5.

The system MUST distinguish numeric value from its script-specific textual representation.
For example, 15 and १५ represent the same value; 100 and १०० represent the same value.

The educational engine MUST support:

- Counting.
- Quantity visualization.
- Number pronunciation.
- Number names.
- Object-based numerical examples.
- Grouping of objects.
- Introductory place value.
- Comparison of written numerals with represented quantities.

English examples include: 1 — One sun; 2 — Two birds; 5 — Five apples; 10 — Ten balloons;
25 — Twenty-five stars; 100 — One hundred objects arranged into manageable groups.

Hindi examples MAY include: १ — एक सूरज। २ — दो पक्षी। ५ — पाँच सेब। १० — दस गुब्बारे।
१०० — एक सौ तारे।

Animated object counts MUST correspond exactly to the recognized numerical value.

Numbers outside the supported learning range MUST be handled explicitly without silently
changing their values.

Future mathematical operations MAY be added without redesigning the numerical recognition
engine.

### XIV. Speech and Native Pronunciation

Every successfully recognized educational character or number MUST have an appropriate
audible learning response.

The speech engine MUST support:

- Character names.
- Character sounds where applicable.
- Number names.
- Native-language pronunciation.
- Educational example words.
- Complete spoken phrases.
- Encouragement.
- Instructions.
- Repetition of pronunciation.
- Configurable speech speed.
- Configurable volume.
- Language-specific voice selection.

Speech MAY be generated through local text-to-speech engines, validated prerecorded audio,
downloadable voice packages or authorized speech synthesis providers.

The initial English and Hindi learning experiences MUST have offline-capable speech or
prerecorded audio coverage.

The architecture MUST support adding new speech providers without modifying recognition
logic.

Pronunciation MUST be educationally accurate and appropriate to the selected language and
locale.

Speech playback MUST NOT overlap uncontrollably with previous educational responses.

### XV. Educational Animation and Visualization

Recognition of a character or number MUST trigger an appropriate educational visual
experience.

The animation engine MUST support:

- Animated letters.
- Animated numbers.
- Objects associated with recognized characters.
- Object-based counting.
- Character formation demonstrations.
- Stroke-order demonstrations.
- Animated transitions.
- Positive reinforcement.
- Visual and spoken instructions.
- Replayable educational examples.

Examples: recognition of A MAY trigger an animated apple entering the screen while the
application speaks "A for Apple"; B MAY trigger a bouncing ball; अ MAY trigger a pomegranate
animation while the application speaks "अ से अनार।"; 5 MAY trigger five animated apples
appearing sequentially while the application counts from one to five.

The animation engine MUST be independent of camera acquisition and character recognition.

Animation assets MUST be reusable and SHOULD support parameterization, including object
count, colour, dimensions, orientation, movement, timing and position.

The animation system MAY employ Tizen.NUI graphical objects, raster images, PXR-derived
graphical assets, vector representations, procedural animation, particle animation,
pre-authored animated assets and supported video assets.

The original drawing produced by the child MUST remain available for visual comparison with
the recognized canonical character.

### XVI. Educational Knowledge as Structured Data

Educational knowledge MUST NOT be hardcoded into recognition algorithms or user interface
event handlers.

The system MUST maintain structured, versioned educational content containing:

- Language identifiers.
- Script identifiers.
- Character identifiers.
- Unicode representations.
- Character names.
- Character sounds.
- Pronunciation information.
- Example words.
- Example phrases.
- Numerical values.
- Object associations.
- Animation references.
- Audio references.
- Difficulty levels.
- Character drawing demonstrations.
- Regional or locale-specific variations.

Multiple educational examples MUST be supported for each recognized character and number.

Language educators MUST be able to extend or correct educational content independently of
the core recognition engine.

Content packages MUST undergo validation before activation.

The system MUST NOT generate unreviewed educational explanations for children during
ordinary learning sessions.

**Rationale:** Educators, not engineers, own content correctness; data-driven content lets
them fix it without code changes.

### XVII. Child-Centric and Parent-Assisted Experience

The application MUST be designed primarily for young learners. The experience MUST be
friendly, encouraging, intuitive, visually engaging, age-appropriate, accessible and free
from unnecessary interaction complexity.

Parents and guardians MUST be able to participate in the learning experience without their
incidental movements interfering with the active child's writing.

The application MUST support parent-assisted configuration of:

- Learning language.
- Learning mode.
- Difficulty.
- Camera selection.
- Active learner.
- Writing area.
- Gesture sensitivity.
- Recognition tolerance.
- Speech volume.
- Session duration.
- Animation preferences.
- Privacy settings.

The system MUST encourage children to retry uncertain or unsuccessful attempts without using
shaming, discouraging or punitive language.

The application MUST provide an accessible method to pause or terminate the learning session.

### XVIII. Learning Modes and Progressive Educational Experience

The architecture MUST support multiple learning modes. The initial implementation MUST
include:

1. **Free Writing Mode:** The child freely writes supported characters or numbers and
   receives recognition-based feedback.
2. **Guided Learning Mode:** The application demonstrates a character or number and invites
   the child to reproduce it.
3. **Alphabet Learning Mode:** The child learns letters and characters belonging to the
   selected language.
4. **Number Learning Mode:** The child writes numbers between 0 and 100 and learns their
   pronunciation and quantities.
5. **Tracing Mode:** The child follows a displayed character outline using the index finger.
6. **Parent-Assisted Mode:** A parent selects exercises and assists with interaction.

Recognition in guided modes MUST continue to analyze the child's actual drawing.

The expected exercise answer MUST NOT override contradictory recognition evidence.

The architecture SHOULD support future word-writing, spelling, sentence formation,
vocabulary building and elementary mathematics modes.

### XIX. Child Privacy, Security and Responsible Camera Usage (NON-NEGOTIABLE)

The system MUST adopt privacy-by-design and security-by-design principles.

The application MUST process camera data locally on the television or an authorized local
companion device by default.

The system MUST NOT, by default:

- Record children's video.
- Store photographs of children.
- Retain complete camera-frame histories.
- Upload camera frames to cloud services.
- Perform persistent facial identification.
- Create biometric identity databases.
- Collect voice recordings.
- Perform behavioral advertising.
- Sell or disclose children's personal information.
- Use children's camera data to train external recognition models.

Camera activation MUST require appropriate authorization and MUST be visibly indicated.

Parents MUST be able to disable the camera and terminate video acquisition immediately.

The microphone MUST remain disabled unless a separately authorized feature genuinely
requires it.

Temporary PXR camera-frame buffers and associated biometric-like hand tracking data MUST be
released when no longer required.

Any optional diagnostic data collection involving a child MUST be separately justified,
consented to, minimized, secured and subject to explicit retention and deletion policies.

Communication between the television and a companion device MUST use authenticated and
appropriately secured local communication.

Camera streams MUST NOT be exposed as unauthenticated network endpoints.

Applicable child privacy, data protection and television application distribution
requirements MUST be assessed before public release.

**Rationale:** The product points a camera at children in their homes; trust depends on
data never leaving the household without explicit consent.

### XX. Real-Time Performance and Resource Efficiency

The application MUST deliver responsive real-time interaction suitable for children, and
MUST prioritize writing responsiveness over unnecessary processing of camera frames.

The architecture MUST support:

- Asynchronous camera acquisition.
- Parallel frame analysis where appropriate.
- Non-blocking NUI rendering.
- Bounded processing queues.
- Buffer pooling.
- Memory reuse.
- Configurable frame sampling.
- Region-of-interest processing.
- Hardware acceleration where supported.
- Efficient binary PXR representations.
- Frame dropping under processing overload.
- Cancellation and resource cleanup.

The application MUST NOT create unbounded collections of PXR camera frames.

The system MUST NOT repeatedly serialize complete frames into hexadecimal strings for
ordinary real-time recognition.

Initial engineering performance targets on declared reference hardware:

- Camera acquisition at a minimum target of 720p and 30 FPS.
- Writing-overlay rendering at a minimum target of 30 FPS.
- Preferably 60 FPS for the NUI drawing surface.
- Index finger tracking at a minimum target of 20 updates per second.
- End-to-end writing feedback latency below 150 ms at the 95th percentile.
- A preferred writing feedback latency below 75 ms.
- Completed-character recognition within 500 ms at the 95th percentile.
- Initial educational audio or animation feedback within one second of confirmed
  recognition.
- Continuous operation for at least 60 minutes without uncontrolled memory growth.

Performance targets MUST be measured on physical target hardware and documented camera
configurations.

Any target that proves infeasible MUST be supported by measured evidence and reviewed rather
than silently removed.

**Rationale:** Lag between finger and trail destroys the sense of writing; TV hardware is
resource-constrained.

### XXI. Modular Architecture and Separation of Concerns

The system MUST be decomposed into independently testable and replaceable modules.

Logical modules SHALL include:

1. PXR Core Library.
2. PXR Codec and Pixel Processing Library.
3. Camera Acquisition Abstraction.
4. Webcam Provider.
5. DSLR and Digital Camera Provider.
6. Companion Camera Service.
7. Frame Processing Engine.
8. Hand Detection Engine.
9. Index Finger Tracking Engine.
10. Gesture Recognition Engine.
11. Air Writing State Machine.
12. Stroke Reconstruction Engine.
13. Character Rasterization Engine.
14. Character Recognition Engine.
15. Numerical Recognition Engine.
16. Script and Language Framework.
17. English Language Package.
18. Hindi Language Package.
19. Educational Knowledge Engine.
20. Speech Engine.
21. Educational Animation Engine.
22. Learning Session Engine.
23. Parent Configuration Module.
24. Privacy and Security Module.
25. Diagnostics and Performance Module.
26. Tizen.NUI Presentation Application.

These modules represent logical architectural boundaries and MUST NOT automatically result
in unnecessary services, processes or independently deployed applications.

The architecture SHOULD favor a modular monolith with reusable libraries unless separate
deployment is technically necessary.

Dependencies MUST flow toward stable domain abstractions rather than toward
platform-specific implementations.

Circular dependencies MUST NOT be permitted.

### XXII. Offline-First Learning

The core learning experience MUST function without a public internet connection.

Offline functionality MUST include:

- Camera acquisition through supported local configurations.
- Live video rendering.
- Index finger tracking.
- Air writing.
- PXR conversion.
- Stroke reconstruction.
- English character recognition.
- Hindi character recognition.
- Number recognition.
- Educational examples.
- Core animations.
- English and Hindi audible feedback.

A local network connection to an authorized companion device MAY be necessary on some
television models.

Internet-based services MAY provide optional enhancements, content updates or downloadable
language packages.

Loss of internet connectivity MUST NOT render the core educational experience unusable.

### XXIII. Accessibility and Inclusive Recognition

The system MUST accommodate differences in children's physical abilities and writing
development.

Recognition and interaction MUST support reasonable variation in:

- Hand size.
- Height.
- Writing speed.
- Writing scale.
- Handedness.
- Stroke direction.
- Stroke order.
- Movement precision.
- Ability to sustain gestures.

The application MUST provide configurable writing-region calibration and gesture
sensitivity.

The application MUST support large, readable typography and high-contrast graphical
elements.

Essential feedback MUST NOT rely exclusively on colour or audio.

Animations MUST avoid hazardous flashing patterns and SHOULD support reduced-motion settings.

Children MUST NOT be required to maintain physically demanding poses or make unsafe
movements.

### XXIV. Extensibility Without Architectural Regression

Future features MUST extend existing architectural capabilities rather than introduce
isolated implementations that duplicate core behavior.

The long-term architecture MUST accommodate:

- Additional languages.
- Additional scripts.
- New camera technologies.
- Depth-sensing cameras.
- Multiple-camera configurations.
- Three-dimensional fingertip tracking.
- Word recognition.
- Sentence recognition.
- Mathematical expressions.
- Geometric shape recognition.
- Drawing and creative activities.
- Additional educational subjects.
- Alternative accessibility gestures.
- New pronunciation engines.
- Additional television platforms.

Future expansion MUST NOT compromise the existing PXR contract, language independence, child
privacy or Tizen.NUI application commitment.

These future capabilities SHALL be enabled by the architecture but are not mandatory
deliverables of the initial release.

## Architectural and Technical Constraints

### 3.1 Technology Baseline

The primary implementation language MUST be C#.

The primary application framework MUST be Tizen.NUI.

The application MUST use a .NET runtime and Tizen SDK combination verified on the target
Samsung television.

Native libraries, computer vision runtimes and hardware-accelerated components MAY be
integrated where justified and compatible with the deployment environment.

All third-party dependencies MUST be evaluated for:

- Tizen compatibility.
- CPU architecture compatibility.
- Runtime requirements.
- Memory consumption.
- Licensing.
- Redistribution rights.
- Offline availability.
- Security.
- Long-term maintainability.

A dependency MUST NOT be selected merely because it functions on Windows, Linux, Android or
a development workstation.

### 3.2 Core Domain Representations

The architecture MUST establish explicit representations for:

- Camera device.
- Camera capabilities.
- Captured video frame.
- PXR pixel matrix.
- Pixel region of interest.
- Hand landmarks.
- Fingertip position.
- Timestamped trajectory point.
- Writing stroke.
- Stroke collection.
- Character canvas.
- Recognized character.
- Recognition candidate.
- Recognition confidence.
- Recognized number.
- Script definition.
- Language definition.
- Language pack.
- Educational association.
- Animation definition.
- Speech definition.
- Learning session.
- Device capability profile.

These representations MUST be independently testable and MUST NOT require a running
television UI for ordinary domain-level operations.

### 3.3 Coordinate Systems

The system MUST explicitly distinguish between:

- Camera sensor coordinates.
- Decoded frame coordinates.
- PXR pixel coordinates.
- Normalized tracking coordinates.
- Writing canvas coordinates.
- NUI display coordinates.
- Optional three-dimensional world coordinates.

Coordinate transformations MUST be documented and testable.

Mirroring and display scaling MUST NOT change the intended character recognized by the
system.

The initial implementation MAY project air-writing movement onto a two-dimensional writing
plane using a conventional monocular camera.

The architecture MUST NOT assume that accurate absolute depth can be recovered from every
monocular camera frame.

### 3.4 Recognition Pipeline

The logical recognition pipeline SHALL consist of:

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

Implementations MAY fuse or parallelize processing stages for efficiency, provided that the
logical responsibilities and observable contracts remain intact.

### 3.5 Air Writing State Machine

The air-writing engine MUST implement a well-defined state machine. Representative states
shall include:

- Uninitialized.
- Camera initialization.
- Camera ready.
- Waiting for learner.
- Learner calibration.
- Waiting for writing gesture.
- Tracking fingertip.
- Stroke in progress.
- Stroke suspended.
- Stroke completed.
- Waiting for additional strokes.
- Character completion evaluation.
- Character recognition.
- Number recognition.
- Recognition uncertain.
- Recognition successful.
- Educational feedback.
- Waiting for next interaction.
- Paused.
- Recoverable error.
- Session terminated.

Recognition MUST be triggered through explicit state transitions rather than uncontrolled
invocation from every acquired camera frame.

The state machine MUST support configurable completion timing for multi-stroke characters
and multi-digit numbers.

## Development Workflow and Quality Gates

### 4.1 Spec-Driven Development

All substantial development MUST follow GitHub Spec Kit's specification-driven development
methodology.

Every feature MUST have:

- A documented specification.
- Defined user scenarios.
- Acceptance criteria.
- Technical planning.
- Identified dependencies.
- Constitution compliance checks.
- Implementable tasks.
- Verification criteria.

Implementation MUST NOT silently introduce behavior that contradicts this constitution.

Feature-level specifications MAY refine implementation details but MUST NOT override
constitutional principles.

### 4.2 Mandatory Technical Feasibility Gates

The development team MUST establish the following feasibility milestones before committing
to full-scale application development.

- **Gate A — Physical Camera Acquisition:** Demonstrate acquisition of live camera frames
  from at least one supported webcam configuration and one supported DSLR or digital-camera
  configuration.
- **Gate B — PXR Integration:** Demonstrate conversion of decoded camera pixels into the
  existing PXR representation with verified pixel equality.
- **Gate C — Tizen.NUI Live Rendering:** Demonstrate a genuine camera preview or supported
  local video stream inside a Tizen.NUI application deployed on physical Samsung television
  hardware.
- **Gate D — Real-Time Finger Tracking:** Demonstrate index fingertip tracking and a
  spatially aligned graphical writing trail.
- **Gate E — English Recognition:** Demonstrate actual recognition of representative
  single-stroke, multi-stroke and visually similar English characters.
- **Gate F — Hindi Recognition:** Demonstrate actual recognition of representative
  Devanagari vowels, consonants, vowel signs and multi-component characters.
- **Gate G — Numerical Recognition:** Demonstrate recognition of single-digit numbers,
  two-digit numbers and 100.
- **Gate H — Educational Feedback:** Demonstrate correct language-specific speech and
  animated educational responses.
- **Gate I — Child Privacy and Performance:** Verify data minimization, camera
  authorization, memory stability, responsiveness and secure communication.

Failure of a feasibility gate MUST result in documented investigation and architectural
review.

A simulated demonstration MUST NOT be represented as successful validation of a
physical-hardware feasibility gate.

### 4.3 Testing Requirements

Automated testing MUST be established for all critical computational components.

Required test categories include:

- PXR encoding and decoding tests.
- Pixel equality tests.
- Lossless compression tests.
- Camera-provider contract tests.
- Coordinate transformation tests.
- Video mirroring tests.
- Fingertip tracking tests.
- Gesture recognition tests.
- State machine transition tests.
- Stroke reconstruction tests.
- Multi-stroke character tests.
- Character normalization tests.
- English recognition tests.
- Hindi recognition tests.
- Devanagari composition tests.
- Numerical recognition tests.
- Multi-digit segmentation tests.
- Number range validation tests.
- Educational content tests.
- Pronunciation verification.
- Animation object-count verification.
- Privacy and permission tests.
- Camera disconnection tests.
- Network interruption tests.
- Performance and memory tests.
- Physical television integration tests.

Recorded or synthetic test trajectories MAY be used for deterministic automated testing.

Synthetic data MUST NOT be the sole basis for claiming successful real-world recognition.

### 4.4 Recognition Quality

Recognition quality MUST be evaluated using representative handwriting variations and
appropriately authorized real-world evaluation.

Evaluation MUST include:

- Different writers.
- Different writing speeds.
- Left-handed and right-handed writing.
- Different character sizes.
- Different stroke orders.
- Different lighting conditions.
- Different backgrounds.
- Different camera positions.
- Multiple people visible in the camera frame.
- Partial occlusion.
- Incomplete drawings.
- Unsupported characters.
- Ambiguous characters.
- Incidental hand movement.
- Tracking interruptions.

The system MUST report:

- Per-character recognition accuracy.
- Per-language recognition accuracy.
- Per-script recognition accuracy.
- Numerical recognition accuracy.
- Top-candidate accuracy.
- False acceptance rate.
- False rejection rate.
- Unknown-character rejection performance.
- Tracking reliability.
- Recognition latency.

An initial target of at least 95% top-candidate recognition accuracy for supported English
and Hindi introductory character inventories and supported numerals SHOULD be pursued on
documented, representative held-out evaluation data.

Accuracy MUST be measured separately for each supported script and recognition category.

Aggregate accuracy MUST NOT conceal poorly recognized individual characters.

No claim of 100% real-world recognition accuracy SHALL be made without sufficient
supporting evidence.

### 4.5 Prohibition of Substitute Implementations

The following MUST NOT be accepted as fulfillment of the project's primary objectives:

- Hardcoded recognized characters.
- Predetermined answers based on lesson selection.
- Random character classification.
- Mouse-only or touchscreen-only writing.
- Static photographs substituted for live camera acquisition.
- Artificially generated fingertip coordinates substituted for physical tracking.
- Synthetic writing trails presented as the child's actual writing.
- Displaying template characters without recognizing the child's drawing.
- Declaring PXR support without genuine pixel representation and processing.
- Fake speech or animation completion events.
- Emulator-only validation of production camera compatibility.
- Claiming DSLR support without validating an actual supported capture configuration.

Mocks, simulators and synthetic datasets MAY be used exclusively for explicitly identified
development and testing purposes.

### 4.6 Observability and Diagnostics

The system MUST provide privacy-preserving diagnostics for:

- Camera initialization.
- Camera capabilities.
- Frame acquisition rates.
- Frame processing latency.
- PXR conversion latency.
- Hand tracking performance.
- Gesture state transitions.
- Stroke reconstruction.
- Recognition candidates.
- Recognition confidence.
- Audio playback.
- Animation execution.
- CPU utilization.
- Memory utilization.
- Dropped frames.
- Network interruptions.
- Recoverable errors.

Diagnostic logging MUST NOT persist children's images, raw camera frames, identifying
biometric information or sensitive movement histories by default.

### 4.7 Educational and Asset Quality

All introductory learning content MUST undergo age-appropriate and language-appropriate
review.

Educational assets MUST have documented ownership, licensing and redistribution rights.

Fonts MUST support the scripts required by the corresponding language packages.

Pronunciations MUST be validated by competent speakers or educators.

Animation examples MUST remain consistent with the educational meaning being taught.

Incorrect numerical quantities, incorrect character associations and misleading
pronunciations MUST be treated as educational defects.

## Initial Release Scope

The initial production release MUST deliver:

- A deployable Tizen.NUI application for supported Samsung Smart TVs.
- At least one validated webcam acquisition configuration.
- At least one validated DSLR or equivalent digital-camera acquisition configuration.
- Live camera video preview.
- Real-time index fingertip tracking.
- Real-time drawing overlays.
- Configurable virtual pen interactions.
- PXR-based image and stroke processing.
- Genuine algorithmic character recognition.
- English uppercase and lowercase letter learning.
- Hindi introductory Devanagari character learning.
- Recognition of numbers from 0 through 100.
- Western Arabic and Devanagari numeral support.
- English and Hindi spoken educational feedback.
- Character-associated educational animations.
- Numerically accurate counting animations.
- Free writing and guided learning modes.
- Tracing and parent-assisted learning modes.
- Active learner selection.
- Offline-capable learning.
- Child privacy protection.
- Documented camera and television compatibility.
- Automated computational and integration testing.

The initial release MUST NOT depend on implementation of every future language, writing
system or advanced mathematical capability. However, its architecture MUST preserve the
extension points necessary to achieve the long-term project vision.

## Governance

This constitution SHALL supersede conflicting implementation conventions, feature
specifications, technical plans and generated development instructions within the project.

All specifications, plans, tasks, code changes and architectural decisions MUST be evaluated
against this constitution. Constitutional compliance MUST be reviewed before implementation
and before feature acceptance.

Any deviation MUST be explicitly documented, technically justified, risk-assessed and
approved by the project owner.

The following are foundational and non-negotiable:

- PXR-first computational architecture.
- Genuine camera-driven interaction.
- Real-time visual writing feedback.
- Actual algorithmic character recognition.
- Tizen.NUI and .NET application commitment.
- Language-independent extensibility.
- Initial English and Hindi support.
- Numerical learning from 0 through 100.
- Child privacy and security.
- Physical hardware validation.
- Prohibition of substitute or simulated production implementations.

Constitution amendments MUST include:

1. A description of the proposed change.
2. The rationale for the amendment.
3. Architectural impact analysis.
4. Educational impact analysis.
5. Privacy and security impact analysis where applicable.
6. Impact on existing specifications and implementation.
7. Required migration or remediation work.
8. An updated constitution version.
9. Project owner approval.

Versioning follows semantic versioning:

- **MAJOR:** Removal or incompatible redefinition of foundational principles.
- **MINOR:** Addition or material expansion of constitutional principles.
- **PATCH:** Clarifications and non-semantic corrections.

The authoritative constitution is maintained at `.specify/memory/constitution.md`.
Dependent specification, planning, task and agent instruction templates MUST remain
consistent with it.

**Version**: 1.0.0 | **Ratified**: 2026-12-09 | **Last Amended**: 2026-12-09
