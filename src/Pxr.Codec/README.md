# Pxr.Codec

This project holds **only the contract** (`IPxrCodec`) for encoding and decoding the existing PXR
format.

**No implementation exists yet.** Constitution Principle I requires reusing the existing PXR
specification and its encoding and decoding semantics, and forbids silently redefining them. The
authoritative specification, its version and reference test vectors have not been supplied yet
(DEP-001). As a result:

- `PxrCodec : IPxrCodec` (task T104) is **BLOCKED(DEP-001)**;
- the conformance suite in `tests/Pxr.Tests/Conformance` reports as skipped until vectors are
  placed in `tests/fixtures/pxr-vectors/`;
- Gate B (PXR Integration) cannot pass.

Real-time processing does not need the codec. It uses the runtime matrix in `Pxr.Core`
(`PxrMatrix`), which keeps exact decoded pixel values with explicit width, height, format,
ordering and stride.

## Supplying the specification

1. Add the specification document (or a link to it) and its version here.
2. Put the reference vectors in `tests/fixtures/pxr-vectors/`. Each `<name>.pxr` needs a sibling
   `<name>.pixels.json` of the form `{ "width", "height", "format", "pixelsBase64" }`. This vector
   layout is provisional and should be adapted to the official vector format.
3. Implement `PxrCodec` strictly from the specification and run `dotnet test tests/Pxr.Tests`.
