using System;
using System.Threading;
using System.Threading.Tasks;

namespace AirLearning.Tv.Ui;

/// <summary>
/// NUI (DALi) objects may only be created or changed on the main thread. Elsewhere DALi throws
/// "ThreadLocalStorage is null", which crashed pairing on the Tizen 8.0 Q60C on 2026-12-09.
/// Library code (capture, recognition, feedback, session) uses ConfigureAwait(false) on purpose, so its callbacks
/// and events can arrive on thread-pool threads. Every handler that touches UI and is called from library code goes
/// through <see cref="Run"/> or <see cref="InvokeAsync{T}"/>.
/// </summary>
internal static class UiThread
{
    private static SynchronizationContext? _context;
    private static int _mainThreadId;

    /// <summary>Called once from App.OnCreate, on the main thread.</summary>
    public static void Capture()
    {
        _context = SynchronizationContext.Current;
        _mainThreadId = Environment.CurrentManagedThreadId;
    }

    public static bool IsMainThread => _context is null || Environment.CurrentManagedThreadId == _mainThreadId;

    /// <summary>Runs inline on the main thread, otherwise posts there. Exceptions go to DevLog, never to a pool thread.</summary>
    public static void Run(Action action)
    {
        if (IsMainThread) { action(); return; }
        _context!.Post(_ =>
        {
            try { action(); }
            catch (Exception ex) { DevLog.Error("UiThread.Run", ex); throw; }
        }, null);
    }

    /// <summary>Runs a UI-creating function on the main thread and returns its result to any caller.</summary>
    public static Task<T> InvokeAsync<T>(Func<Task<T>> func)
    {
        if (IsMainThread) return func();
        var tcs = new TaskCompletionSource<T>(TaskCreationOptions.RunContinuationsAsynchronously);
        _context!.Post(async _ =>
        {
            try { tcs.TrySetResult(await func()); }
            catch (OperationCanceledException) { tcs.TrySetCanceled(); }
            catch (Exception ex) { tcs.TrySetException(ex); }
        }, null);
        return tcs.Task;
    }

    /// <summary>Wraps an event handler so it always runs on the main thread.</summary>
    public static EventHandler<T> Handler<T>(EventHandler<T> handler) => (s, e) => Run(() => handler(s, e));
}
