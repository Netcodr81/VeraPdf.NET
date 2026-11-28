using System.Reflection;
using VeraPdf.Library.Profiles;

namespace VeraPdf.Library.Tests;

public class Phase3ResourceBaselineTests
{
    [Fact]
    public void BundledProfilesAndReleaseResourceAreManifestResources()
    {
        var assembly = typeof(BuiltInProfiles).Assembly;
        var resources = assembly.GetManifestResourceNames();

        var profileResources = resources
            .Where(name => name.StartsWith("VeraPdf.Library.Profiles.", StringComparison.Ordinal)
                        && name.EndsWith(".xml", StringComparison.Ordinal))
            .ToArray();

        Assert.Equal(15, profileResources.Length);
        Assert.Equal(BuiltInProfiles.Names.Count, profileResources.Length);
        Assert.Contains(profileResources, name => name.EndsWith(".PDFA-1B.xml", StringComparison.Ordinal));
        Assert.Contains(profileResources, name => name.EndsWith(".PDFUA-2-ISO32005.xml", StringComparison.Ordinal));

        foreach (var name in BuiltInProfiles.Names)
        {
            using var stream = assembly.GetManifestResourceStream("VeraPdf.Library.Profiles." + name + ".xml");
            Assert.NotNull(stream);
            var profile = ProfileReader.Read(stream);
            Assert.False(string.IsNullOrEmpty(profile.Flavour));
            Assert.NotNull(profile.Details);
        }

        Assert.Contains(resources, name =>
            name.Equals("org.verapdf.release.library.properties", StringComparison.Ordinal));
    }

    [Fact]
    public void LocalRedistributionLicensesArePresent()
    {
        var directory = FindLibraryDirectory();
        var licenses = Path.Combine(directory, "licenses");

        Assert.True(File.Exists(Path.Combine(licenses, "LICENSE.GPL")));
        Assert.True(File.Exists(Path.Combine(licenses, "LICENSE.MPL")));
        Assert.True(File.Exists(Path.Combine(licenses, "LICENSE.XMP.txt")));
    }

    [Fact]
    public void PackageProjectIncludesCoreDocumentationAndLicenses()
    {
        var directory = FindLibraryDirectory();
        var project = File.ReadAllText(Path.Combine(directory, "src",
            "VeraPdf.Library.Core", "VeraPdf.Library.Core.csproj"));

        Assert.Contains("THIRD-PARTY-NOTICES.md", project, StringComparison.Ordinal);
        Assert.Contains("licenses\\LICENSE.GPL", project, StringComparison.Ordinal);
        Assert.Contains("licenses\\LICENSE.MPL", project, StringComparison.Ordinal);
        Assert.Contains("licenses\\LICENSE.XMP.txt", project, StringComparison.Ordinal);
        Assert.Contains("docs\\port-inventory.md", project, StringComparison.Ordinal);
        Assert.Contains("docs\\compatibility-baseline.md", project, StringComparison.Ordinal);
    }

    private static string FindLibraryDirectory()
    {
        for (var directory = new DirectoryInfo(AppContext.BaseDirectory);
             directory is not null;
             directory = directory.Parent)
        {
            if (File.Exists(Path.Combine(directory.FullName, "VeraPdfNet.slnx"))
                && Directory.Exists(Path.Combine(directory.FullName, "src", "VeraPdfNet.Library")))
            {
                return Path.Combine(directory.FullName, "src", "VeraPdfNet.Library");
            }
        }

        throw new InvalidOperationException("Could not locate the VeraPdfNet.Library project directory.");
    }
}
