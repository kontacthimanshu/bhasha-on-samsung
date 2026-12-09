namespace AirLearning.Companion.Server;

/// <summary>Where the companion operator compares the pairing numbers.</summary>
public interface IOperatorConsole
{
    Task<bool> ConfirmSasAsync(string sas, CancellationToken ct);
    void Info(string message);
}

public sealed class ConsoleOperator : IOperatorConsole
{
    public Task<bool> ConfirmSasAsync(string sas, CancellationToken ct)
    {
        Console.WriteLine();
        Console.WriteLine("==============================================");
        Console.WriteLine($"  PAIRING CODE:  {sas.Substring(0, 3)} {sas.Substring(3)}");
        Console.WriteLine("  Does the TV show exactly the same 6 digits?");
        Console.WriteLine("  Type y + Enter if they MATCH, n + Enter if they differ.");
        Console.WriteLine("==============================================");
        var read = Task.Run(() =>
        {
            while (true)
            {
                var line = Console.ReadLine()?.Trim().ToLowerInvariant();
                if (line is "y" or "yes") return true;
                if (line is null or "n" or "no") return false;
                Console.WriteLine("Please type y or n.");
            }
        });
        var tcs = new TaskCompletionSource<bool>();
        ct.Register(() => tcs.TrySetCanceled());
        return Task.WhenAny(read, tcs.Task).Unwrap();
    }

    public void Info(string message) => Console.WriteLine($"[{DateTime.Now:HH:mm:ss}] {message}");
}
