using System.Buffers;
using Pxr.Core;

namespace Pxr.Codec;

/// <summary>
/// Encoder/decoder for the existing, authoritative PXR format (contracts/extension-interfaces.md → IPxrCodec, T021).
/// <para>
/// No implementation exists in this repository until the authoritative PXR specification and test
/// vectors are supplied (DEP-001). The format must not be guessed or redefined (constitution Principle I).
/// </para>
/// Invariants: <c>Decode(Encode(m))</c> is pixel-equal to <c>m</c>; <c>Encode</c> is deterministic;
/// only compression modes defined by the authoritative specification are supported.
/// </summary>
public interface IPxrCodec
{
    /// <summary>The authoritative PXR specification version implemented.</summary>
    string SpecVersion { get; }

    /// <summary>Encodes <paramref name="source"/> and returns the number of bytes written.</summary>
    int Encode(PxrMatrix source, IBufferWriter<byte> destination, PxrEncodeOptions options);

    /// <summary>Decodes an encoded PXR payload into a new frozen matrix.</summary>
    PxrMatrix Decode(ReadOnlySpan<byte> encoded);
}

/// <summary>Encoding options. Compression names must be ones defined by the authoritative specification.</summary>
public sealed record PxrEncodeOptions(string? Compression = null);
