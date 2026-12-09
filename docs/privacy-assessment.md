# Child privacy, data protection and TV distribution assessment (FR-092, DEP-011)

**Status**: DRAFT. It needs owner review and qualified legal advice before public release.
This is an engineering assessment that prepares that review. It is **not legal advice** and not platform certification.
Laws and store policies change; confirm the current versions with counsel at release time.

## 1. Data-flow inventory
| Data | Where it is created | Where it goes | Stored? | Lifetime |
|------|---------------------|---------------|---------|----------|
| Camera frames (video of the child, family and room) | Webcam on the companion PC, or the TV camera | Companion → TV over an encrypted LAN link (wss, pinned TLS). Processed in memory. | **No** (`PersistenceAuditTests`) | Frame / attempt (`SessionResourceManager`) |
| Hand landmarks and fingertip trajectory | Companion or TV | TV recognizer | No | Until the attempt ends |
| Recognized symbol / number | TV | Feedback on screen and speech | No (diagnostic counts only, if opted in) | Attempt |
| Parent settings (language, mode, volumes, pen…) | TV | TV app-private storage | Yes | Until changed or the app is uninstalled |
| Pairing secret and companion fingerprint | TV + companion | Each side's protected storage | Yes | Until "Forget companion" |
| Diagnostics export | TV, **only if the parent opts in** | A file the parent exports by hand; never uploaded | Only on export | Parent controlled |
| Network | — | **No internet traffic at runtime** (`OfflineResourceTests`). LAN only. | — | — |

There are no accounts, no analytics SDKs, no advertising, no cloud processing, no face recognition, no biometric templates, and no microphone use.

## 2. Jurisdictions (to confirm with counsel)
| Jurisdiction | Instrument | Relevance and engineering position |
|--------------|-----------|-------------------------------------|
| India (primary market) | Digital Personal Data Protection Act 2023 and its Rules | A child is under 18. Processing a child's data needs verifiable parental consent, and tracking, behavioural monitoring and targeted ads aimed at children are prohibited. **Position**: video is processed only on the family's own devices, nothing is collected by the publisher, and the camera consent screen is a parental gate. Counsel to confirm whether on-device-only processing makes the publisher a Data Fiduciary at all. |
| United States | COPPA (16 CFR 312, as amended) | Applies to online services directed to children under 13 that collect personal information, including photos, video or audio with a child's image. **Position**: no collection by the operator (nothing leaves the home LAN). Keep it that way: any future cloud, analytics or crash upload would trigger COPPA. |
| EU / EEA | GDPR (Art. 8 child consent 13–16; Art. 9 special categories) | Hand landmarks are not used to identify a person, so they are not biometric data under Art. 9 as designed. Household-only processing under the user's control. **Position**: provide a transparent notice; no data transfer. |
| United Kingdom | UK GDPR + Age Appropriate Design Code | High-privacy defaults (camera off until consent, diagnostics off, no nudges): **met by design**. A DPIA is recommended before UK release. |
| Other markets | Local child-data laws | Assess per launch country. |

## 3. Samsung TV distribution (Seller Office) checklist
- [ ] A privacy policy URL is provided in Seller Office and in the app's parent settings.
- [ ] The age rating and kids category declarations are accurate.
- [ ] Camera use is declared; the app explains it before access (camera consent screen) and shows a visible camera-on indicator (`CameraIndicator`).
- [ ] Privileges are minimal (`ManifestPrivilegeTests`): no microphone, no internet privilege beyond what the LAN companion needs.
- [ ] No third-party ads or tracking SDKs (dependency register).
- [ ] Content (audio, fonts, images) licenses allow redistribution (dependency register; DEP-007 pending).
- [ ] Verify against the **current** Samsung Seller Office policies and TV app review guidelines at submission time.

## 4. Camera-consent wording (proposed, needs educator and legal review)
> **Before we turn on the camera**
> This app uses the camera to see your child's finger as they write in the air.
> • The video stays on your TV and your own computer. It is never recorded, saved or sent to the internet.
> • You can turn the camera off at any time with Settings → Stop camera, and the red camera light shows when it is on.
> • A grown-up should set this up. Press OK to allow the camera, or Back to not use it.

## 5. Parental notice (in-app and store listing)
The notice should cover:
- what the camera is used for;
- that nothing is recorded or uploaded;
- what is stored (settings, the pairing secret);
- how to delete it (uninstall, Forget companion);
- that diagnostics are opt-in;
- a contact address for privacy questions (the owner to supply).

## 6. Retention
- Frames and trajectories: memory only, released at the end of the attempt or session.
- Settings and pairing: until changed or uninstalled.
- Diagnostics: not retained unless the parent exports them.

## 7. Findings and remediation
| # | Finding | Severity | Remediation | Owner |
|---|---------|----------|-------------|-------|
| P1 | No privacy policy document or contact address exists yet. | Release blocker | Write the policy from this inventory; host it; link it in the store and settings. | Owner |
| P2 | Consent wording not yet reviewed. | Release blocker | Legal + educator review of §4; update `CameraConsentScreen`. | Owner |
| P3 | Data Fiduciary / operator status under DPDP and COPPA for on-device-only processing is unconfirmed. | High | Legal opinion. | Owner / counsel |
| P4 | Any future telemetry or crash reporting would change the analysis. | Process | Add an architecture test that keeps networking LAN-only (already covered by `OfflineResourceTests`), and re-run this assessment for any network feature. | Engineering |
| P5 | A DPIA is recommended for the UK/EU. | Medium | Run a DPIA using §1. | Owner |
