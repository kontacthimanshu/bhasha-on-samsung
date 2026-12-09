// Language-feature polyfills for netstandard2.1 and Tizen TFMs (not .NET Core).
// They contain no behaviour; they only let the C# compiler emit records and init accessors.
#pragma warning disable IDE0130
namespace System.Runtime.CompilerServices
{
    internal static class IsExternalInit { }
}
