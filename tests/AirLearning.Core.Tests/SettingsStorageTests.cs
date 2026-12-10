using AirLearning.Core.Privacy;
using AirLearning.Core.Settings;

namespace AirLearning.Core.Tests;

public class SettingsStorageTests
{
    [Fact]
    public void ParentConfiguration_RoundTrips_AndIsTheOnlyPersistableType()
    {
        var cfg = new ParentConfiguration
        {
            Language = "hi",
            PenMechanism = PenMechanism.Remote,
            RemoteHoldMs = 300,
            PairedCompanion = new PairedCompanion(new string('a', 64), "Companion", "c1", "192.168.1.5", 47800),
        };
        var back = SettingsSerializer.FromJson(SettingsSerializer.ToJson(cfg));
        Assert.Equal(cfg with { PairedCompanion = null }, back with { PairedCompanion = null });
        Assert.Equal(cfg.PairedCompanion, back.PairedCompanion);
        Assert.True(new DefaultPrivacyPolicy().MayPersist(typeof(ParentConfiguration)));
    }

    [Fact]
    public void OldSettings_WithThePinchDefault_MoveToFingerFold_ButAChoiceMadeLaterIsKept()
    {
        Assert.Equal(PenMechanism.FingerFold, SettingsSerializer.FromJson("{\"penMechanism\":\"Pinch\"}").PenMechanism);
        Assert.Equal(PenMechanism.Dwell, SettingsSerializer.FromJson("{\"penMechanism\":\"Dwell\"}").PenMechanism);
        var chosen = SettingsSerializer.ToJson(new ParentConfiguration { PenMechanism = PenMechanism.Pinch });
        Assert.Equal(PenMechanism.Pinch, SettingsSerializer.FromJson(chosen).PenMechanism);
    }

    [Fact]
    public void SecretLookingKeys_AreRejected()
    {
        Assert.Throws<InvalidOperationException>(() => SettingsSerializer.GuardNoSecrets("{\"pairingSecret\":\"abc\"}"));
        Assert.Throws<InvalidOperationException>(() => SettingsSerializer.GuardNoSecrets("{\"a\":{\"sessionToken\":1}}"));
        SettingsSerializer.GuardNoSecrets(SettingsSerializer.ToJson(new ParentConfiguration()));
    }

    [Fact]
    public void Corrupt_Or_Missing_Settings_YieldDefaults_AndOutOfRangeIsClamped()
    {
        Assert.Equal(new ParentConfiguration(), SettingsSerializer.FromJson(null));
        Assert.Equal(new ParentConfiguration(), SettingsSerializer.FromJson("{not json"));
        Assert.Equal(600, SettingsSerializer.FromJson("{\"remoteHoldMs\":99999}").RemoteHoldMs);
    }

    [Fact]
    public void EncryptedFileSecretStore_RoundTrips_AndDetectsTampering()
    {
        var dir = Path.Combine(Path.GetTempPath(), "pxr-secrets-" + Guid.NewGuid().ToString("N"));
        try
        {
            var key = new byte[64];
            new Random(1).NextBytes(key);
            var store = new EncryptedFileSecretStore(dir, key);
            var secret = Enumerable.Range(0, 32).Select(i => (byte)i).ToArray();
            store.Set("companion.pairing.x", secret);
            Assert.True(store.TryGet("companion.pairing.x", out var back));
            Assert.Equal(secret, back);

            var file = Directory.GetFiles(dir).Single();
            Assert.DoesNotContain(Convert.ToBase64String(secret), File.ReadAllText(file));
            var bytes = File.ReadAllBytes(file);
            bytes[20] ^= 0xFF;
            File.WriteAllBytes(file, bytes);
            Assert.False(store.TryGet("companion.pairing.x", out _));

            var otherKey = new byte[64];
            store.Set("k", secret);
            Assert.False(new EncryptedFileSecretStore(dir, otherKey).TryGet("k", out _));
            store.Remove("k");
            Assert.False(store.TryGet("k", out _));
        }
        finally
        {
            Directory.Delete(dir, true);
        }
    }
}
