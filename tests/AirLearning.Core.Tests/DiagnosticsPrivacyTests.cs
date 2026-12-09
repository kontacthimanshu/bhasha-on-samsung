using System.Reflection;
using AirLearning.Core.Diagnostics;
using AirLearning.Core.Primitives;

namespace AirLearning.Core.Tests;

/// <summary>T166: nothing reachable from a diagnostics snapshot can carry positions, pixels or landmarks.</summary>
public class DiagnosticsPrivacyTests
{
    private static readonly string[] Forbidden = { "Point", "Pxr", "Image", "Frame", "Landmark", "Pixel", "Trajectory", "Stroke", "Rect" };

    [Fact]
    public void SnapshotGraph_HasNoSpatialOrImageFields()
    {
        var seen = new HashSet<Type>();
        var queue = new Queue<Type>(new[] { typeof(DiagnosticsSnapshot) });
        while (queue.Count > 0)
        {
            var t = queue.Dequeue();
            if (!seen.Add(t) || t.IsPrimitive || t == typeof(string) || t.IsEnum || t == typeof(decimal)) continue;
            Assert.DoesNotContain(Forbidden, f => t.Name.Contains(f, StringComparison.OrdinalIgnoreCase));
            Assert.NotEqual(typeof(Point2), t);
            if (t.IsGenericType) foreach (var a in t.GetGenericArguments()) queue.Enqueue(a);
            if (t.IsArray) queue.Enqueue(t.GetElementType()!);
            if (t.Namespace?.StartsWith("System", StringComparison.Ordinal) == true) continue;
            foreach (var p in t.GetProperties(BindingFlags.Public | BindingFlags.Instance))
            {
                Assert.DoesNotContain(Forbidden, f => p.Name.Contains(f, StringComparison.OrdinalIgnoreCase));
                queue.Enqueue(p.PropertyType);
            }
            foreach (var f in t.GetFields(BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance))
                queue.Enqueue(f.FieldType);
        }
        Assert.Contains(typeof(DiagnosticEvent), seen);
    }
}
