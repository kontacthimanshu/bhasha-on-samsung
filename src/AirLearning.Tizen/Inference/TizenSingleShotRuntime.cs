using System.Runtime.InteropServices;
using AirLearning.Vision.Contracts;
using AirLearning.Vision.Inference;
using Tizen.MachineLearning.Inference;

namespace AirLearning.Tizen.Inference;

/// <summary>
/// Direct-path inference on the TV with Tizen ML SingleShot and TensorFlow Lite models (T071). It
/// applies the same sha256 and tensor-spec checks as the companion runtime. NNStreamer orders
/// dimensions innermost-first, so [1,192,192,3] is declared as {3,192,192,1}.
/// </summary>
public sealed class TizenSingleShotRuntime : IInferenceRuntime
{
    private readonly HWType _hw;

    public TizenSingleShotRuntime(HWType hardware = HWType.Any) => _hw = hardware;

    public string RuntimeId => "tizen-ml-singleshot";

    public IInferenceModel Load(ModelDescriptor model)
    {
        ModelVerification.VerifyHash(model);
        var inInfo = Info(model.Inputs);
        var outInfo = Info(model.Outputs);
        try
        {
            var shot = new SingleShot(model.Path, inInfo, outInfo, NNFWType.TensorflowLite, _hw, false);
            return new SingleShotModel(model, shot, inInfo);
        }
        catch (Exception e) when (e is NotSupportedException or ArgumentException or InvalidOperationException or TimeoutException)
        {
            inInfo.Dispose();
            outInfo.Dispose();
            throw new ModelVerificationException($"{model.Name}: the TV ML runtime refused the model ({e.Message}).");
        }
    }

    private static TensorsInfo Info(IReadOnlyList<TensorSpec> specs)
    {
        var info = new TensorsInfo();
        foreach (var s in specs)
            info.AddTensorInfo(s.Name, s.ElementType == TensorElementType.UInt8 ? TensorType.UInt8 : TensorType.Float32,
                s.Shape.Reverse().Select(d => Math.Max(1, d)).ToArray());
        return info;
    }

    public void Dispose() { }
}

internal sealed class SingleShotModel : IInferenceModel
{
    private readonly SingleShot _shot;
    private readonly TensorsInfo _inInfo;
    private readonly TensorsData _input;
    private readonly byte[][] _inBytes;

    public SingleShotModel(ModelDescriptor descriptor, SingleShot shot, TensorsInfo inInfo)
    {
        Descriptor = descriptor;
        _shot = shot;
        _inInfo = inInfo;
        _input = TensorsData.Allocate(inInfo);
        _inBytes = descriptor.Inputs.Select(t => new byte[t.ElementCount * 4]).ToArray();
    }

    public ModelDescriptor Descriptor { get; }

    public void Run(ReadOnlySpan<TensorInput> inputs, Span<TensorOutput> outputs)
    {
        for (var i = 0; i < inputs.Length; i++)
        {
            MemoryMarshal.AsBytes(inputs[i].Data.Span).CopyTo(_inBytes[i]);
            _input.SetTensorData(i, _inBytes[i]);
        }
        using var result = _shot.Invoke(_input);
        for (var i = 0; i < outputs.Length; i++)
        {
            var bytes = result.GetTensorData(i);
            MemoryMarshal.Cast<byte, float>(bytes.AsSpan()).CopyTo(outputs[i].Data.Span);
        }
    }

    public void Dispose()
    {
        _input.Dispose();
        _inInfo.Dispose();
        _shot.Dispose();
    }
}
