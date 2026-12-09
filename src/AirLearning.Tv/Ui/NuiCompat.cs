using System;
using System.Reflection;
using Tizen.NUI;
using Tizen.NUI.BaseComponents;

namespace AirLearning.Tv.Ui;

/// <summary>
/// TizenFX members whose binary signature changed between API levels. The app compiles against API 8
/// (Tizen 6.5) so that one package runs on 2022+ TVs. A direct call to such a member breaks on newer TVs
/// with MissingMethodException: <c>View.CornerRadius</c> is a float in API 8 and a Vector4 from API 9
/// (seen on a Tizen 8.0 Q60C, 2026-12-09). Members listed here resolve the runtime signature once.
/// The architecture test <c>TizenApiCompatibilityTests</c> keeps direct uses of these members out of the app.
/// </summary>
internal static class NuiCompat
{
    private static readonly PropertyInfo? CornerRadiusProperty = typeof(View).GetProperty("CornerRadius");

    /// <summary>Sets a uniform corner radius on any TizenFX API level; returns the view for initialiser chains.</summary>
    public static T Rounded<T>(this T view, float radius) where T : View
    {
        var p = CornerRadiusProperty;
        if (p is null || !p.CanWrite) return view;
        object value = p.PropertyType == typeof(float) ? radius : new Vector4(radius, radius, radius, radius);
        try { p.SetValue(view, value); }
        catch (ArgumentException) { /* unknown future type: leave square corners rather than fail */ }
        return view;
    }
}
