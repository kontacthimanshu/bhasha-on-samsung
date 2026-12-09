using System.Net.NetworkInformation;
using System.Net.Sockets;
using AirLearning.Capture.Contracts;
using AirLearning.Companion.Capture;
using AirLearning.Companion;
using AirLearning.Companion.Server;

// PXR Air Learning companion (T047).
// Usage: AirLearning.Companion [--port 47800] [--config-dir DIR] [--list-cameras] [--unpair-all]
//                              [--preview-width 960] [--jpeg-quality 70] [--models DIR] [--tv-log]

var port = 47800;
string? configDir = null;
string? modelsDir = null;
var listCameras = false;
var unpairAll = false;
var tvLog = false;
var preview = new PreviewOptions();

for (var i = 0; i < args.Length; i++)
{
    switch (args[i])
    {
        case "--port": port = int.Parse(args[++i]); break;
        case "--config-dir": configDir = args[++i]; break;
        case "--list-cameras": listCameras = true; break;
        case "--unpair-all": unpairAll = true; break;
        case "--preview-width": preview = preview with { MaxWidth = int.Parse(args[++i]) }; break;
        case "--jpeg-quality": preview = preview with { JpegQuality = int.Parse(args[++i]) }; break;
        case "--models": modelsDir = args[++i]; break;
        case "--tv-log": tvLog = true; break;
        case "-h" or "--help":
            Console.WriteLine("AirLearning.Companion [--port N] [--config-dir DIR] [--list-cameras] [--unpair-all] [--preview-width PX] [--jpeg-quality Q] [--models DIR] [--tv-log]");
            return 0;
        default:
            Console.Error.WriteLine($"Unknown option {args[i]} (see --help).");
            return 2;
    }
}

configDir ??= CompanionConfig.DefaultDir;
var config = CompanionConfig.LoadOrCreate(configDir);
var adapters = HdmiCaptureCameraProvider.LoadConfig(configDir);
var hdmi = new HdmiCaptureCameraProvider(adapters);
var providers = new ICameraProvider[] { new UvcCameraProvider(excludedIndices: hdmi.ClaimedIndices), hdmi };

if (unpairAll)
{
    config.ClearPairings();
    Console.WriteLine("All paired TVs removed.");
    return 0;
}

if (listCameras)
{
    foreach (var p in providers)
        await foreach (var d in p.DiscoverAsync(CancellationToken.None))
        {
            var caps = await p.GetCapabilitiesAsync(d, CancellationToken.None);
            Console.WriteLine($"{d.Id,-8} {d.Name}  [{d.Category}, {d.CapturePath}]");
            foreach (var m in caps.Modes) Console.WriteLine($"           {m}");
        }
    return 0;
}

var console = new ConsoleOperator();
var trackerFactory = CompanionTracking.CreateFactory(modelsDir, console);
Console.WriteLine("PXR Air Learning companion");
Console.WriteLine($"  Config dir:   {configDir}");
Console.WriteLine($"  Fingerprint:  {config.FingerprintHex}");
Console.WriteLine($"  Paired TVs:   {config.Pairings.Count}");
foreach (var ip in LocalAddresses()) Console.WriteLine($"  Enter on TV:  {ip}  port {port}");

using var cts = new CancellationTokenSource();
Console.CancelKeyPress += (_, e) => { e.Cancel = true; cts.Cancel(); };
// Developer aid: show what a DEBUG TV build reports (retail TVs give no log access). Off unless --tv-log.
var tvLogTask = tvLog
    ? TvLogListener.RunAsync(TvLogListener.DefaultPort, Path.Combine(configDir, "..", "tv-log.txt"), cts.Token)
    : Task.CompletedTask;
// The TV finds this companion by broadcast, so nobody types an IP address with the remote.
var discoveryTask = DiscoveryResponder.RunAsync(port, config.CompanionId, console.Info, cts.Token);
Console.WriteLine("Press Ctrl+C to stop.");
await new CompanionServer(config, providers, console, preview, trackerFactory).RunAsync(port, cts.Token);
await tvLogTask;
await discoveryTask;
return 0;

static IEnumerable<string> LocalAddresses() =>
    NetworkInterface.GetAllNetworkInterfaces()
        .Where(n => n.OperationalStatus == OperationalStatus.Up && n.NetworkInterfaceType != NetworkInterfaceType.Loopback)
        .SelectMany(n => n.GetIPProperties().UnicastAddresses)
        .Where(a => a.Address.AddressFamily == AddressFamily.InterNetwork && LanFilter.IsAllowed(a.Address))
        .Select(a => a.Address.ToString());
