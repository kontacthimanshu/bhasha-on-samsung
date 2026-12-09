# Gate B — PXR integration (V4)

**Status**: protocol written; execution BLOCKED until the authoritative PXR specification and its reference vectors are supplied (DEP-001). Until then `Pxr.Codec` has only its contract (`IPxrCodec`) and the conformance suite skips.
**Evidence rule (§4.5)**: vectors must come from the PXR specification's owner, and live frames from a real camera. Do not use self-made vectors as evidence.

## Inputs

1. The PXR specification document (version recorded in `src/Pxr.Codec/README.md`).
2. The reference vectors, placed in `tests/fixtures/pxr-vectors/` (one decoded raw-pixel file and one encoded file per vector, plus `vectors.json`).

## Steps

1. Implement `PxrCodec : IPxrCodec` from the specification (T104).
2. Run `dotnet test tests/Pxr.Tests`. PASS if every `PxrVectorsFact` passes: byte-exact encoding, pixel-exact decoding, and determinism over 10 repeats.
3. Live frames: run the companion with `--pxr-selftest` (added together with T104). It takes 100 consecutive camera frames from the V2 camera (Gate A). For each frame it converts RGB → `PxrMatrix` → encode → decode → compare. PASS if 100/100 frames are pixel-equal and the encoding is identical across two runs.
4. Note the throughput (frames/s, MB/s) on the companion PC, and on the TV if the direct path is used.

## Record

| Item | Result | Evidence |
|------|--------|----------|
| PXR spec version | | |
| Vector conformance (n/n) | | |
| Live frames pixel-equal (n/100) | | |
| Deterministic encoding | | |
| Throughput | | |
