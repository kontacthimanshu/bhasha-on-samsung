using AirLearning.Capture.Companion;
using AirLearning.Capture.Companion.Protocol;
using AirLearning.Capture.Companion.Security;
using AirLearning.Capture.Contracts;
using AirLearning.Core.Diagnostics;
using AirLearning.Core.Settings;
using AirLearning.Tv.Navigation;
using AirLearning.Tv.Ui;
using Tizen.NUI;
using Tizen.NUI.BaseComponents;

namespace AirLearning.Tv.Screens;

/// <summary>
/// Camera setup (T056): choose the path, pair a companion with numeric comparison, list cameras with
/// their modes, start a preview. Every failure is explained in plain language with a way to retry.
/// </summary>
internal sealed class CameraSetupScreen : Screen
{
    private const int DefaultPort = 47800;
    private readonly AppServices _services;
    private readonly View _content;
    private readonly TextLabel _status;
    private View? _focus;
    private TaskCompletionSource<bool>? _sasAnswer;
    private CancellationTokenSource? _cts;
    private string? _autoCameraId;

    /// <summary>"Try again" after a fault: reconnects the same path and starts the last camera without asking again.</summary>
    public static CameraSetupScreen Reconnect(AppServices services)
    {
        var screen = new CameraSetupScreen(services) { _autoCameraId = services.Config.CameraId };
        _ = services.Config.CameraPath == CameraPath.Direct ? screen.ConnectDirectAsync() : screen.ConnectCompanionAsync();
        return screen;
    }

    public CameraSetupScreen(AppServices services)
    {
        _services = services;
        BackgroundColor = Theme.Background;
        var root = Widgets.Column(30);
        root.Position = new Position(160, 90);
        root.Size = new Size(1600, 900);
        root.WidthResizePolicy = ResizePolicyType.Fixed;
        root.Add(Widgets.Label("Camera setup", Theme.Title, Theme.Accent));
        _status = Widgets.Label("", Theme.Body, Theme.Muted);
        root.Add(_status);
        _content = Widgets.Column(24);
        root.Add(_content);
        Add(root);
        ShowHome();
    }

    protected override View? InitialFocus => _focus;

    private void SetContent(string status, params View[] views)
    {
        _status.Text = status;
        foreach (var child in _content.Children.ToList()) { _content.Remove(child); child.Dispose(); }
        foreach (var v in views) _content.Add(v);
        _focus = views.FirstOrDefault(v => v.Focusable) ?? views.SelectMany(v => v.Children).FirstOrDefault(c => c.Focusable);
        if (_focus is not null) FocusManager.Instance.SetCurrentFocusView(_focus);
    }

    // ------------------------------------------------------------ home
    private void ShowHome()
    {
        var buttons = new List<FocusButton>();
        var paired = _services.Config.PairedCompanion;
        if (paired is not null)
        {
            var connect = new FocusButton($"Use camera device at {paired.Host}", 900);
            connect.Activated += async (_, _) => await ConnectCompanionAsync();
            buttons.Add(connect);
        }
        var pair = new FocusButton(paired is null ? "Pair a camera device (companion)" : "Pair a different camera device", 900);
        pair.Activated += (_, _) => ShowPairEntry();
        buttons.Add(pair);
        if (AppServices.DirectCameraBuild)
        {
            var direct = new FocusButton("Use a camera plugged into this TV", 900);
            direct.Activated += async (_, _) => await ConnectDirectAsync();
            buttons.Add(direct);
        }
        Widgets.ChainVertically(buttons.ToArray());
        SetContent(paired is null
            ? "Connect a webcam (or a DSLR through an HDMI capture adapter) to a PC or mini-PC on the same home network and start the PXR companion on it. Then pair it here."
            : "Choose how to connect the camera.", buttons.ToArray());
    }

    // ------------------------------------------------------------ pairing
    /// <summary>
    /// Finds companions on the home network by broadcast and lists them, so nobody types an IP address with the
    /// remote. Typing the address stays available for networks that block broadcasts (some guest or mesh Wi-Fi).
    /// </summary>
    private void ShowPairEntry() => _ = FindCompanionsAsync();

    private async Task FindCompanionsAsync()
    {
        SetContent("Looking for the PXR companion on your home network …");
        IReadOnlyList<DiscoveredCompanion> found;
        try { found = await CompanionDiscoveryClient.FindAsync(TimeSpan.FromSeconds(2.5), CancellationToken.None); }
        catch (Exception e) { DevLog.Error("companion discovery", e); found = Array.Empty<DiscoveredCompanion>(); }
        DevLog.Info($"Companion discovery: {found.Count} found {string.Join(", ", found.Select(c => c.Host + ":" + c.Port))}");

        var buttons = new List<FocusButton>();
        foreach (var c in found)
        {
            var b = new FocusButton($"Pair with the camera device at {c.Host}  (ID {c.ShortId})", 1100);
            b.Activated += async (_, _) => await PairAsync(c.Host, c.Port);
            buttons.Add(b);
        }
        var again = new FocusButton("Search again", 700);
        again.Activated += (_, _) => ShowPairEntry();
        var manual = new FocusButton("Type the address instead", 700);
        manual.Activated += (_, _) => ShowManualPairEntry();
        var back = new FocusButton("Back", 700);
        back.Activated += (_, _) => ShowHome();
        buttons.AddRange(new[] { again, manual, back });
        Widgets.ChainVertically(buttons.ToArray());
        SetContent(found.Count > 0
            ? "Choose the camera device. Its ID is shown in the companion window."
            : "No camera device was found. Check that the PXR companion is running on a PC on the same Wi-Fi, then search again.",
            buttons.ToArray());
    }

    private void ShowManualPairEntry()
    {
        var host = new TextField
        {
            PlaceholderText = "Companion IP address, e.g. 192.168.1.20",
            Text = _services.Config.PairedCompanion?.Host ?? "",
            PixelSize = Theme.Body,
            TextColor = Theme.Text,
            BackgroundColor = Theme.Panel,
            Size = new Size(900, 90),
            Focusable = true,
        };
        var port = new TextField
        {
            PlaceholderText = "Port",
            Text = DefaultPort.ToString(),
            PixelSize = Theme.Body,
            TextColor = Theme.Text,
            BackgroundColor = Theme.Panel,
            Size = new Size(300, 90),
            Focusable = true,
        };
        var start = new FocusButton("Start pairing", 600);
        var back = new FocusButton("Back", 300);
        Widgets.ChainVertically(host, port, start);
        Widgets.ChainHorizontally(start, back);
        var row = Widgets.Row();
        row.Add(start);
        row.Add(back);
        start.Activated += async (_, _) =>
        {
            if (!int.TryParse(port.Text, out var p)) p = DefaultPort;
            await PairAsync(host.Text.Trim(), p);
        };
        back.Activated += (_, _) => ShowPairEntry();
        SetContent("Enter the address shown in the companion window (\"Enter on TV\"). Press OK on a box to type.", host, port, row);
    }

    private async Task PairAsync(string host, int port)
    {
        if (string.IsNullOrWhiteSpace(host)) { _status.Text = "Please enter the companion's IP address."; return; }
        _cts?.Cancel();
        _cts = new CancellationTokenSource();
        SetContent($"Contacting {host}:{port} …");
        try
        {
            var client = new CompanionPairingClient(_services.Secrets);
            // The client calls back from a network thread; the SAS screen is built on the UI thread.
            var outcome = await client.PairAsync(host, port, (sas, ct) => UiThread.InvokeAsync(() => ShowSasAsync(sas, ct)), _cts.Token);
            _services.UpdateConfig(c => c with { PairedCompanion = outcome.Companion, CameraPath = CameraPath.Companion });
            _services.Diagnostics.Record(new DiagnosticEvent(DiagnosticEventKind.CompanionConnected, "paired"));
            ShowHome();
            _status.Text = "Paired. The connection is encrypted and locked to this camera device.";
        }
        catch (PairingAbortedException e)
        {
            DevLog.Error("pairing", e);
            _services.Diagnostics.Record(new DiagnosticEvent(DiagnosticEventKind.CompanionAuthFailed, "pairing-aborted"));
            ShowError(e.Message, () => ShowPairEntry());
        }
    }

    private Task<bool> ShowSasAsync(string sas, CancellationToken ct)
    {
        _sasAnswer = new TaskCompletionSource<bool>();
        ct.Register(() => _sasAnswer.TrySetCanceled());
        var code = Widgets.Label($"{sas.Substring(0, 3)} {sas.Substring(3)}", 140, Theme.Accent, wrap: false);
        var match = new FocusButton("Numbers match", 520);
        var differ = new FocusButton("Numbers differ", 520);
        Widgets.ChainHorizontally(match, differ);
        var row = Widgets.Row();
        row.Add(match);
        row.Add(differ);
        match.Activated += (_, _) => { _status.Text = "Waiting for the companion to confirm …"; _sasAnswer.TrySetResult(true); };
        differ.Activated += (_, _) => _sasAnswer.TrySetResult(false);
        SetContent("Compare this number with the number shown on the companion. Confirm on BOTH devices.", code, row);
        FocusManager.Instance.SetCurrentFocusView(match);
        return _sasAnswer.Task;
    }

    // ------------------------------------------------------------ connect & choose camera
    private async Task ConnectCompanionAsync()
    {
        var provider = _services.CreateCompanionProvider();
        if (provider is null) { ShowPairEntry(); return; }
        await ChooseCameraAsync(provider, $"Connecting to {_services.Config.PairedCompanion!.Host} …", relocate: RelocateCompanionAsync);
    }

    /// <summary>
    /// The paired companion didn't answer at its saved address, usually because the router gave the PC a new IP.
    /// Finds the same companion by discovery and connects there. The new address is saved only after that connection
    /// succeeds; it must present the pinned certificate and accept the pairing secret (see <see cref="CompanionRelocation"/>).
    /// Returns false when the companion isn't found, so the caller shows its error.
    /// </summary>
    private async Task<bool> RelocateCompanionAsync()
    {
        if (_services.Config.PairedCompanion is not { } paired) return false;
        SetContent($"The camera device did not answer at {paired.Host}. Looking for it on your home network …");
        IReadOnlyList<DiscoveredCompanion> found;
        try { found = await CompanionDiscoveryClient.FindAsync(TimeSpan.FromSeconds(2.5), CancellationToken.None); }
        catch (Exception e) { DevLog.Error("companion rediscovery", e); return false; }

        var moved = CompanionRelocation.FindMoved(paired, found);
        DevLog.Info(moved is null
            ? $"Companion rediscovery: not found ({found.Count} answered)"
            : $"Companion rediscovery: {paired.Host}:{paired.Port} -> {moved.Host}:{moved.Port}");
        if (moved is null) return false;

        var relocated = CompanionRelocation.MovedTo(paired, moved);
        await ChooseCameraAsync(_services.CreateCompanionProvider(relocated), $"Found it at {moved.Host}. Connecting …",
            onConnected: () => _services.UpdateConfig(c =>
                c.PairedCompanion?.CompanionId == relocated.CompanionId ? c with { PairedCompanion = relocated } : c));
        return true;
    }

    private async Task ConnectDirectAsync()
    {
#if DIRECT_CAMERA
        var provider = new AirLearning.Tizen.Camera.TizenCameraProvider(
            () => AirLearning.Tizen.Camera.TizenCameraDisplay.ForWindow(Window.Instance));
        await ChooseCameraAsync(provider, "Looking for cameras connected to this TV …");
#else
        await Task.CompletedTask;
        ShowError("This build does not include the direct TV camera path. Use a companion device.", ShowHome);
#endif
    }

    /// <param name="relocate">Tried once when the device can't be reached; true if it took over the flow.</param>
    /// <param name="onConnected">Runs once the device has answered with its cameras.</param>
    private async Task ChooseCameraAsync(ICameraProvider provider, string busy,
        Func<Task<bool>>? relocate = null, Action? onConnected = null)
    {
        SetContent(busy);
        var choices = new List<(CameraDevice Device, CaptureMode Mode)>();
        try
        {
            // The companion probes its cameras once at start-up; a TV that connects right after may wait for that probe.
            using var cts = new CancellationTokenSource(TimeSpan.FromSeconds(60));
            await foreach (var d in provider.DiscoverAsync(cts.Token))
            {
                var caps = await provider.GetCapabilitiesAsync(d, cts.Token);
                var best = caps.Modes.Where(m => m.Height <= 720).OrderByDescending(m => m.Width * m.Height).ThenByDescending(m => m.Fps).FirstOrDefault()
                           ?? caps.Modes.FirstOrDefault();
                if (best is not null) choices.Add((d, best));
            }
        }
        catch (Exception e) when (e is CameraUnauthorizedException or CameraDisconnectedException or CameraNotSupportedException or OperationCanceledException)
        {
            DevLog.Error($"camera discovery (TV clock UTC {DateTimeOffset.UtcNow:O})", e);
            await provider.DisposeAsync();
            // Unreachable (refused, no route, or no answer in time): the companion may have a new address.
            if (e is (CameraDisconnectedException or OperationCanceledException) && relocate is not null && await relocate()) return;
            var msg = e is OperationCanceledException ? "The camera device did not answer in time. Check that it is running and on the same network." : e.Message;
            _services.Diagnostics.Record(new DiagnosticEvent(DiagnosticEventKind.Error, e.GetType().Name));
            ShowError(msg, ShowHome);
            return;
        }

        if (choices.Count == 0)
        {
            await provider.DisposeAsync();
            ShowError("No camera was found. Check the USB cable (or the HDMI capture adapter and that the camera is on), then try again.", ShowHome);
            return;
        }
        onConnected?.Invoke();

        if (_autoCameraId is { } last && choices.FirstOrDefault(c => c.Device.Id == last) is { Device: not null } again)
        {
            _autoCameraId = null;
            await StartAsync(provider, again.Device, again.Mode);
            return;
        }

        var buttons = choices.Select(c =>
        {
            var label = $"{c.Device.Name}  —  {c.Mode.Width}×{c.Mode.Height} @ {c.Mode.Fps:0} fps  ({Describe(c.Device)})";
            var b = new FocusButton(label, 1500);
            b.Activated += async (_, _) => await StartAsync(provider, c.Device, c.Mode);
            return b;
        }).ToArray();
        Widgets.ChainVertically(buttons);
        SetContent("Choose a camera:", buttons);
    }

    private static string Describe(CameraDevice d) => d.CapturePath switch
    {
        CapturePath.CompanionHdmiUvc => $"{d.Category} via HDMI capture",
        CapturePath.TvDirect => "connected to the TV",
        _ => d.Category.ToString(),
    };

    private async Task StartAsync(ICameraProvider provider, CameraDevice device, CaptureMode mode)
    {
        SetContent($"Starting {device.Name} …");
        try
        {
            var session = await provider.OpenAsync(device,
                new CaptureRequest(mode, _services.Session, Mirror: _services.Config.PreviewMode == PreviewMode.Mirrored), CancellationToken.None);
            _services.ActiveProvider = provider;
            _services.ActiveCapture = session;
            _services.ActiveDevice = device;
            _services.Session.MarkCaptureStarted(session);
            _services.UpdateConfig(c => c with { CameraId = device.Id });
            _services.Diagnostics.Record(new DiagnosticEvent(DiagnosticEventKind.CaptureStarted, device.CapturePath.ToString()));
            Navigator.Push(new LivePreviewScreen(_services));
        }
        catch (Exception e) when (e is CameraUnauthorizedException or CameraDisconnectedException or CameraNotSupportedException or InvalidOperationException)
        {
            DevLog.Error("camera start", e);
            await provider.DisposeAsync();
            ShowError(e.Message, ShowHome);
        }
    }

    private void ShowError(string message, Action retry)
    {
        var again = new FocusButton("Try again", 520);
        again.Activated += (_, _) => retry();
        SetContent(message, again);
        _status.TextColor = Theme.Warning;
        again.Activated += (_, _) => _status.TextColor = Theme.Muted;
    }

    public override bool OnRemoteKey(string keyName, bool down)
    {
        if (!down && RemoteKeys.IsBack(keyName) && _sasAnswer is { Task.IsCompleted: false })
        {
            _sasAnswer.TrySetResult(false);
            return true;
        }
        return false;
    }

    public override Task OnClosingAsync()
    {
        _cts?.Cancel();
        return Task.CompletedTask;
    }
}
