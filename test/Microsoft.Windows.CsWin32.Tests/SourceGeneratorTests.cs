// Copyright (c) Microsoft Corporation. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using VerifyCS = CSharpSourceGeneratorVerifier;

public class SourceGeneratorTests(ITestOutputHelper logger)
{
    /// <summary>
    /// Verifies runtime reference downloads honor an explicit configuration instead of the root default.
    /// </summary>
    [Fact]
    public void ReferenceRestoreUsesExplicitConfiguration()
    {
        string configPath = Path.GetTempFileName();
        try
        {
            Assert.Equal(configPath, MyReferenceAssemblies.FindNuGetConfigPath(configPath, AppContext.BaseDirectory));
        }
        finally
        {
            File.Delete(configPath);
        }
    }

    /// <summary>
    /// Verifies a broken internal override does not silently fall back to public feeds.
    /// </summary>
    [Fact]
    public void ReferenceRestoreRejectsMissingConfiguration()
    {
        string configPath = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString(), "nuget.config");
        Assert.Throws<FileNotFoundException>(() => MyReferenceAssemblies.FindNuGetConfigPath(configPath, AppContext.BaseDirectory));
    }

    /// <summary>
    /// Verifies community tests find the checkout configuration without an override.
    /// </summary>
    [Fact]
    public void ReferenceRestoreUsesCommunityDefault()
    {
        string configPath = MyReferenceAssemblies.FindNuGetConfigPath(null, AppContext.BaseDirectory);
        Assert.Equal("nuget.config", Path.GetFileName(configPath));
        Assert.True(File.Exists(Path.Combine(Path.GetDirectoryName(configPath)!, "global.json")));
    }

    [Fact]
    public async Task UnparseableNativeMethodsJson()
    {
        await new VerifyCS.Test(logger)
        {
            NativeMethodsTxt = "CreateFile",
#pragma warning disable JSON001 // Invalid JSON pattern -- deliberate point of the test
            NativeMethodsJson = @"{ ""allowMarshaling"": f }",
#pragma warning restore JSON001 // Invalid JSON pattern
            TestState =
            {
                GeneratedSources =
                {
                    // Nothing generated, but no exceptions thrown that would lead Roslyn to disable the source generator in the IDE either.
                },
                ExpectedDiagnostics =
                {
                    new DiagnosticResult(SourceGenerator.OptionsParsingError.Id, DiagnosticSeverity.Error),
                },
            },
        }.RunAsync(TestContext.Current.CancellationToken);
    }

    /// <summary>
    /// Asserts that no warning is produced even without the required reference, when no source is being generated anyway.
    /// </summary>
    [Fact]
    public async Task MissingSystemMemoryReference_NoGeneratedCode()
    {
        await new VerifyCS.Test(logger)
        {
            ReferenceAssemblies = ReferenceAssemblies.NetFramework.Net472.Default.WithNuGetConfigFilePath(MyReferenceAssemblies.NuGetConfigPath),
        }.RunAsync(TestContext.Current.CancellationToken);
    }

    /// <summary>
    /// Asserts that a warning is produced when targeting a framework that our generated code requires the System.Memory reference for, but the reference is missing.
    /// </summary>
    [Fact]
    public async Task MissingSystemMemoryReference_WithGeneratedCode_NetFx472()
    {
        await new VerifyCS.Test(logger)
        {
            ReferenceAssemblies = ReferenceAssemblies.NetFramework.Net472.Default.WithNuGetConfigFilePath(MyReferenceAssemblies.NuGetConfigPath),
            NativeMethodsTxt = "CreateFile",
            ExpectedDiagnostics =
            {
                new DiagnosticResult(SourceGenerator.MissingRecommendedReference.Id, DiagnosticSeverity.Warning),
            },
        }.RunAsync(TestContext.Current.CancellationToken);
    }

    /// <summary>
    /// Asserts that when targeting a framework that implicitly includes the references we need, no warning is generated.
    /// </summary>
    [Fact]
    public async Task MissingSystemMemoryReference_WithGeneratedCode_Net80()
    {
        await new VerifyCS.Test(logger)
        {
            ReferenceAssemblies = ReferenceAssemblies.Net.Net80.WithNuGetConfigFilePath(MyReferenceAssemblies.NuGetConfigPath),
            NativeMethodsTxt = "CreateFile",
        }.RunAsync(TestContext.Current.CancellationToken);
    }

    [Fact]
    public async Task Gdi32()
    {
        await new VerifyCS.Test(logger)
        {
            ReferenceAssemblies = ReferenceAssemblies.Net.Net80.WithNuGetConfigFilePath(MyReferenceAssemblies.NuGetConfigPath),
            LanguageVersion = LanguageVersion.CSharp12,
            NativeMethodsTxt = "gdi32.*",
        }.RunAsync(TestContext.Current.CancellationToken);
    }

    [Fact]
    public async Task NonUniqueWinmdProjectionNames()
    {
        await new VerifyCS.Test(logger)
        {
            NativeMethodsTxt = "CreateFile",
            GeneratorConfiguration = GeneratorConfiguration.Default with
            {
                InputMetadataPaths = GeneratorConfiguration.Default.InputMetadataPaths.AddRange(GeneratorConfiguration.Default.InputMetadataPaths),
            },
            ExpectedDiagnostics =
            {
                new DiagnosticResult(SourceGenerator.NonUniqueMetadataInputs.Id, DiagnosticSeverity.Error),
            },
        }.RunAsync(TestContext.Current.CancellationToken);
    }

    [Fact]
    public async Task ArchSpecificApi_AnyCpu_ProducesError()
    {
        await new VerifyCS.Test(logger)
        {
            NativeMethodsTxt = "MEMORY_BASIC_INFORMATION",
            ExpectedDiagnostics =
            {
                new DiagnosticResult(SourceGenerator.CpuArchitectureIncompatibility.Id, DiagnosticSeverity.Error).WithSpan("NativeMethods.txt", 1, 1, 1, 25),
            },
        }.RunAsync(TestContext.Current.CancellationToken);
    }

    [Theory]
    [InlineData("x64")]
    [InlineData("X86")]
    [InlineData("arm64")]
    public async Task ArchSpecificApi_AnyCpu_WithCsWin32PlatformTarget(string platformTarget)
    {
        await new VerifyCS.Test(logger)
        {
            NativeMethodsTxt = "MEMORY_BASIC_INFORMATION",
            GeneratorConfiguration = GeneratorConfiguration.Default with { PlatformTarget = platformTarget },
            TestState =
            {
                Sources = { "unsafe class Test { int Size = sizeof(Windows.Win32.System.Memory.MEMORY_BASIC_INFORMATION); }" },
            },
        }.RunAsync(TestContext.Current.CancellationToken);
    }

    [Fact]
    public async Task InvalidCsWin32PlatformTarget()
    {
        await new VerifyCS.Test(logger)
        {
            NativeMethodsTxt = "CreateFile",
            GeneratorConfiguration = GeneratorConfiguration.Default with { PlatformTarget = "x65" },
            ExpectedDiagnostics =
            {
                new DiagnosticResult(SourceGenerator.InvalidPlatformTarget.Id, DiagnosticSeverity.Error),
            },
        }.RunAsync(TestContext.Current.CancellationToken);
    }
}
