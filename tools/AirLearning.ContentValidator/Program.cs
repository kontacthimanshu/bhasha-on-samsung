using AirLearning.Education.Content;
using AirLearning.Languages.English;
using AirLearning.Languages.Hindi;
using AirLearning.Recognition.Numbers;

// Content package validator CLI (T144).
// Usage: dotnet run --project tools/AirLearning.ContentValidator -- content/en content/hi content/numbers [--verbose]
// Exit code: 0 when every package is Valid (drafts included), 1 when any is Invalid, 2 on a usage error.
var verbose = args.Contains("--verbose");
var dirs = args.Where(a => !a.StartsWith("--", StringComparison.Ordinal)).ToList();
if (dirs.Count == 0)
{
    Console.Error.WriteLine("usage: AirLearning.ContentValidator <package-dir>... [--verbose]");
    return 2;
}

var validator = new ContentPackageValidator(new[] { new EnglishScriptPack().Definition, new DevanagariScriptPack().Definition, DigitScripts.Latn, DigitScripts.Deva });
var anyInvalid = false;
foreach (var dir in dirs)
{
    if (!File.Exists(Path.Combine(dir, "package.json")))
    {
        Console.WriteLine($"{dir}: Invalid\n  ERROR [missing] no package.json");
        anyInvalid = true;
        continue;
    }
    var r = validator.ValidateDirectory(dir);
    var state = !r.IsValid ? "Invalid" : r.IsActivatable ? "Valid (activatable)" : "Valid (not activatable: draft)";
    Console.WriteLine($"{dir}: {r.Package?.PackageId} {r.Package?.Version} — {state}");
    foreach (var d in r.Diagnostics.Where(d => verbose || d.Severity == DiagnosticSeverity.Error).Take(verbose ? int.MaxValue : 50))
        Console.WriteLine($"  {d}");
    var hidden = r.Errors.Count() - 50;
    if (!verbose && hidden > 0) Console.WriteLine($"  … {hidden} more errors (use --verbose)");
    anyInvalid |= !r.IsValid;
}
return anyInvalid ? 1 : 0;
