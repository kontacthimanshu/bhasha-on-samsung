using System.Security.Cryptography;
using System.Text.Json;
using AirLearning.Vision.Contracts;

namespace AirLearning.Vision.Inference;

/// <summary>Model identity checks shared by every <see cref="IInferenceRuntime"/> (no unverified model is ever loaded).</summary>
public static class ModelVerification
{
    public static string Sha256Of(string path)
    {
        using var sha = SHA256.Create();
        using var f = File.OpenRead(path);
        return BitConverter.ToString(sha.ComputeHash(f)).Replace("-", "").ToLowerInvariant();
    }

    public static void VerifyHash(ModelDescriptor model)
    {
        if (!File.Exists(model.Path)) throw new ModelVerificationException($"Model file not found: {model.Path}");
        var actual = Sha256Of(model.Path);
        if (!string.Equals(actual, model.Sha256, StringComparison.OrdinalIgnoreCase))
            throw new ModelVerificationException($"{model.Name}: sha256 mismatch (expected {model.Sha256}, got {actual}).");
    }

    /// <summary>Checks that the model's declared tensors match the descriptor (-1 = dynamic dimension).</summary>
    public static void VerifyTensors(string modelName, IReadOnlyList<TensorSpec> expected, IReadOnlyList<(string Name, int[] Shape)> actual, string kind)
    {
        if (expected.Count != actual.Count) throw new ModelVerificationException($"{modelName}: expected {expected.Count} {kind} tensors, model has {actual.Count}.");
        for (var i = 0; i < expected.Count; i++)
        {
            var e = expected[i];
            var a = actual.FirstOrDefault(t => t.Name == e.Name);
            if (a.Name is null) throw new ModelVerificationException($"{modelName}: {kind} tensor '{e.Name}' not found.");
            if (a.Shape.Length != e.Shape.Length || a.Shape.Where((d, k) => d != e.Shape[k] && d >= 0 && e.Shape[k] >= 0).Any())
                throw new ModelVerificationException($"{modelName}: {kind} '{e.Name}' shape [{string.Join(",", a.Shape)}] != [{string.Join(",", e.Shape)}].");
        }
    }

    private sealed record ManifestEntry(string Name, string File, string Sha256, List<TensorSpec> Inputs, List<TensorSpec> Outputs);

    /// <summary>Loads <c>models.json</c> (name, file, sha256, tensor specs) from a models directory.</summary>
    public static IReadOnlyDictionary<string, ModelDescriptor> LoadManifest(string modelsDir, string manifestName = "models.json")
    {
        var opts = new JsonSerializerOptions { PropertyNameCaseInsensitive = true };
        opts.Converters.Add(new System.Text.Json.Serialization.JsonStringEnumConverter());
        var entries = JsonSerializer.Deserialize<List<ManifestEntry>>(File.ReadAllText(Path.Combine(modelsDir, manifestName)), opts)
                      ?? throw new ModelVerificationException("Empty model manifest.");
        return entries.ToDictionary(e => e.Name, e => new ModelDescriptor(e.Name, Path.Combine(modelsDir, e.File), e.Sha256, e.Inputs, e.Outputs));
    }
}
