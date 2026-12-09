using System.Runtime.InteropServices;
using AirLearning.Vision.Contracts;
using AirLearning.Vision.Inference;
using Microsoft.ML.OnnxRuntime;

namespace AirLearning.Vision.Onnx;

/// <summary>
/// ONNX Runtime (CPU) implementation of <see cref="IInferenceRuntime"/> (T070). A model is loaded only
/// after its sha256 and its tensor names and shapes match the descriptor. Runs bind the caller's
/// preallocated buffers directly, so a frame allocates no tensors.
/// </summary>
public sealed class OnnxInferenceRuntime : IInferenceRuntime
{
    private readonly int _threads;

    public OnnxInferenceRuntime(int intraOpThreads = 2) => _threads = intraOpThreads;

    public string RuntimeId => "onnxruntime-cpu";

    public IInferenceModel Load(ModelDescriptor model)
    {
        ModelVerification.VerifyHash(model);
        var options = new SessionOptions
        {
            IntraOpNumThreads = _threads,
            GraphOptimizationLevel = GraphOptimizationLevel.ORT_ENABLE_ALL,
            ExecutionMode = ExecutionMode.ORT_SEQUENTIAL,
        };
        var session = new InferenceSession(model.Path, options);
        try
        {
            ModelVerification.VerifyTensors(model.Name, model.Inputs,
                session.InputMetadata.Select(kv => (kv.Key, kv.Value.Dimensions)).ToList(), "input");
            ModelVerification.VerifyTensors(model.Name, model.Outputs,
                session.OutputMetadata.Select(kv => (kv.Key, kv.Value.Dimensions)).ToList(), "output");
        }
        catch
        {
            session.Dispose();
            throw;
        }
        return new OnnxModel(model, session);
    }

    public void Dispose() { }
}

internal sealed class OnnxModel : IInferenceModel
{
    private readonly InferenceSession _session;
    private readonly RunOptions _run = new();
    private readonly Dictionary<string, (float[] Array, OrtValue Value)> _bound = new();
    private readonly Dictionary<string, long[]> _shapes;

    public OnnxModel(ModelDescriptor descriptor, InferenceSession session)
    {
        Descriptor = descriptor;
        _session = session;
        _shapes = descriptor.Inputs.Concat(descriptor.Outputs)
            .ToDictionary(t => t.Name, t => t.Shape.Select(d => (long)Math.Max(1, d)).ToArray());
    }

    public ModelDescriptor Descriptor { get; }

    private OrtValue Bind(string name, Memory<float> memory)
    {
        if (!MemoryMarshal.TryGetArray<float>(memory, out var seg) || seg.Offset != 0 || seg.Array is null)
            throw new ArgumentException($"Tensor '{name}' must be backed by a whole float[] array.");
        if (_bound.TryGetValue(name, out var b) && ReferenceEquals(b.Array, seg.Array)) return b.Value;
        if (_bound.TryGetValue(name, out var old)) old.Value.Dispose();
        var shape = _shapes[name];
        var count = shape.Aggregate(1L, (x, y) => x * y);
        if (seg.Array.Length < count) throw new ArgumentException($"Tensor '{name}' buffer has {seg.Array.Length} elements; needs {count}.");
        var value = OrtValue.CreateTensorValueFromMemory(OrtMemoryInfo.DefaultInstance, new Memory<float>(seg.Array, 0, (int)count), shape);
        _bound[name] = (seg.Array, value);
        return value;
    }

    public void Run(ReadOnlySpan<TensorInput> inputs, Span<TensorOutput> outputs)
    {
        var inNames = new string[inputs.Length];
        var inValues = new OrtValue[inputs.Length];
        for (var i = 0; i < inputs.Length; i++)
        {
            inNames[i] = inputs[i].Name;
            inValues[i] = Bind(inputs[i].Name, MemoryMarshal.AsMemory(inputs[i].Data));
        }
        var outNames = new string[outputs.Length];
        var outValues = new OrtValue[outputs.Length];
        for (var i = 0; i < outputs.Length; i++)
        {
            outNames[i] = outputs[i].Name;
            outValues[i] = Bind(outputs[i].Name, outputs[i].Data);
        }
        _session.Run(_run, inNames, inValues, outNames, outValues);
    }

    public void Dispose()
    {
        foreach (var b in _bound.Values) b.Value.Dispose();
        _bound.Clear();
        _run.Dispose();
        _session.Dispose();
    }
}
