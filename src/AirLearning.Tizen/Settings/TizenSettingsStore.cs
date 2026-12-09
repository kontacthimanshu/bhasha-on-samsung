using AirLearning.Core.Settings;
using Tizen.Applications;

namespace AirLearning.Tizen.Settings;

/// <summary>Parent settings in Tizen <c>Preference</c> (T049). Only <see cref="ParentConfiguration"/>; secrets are rejected.</summary>
public sealed class TizenSettingsStore : ISettingsStore
{
    private const string Key = "parent-config.v1";

    public ParentConfiguration Load() =>
        Preference.Contains(Key) ? SettingsSerializer.FromJson(Preference.Get<string>(Key)) : new ParentConfiguration();

    public void Save(ParentConfiguration configuration) => Preference.Set(Key, SettingsSerializer.ToJson(configuration));
}
