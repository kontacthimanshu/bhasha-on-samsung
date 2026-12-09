using System.Security.AccessControl;
using System.Security.Principal;
using AirLearning.Companion.Server;

namespace AirLearning.Capture.Tests;

/// <summary>T201: the companion private key and pairing secrets are readable by the current user only.</summary>
public class CompanionSecretFileTests
{
    [Fact]
    public void PrivateKeyAndPairings_AreOwnerOnly()
    {
        var dir = Directory.CreateTempSubdirectory("comp-sec").FullName;
        try
        {
            var config = CompanionConfig.LoadOrCreate(dir);
            config.AddPairing(new byte[32], "test-tv");
            foreach (var name in new[] { "companion.pfx", "pairings.json" })
            {
                var path = Path.Combine(dir, name);
                if (OperatingSystem.IsWindows())
                {
                    var acl = new FileInfo(path).GetAccessControl();
                    Assert.True(acl.AreAccessRulesProtected, $"{name} still inherits ACEs");
                    var rules = acl.GetAccessRules(true, true, typeof(SecurityIdentifier)).Cast<FileSystemAccessRule>().ToList();
                    Assert.Single(rules);
                    Assert.Equal(WindowsIdentity.GetCurrent().User, rules[0].IdentityReference);
                }
                else
                {
                    Assert.Equal(UnixFileMode.UserRead | UnixFileMode.UserWrite, File.GetUnixFileMode(path));
                }
            }
        }
        finally { Directory.Delete(dir, true); }
    }
}
