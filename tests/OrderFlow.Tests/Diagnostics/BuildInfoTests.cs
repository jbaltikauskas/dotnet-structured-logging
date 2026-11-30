using System.Reflection.Emit;

namespace OrderFlow.Tests.Diagnostics;

public sealed class BuildInfoTests
{
    [Test]
    public async Task FromAssembly_ReadsAssemblyAndFileVersion()
    {
        // Arrange
        Assembly assembly = typeof(LogEvents).Assembly;

        // Act
        var info = BuildInfo.FromAssembly(assembly);

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(info.AssemblyVersion).IsEqualTo(assembly.GetName().Version!.ToString());
            await Assert.That(info.FileVersion)
                .IsEqualTo(assembly.GetCustomAttribute<AssemblyFileVersionAttribute>()!.Version);
            await Assert.That(info.BuildType).IsEqualTo(ReadMetadata(assembly, BuildInfo.BuildTypeMetadataKey));
            await Assert.That(info.BuildDate).IsEqualTo(ReadMetadata(assembly, BuildInfo.BuildDateMetadataKey));
            await Assert.That(info.BuildDate).IsNotEqualTo(BuildInfo.UnknownMetadata);
        }
    }

    private static string ReadMetadata(Assembly assembly, string key) =>
        assembly.GetCustomAttributes<AssemblyMetadataAttribute>().Single(a => a.Key == key).Value!;

    [Test]
    public async Task FromAssembly_FallsBack_WhenTheAssemblyHasNoVersionOrBuildMetadata()
    {
        // Arrange: a dynamic assembly carries no AssemblyFileVersionAttribute
        var assembly = AssemblyBuilder.DefineDynamicAssembly(
            new AssemblyName("NoVersionAssembly"), AssemblyBuilderAccess.Run);

        // Act
        var info = BuildInfo.FromAssembly(assembly);

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(info.FileVersion).IsEqualTo(BuildInfo.UnknownVersion);
            await Assert.That(info.BuildType).IsEqualTo(BuildInfo.UnknownMetadata);
            await Assert.That(info.BuildDate).IsEqualTo(BuildInfo.UnknownMetadata);
        }
    }

    [Test]
    public async Task FromAssembly_RejectsNull()
    {
        await Assert.That(() => BuildInfo.FromAssembly(null!)).Throws<ArgumentNullException>();
    }

    [Test]
    public async Task Current_IsComputedOnceFromTheOrderFlowAssembly()
    {
        using (Assert.Multiple())
        {
            await Assert.That(BuildInfo.Current).IsSameReferenceAs(BuildInfo.Current);
            await Assert.That(BuildInfo.Current).IsEqualTo(BuildInfo.FromAssembly(typeof(LogEvents).Assembly));
        }
    }

    [Test]
    public async Task ToScope_ExposesVersionsBuildTypeAndDateAndIsCached()
    {
        // Arrange
        BuildInfo info = new("2.1.0.0", "2.1.0.77", "Production", "2026-11-27 10:00:00");

        // Act
        StructuredScope scope = info.ToScope();

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(scope.ToString()).IsEqualTo(
                "AssemblyVersion=2.1.0.0, FileVersion=2.1.0.77, VSTSBuildType=Production, VSTS.Build.Date=2026-11-27 10:00:00");
            await Assert.That(scope.Select(pair => pair.Key))
                .IsEquivalentTo(["AssemblyVersion", "FileVersion", "VSTSBuildType", "VSTS.Build.Date"], CollectionOrdering.Matching);
            await Assert.That(info.ToScope()).IsSameReferenceAs(scope);
        }
    }
}
