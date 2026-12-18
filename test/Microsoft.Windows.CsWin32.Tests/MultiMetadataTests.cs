// Copyright (c) Microsoft Corporation. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

public class MultiMetadataTests : GeneratorTestBase
{
    public MultiMetadataTests(ITestOutputHelper logger)
        : base(logger)
    {
    }

    [Theory, PairwiseData]
    public void BasicServiceFabric(bool allowMarshaling)
    {
        this.generator = this.CreateSuperGenerator([.. DefaultMetadataPaths, ServiceFabricMetadataPath], DefaultTestGeneratorOptions with { AllowMarshaling = allowMarshaling });
        this.GenerateApi("IFabricStringResult");
    }

    [Theory, CombinatorialData]
    public void CrossWinMD_IInspectable(
        [CombinatorialValues([false, true])] bool allowMarshaling,
        [CombinatorialValues([null, "TestPInvoke"])] string pinvokeClassName,
        [CombinatorialValues(["net472", "net8.0"])] string tfm)
    {
        this.compilation = this.starterCompilations[tfm];
        GeneratorOptions options = DefaultTestGeneratorOptions with { AllowMarshaling = allowMarshaling };
        if (pinvokeClassName is not null)
        {
            options = options with { ClassName = pinvokeClassName };
        }

        this.generator = this.CreateSuperGenerator([.. DefaultMetadataPaths, CustomIInspectableMetadataPath], options);
        this.GenerateApi("ITestDerivedFromInspectable");
    }

    [Fact]
    public void CrossWinMD_NTSTATUSSafeHandleConstant()
    {
        this.generator = this.CreateSuperGenerator([WnfWithoutStatusSuccessMetadataPath, MetadataPath], DefaultTestGeneratorOptions);
        this.GenerateApi("RtlSubscribeWnfStateChangeNotification");

        Assert.Contains(this.FindGeneratedType("RtlUnsubscribeWnfStateChangeNotificationSafeHandle"), static type => type is ClassDeclarationSyntax);
        Assert.NotEmpty(this.FindGeneratedConstant("STATUS_SUCCESS"));
    }

    /// <summary>
    /// Verifies that <c>[FreeWith]</c> and <c>[RAIIFree]</c> annotations naming a release method defined in another
    /// loaded winmd generate the release method, and a friendly overload that returns an owner for the value, from the winmd that defines it.
    /// </summary>
    /// <param name="api">The API to generate.</param>
    /// <param name="member">The method whose friendly overload returns the owner.</param>
    /// <param name="expectedOwner">The SafeHandle type expected to own the value.</param>
    /// <param name="allowMarshaling">Whether runtime marshaling is enabled.</param>
    [Theory]
    [InlineData("IFreeWithResult", "GetName", "CoTaskMemFreePWSTRSafeHandle", false)] // [FreeWith] on a COM out PWSTR from Windows.Win32.
    [InlineData("IFreeWithResult", "GetName", "CoTaskMemFreePWSTRSafeHandle", true)]
    [InlineData("AllocateBuffer", "AllocateBuffer", "CoTaskMemFreeSafeHandle", false)] // [RAIIFree] on an extern out void*.
    [InlineData("AllocateBuffer", "AllocateBuffer", "CoTaskMemFreeSafeHandle", true)]
    [InlineData("CreateFoo", "CreateFoo", "CoTaskMemFreeCrossWinMDFreeWith_HFOOSafeHandle", false)] // [RAIIFree] on a handle typedef from this winmd.
    [InlineData("CreateFoo", "CreateFoo", "CoTaskMemFreeCrossWinMDFreeWith_HFOOSafeHandle", true)]
    public void CrossWinMD_ReleaseMethod(string api, string member, string expectedOwner, bool allowMarshaling)
    {
        this.generator = this.CreateSuperGenerator([.. DefaultMetadataPaths, CrossWinMDFreeWithMetadataPath], DefaultTestGeneratorOptions with { AllowMarshaling = allowMarshaling });
        this.GenerateApi(api);

        Assert.True(this.IsMethodGenerated("CoTaskMemFree"));
        Assert.Contains(this.FindGeneratedMethod(member), method => method.ParameterList.Parameters.Any(parameter =>
            parameter.Modifiers.Any(SyntaxKind.OutKeyword) && parameter.Type?.ToString() == $"global::Windows.Win32.{expectedOwner}"));
    }

    /// <summary>
    /// Verifies that release-owner delegation preserves complete producer invalid-value sets and cache isolation.
    /// </summary>
    /// <param name="allowMarshaling">Whether runtime marshaling is enabled.</param>
    /// <param name="reverseOrder">Whether producers are generated in reverse order.</param>
    /// <param name="framework">The caller's target framework.</param>
    [Theory, CombinatorialData]
    public void CrossWinMD_ProducerInvalidHandleValues(bool allowMarshaling, bool reverseOrder, [CombinatorialValues("net472", "net8.0")] string framework)
    {
        this.compilation = this.starterCompilations[framework].WithOptions(this.starterCompilations[framework].Options.WithOverflowChecks(true));
        this.generator = this.CreateSuperGenerator([.. DefaultMetadataPaths, CrossWinMDFreeWithMetadataPath], DefaultTestGeneratorOptions with { AllowMarshaling = allowMarshaling, Public = true });
        string[] apis = ["CreateFoo", "CreateFooMinusOne", "AcquireFooMinusOne", "CreateFooBoth"];
        foreach (string api in reverseOrder ? apis.AsEnumerable().Reverse() : apis)
        {
            Assert.True(this.generator.TryGenerate(api, TestContext.Current.CancellationToken));
        }

        this.CollectGeneratedCode(this.generator);
        this.AssertNoDiagnostics(logAllGeneratedCode: false);

        string legacyOwner = Assert.Single(this.FindGeneratedMethod("CreateFoo"), method => method.ParameterList.Parameters[0].Modifiers.Any(SyntaxKind.OutKeyword))
            .ParameterList.Parameters[0].Type!.ToString();
        string minusOneOwner = Assert.Single(this.FindGeneratedMethod("CreateFooMinusOne_SafeHandle")).ReturnType.ToString();
        string bothOwner = Assert.Single(this.FindGeneratedMethod("CreateFooBoth_SafeHandle")).ReturnType.ToString();
        Assert.Equal(minusOneOwner, Assert.Single(this.FindGeneratedMethod("AcquireFooMinusOne"), method => method.ParameterList.Parameters[0].Modifiers.Any(SyntaxKind.OutKeyword))
            .ParameterList.Parameters[0].Type!.ToString());
        Assert.Equal("global::Windows.Win32.CoTaskMemFreeCrossWinMDFreeWith_HFOOSafeHandle", legacyOwner);
        Assert.NotEqual(legacyOwner, minusOneOwner);
        Assert.NotEqual(legacyOwner, bothOwner);
        Assert.NotEqual(minusOneOwner, bothOwner);

        using var stream = new MemoryStream();
        var emitted = this.compilation.Emit(stream, cancellationToken: TestContext.Current.CancellationToken);
        Assert.True(emitted.Success, string.Join(Environment.NewLine, emitted.Diagnostics));
        Assembly assembly = Assembly.Load(stream.ToArray());
        AssertInvalidValues(legacyOwner, 0);
        AssertInvalidValues(minusOneOwner, -1);
        AssertInvalidValues(bothOwner, -1, 0);

        void AssertInvalidValues(string ownerTypeName, params long[] invalidValues)
        {
            Type ownerType = assembly.GetType(ownerTypeName.Replace("global::", string.Empty))!;
            using var empty = (SafeHandle)Activator.CreateInstance(ownerType)!;
            Assert.True(empty.IsInvalid);
            foreach (long value in new long[] { -2, -1, 0, 1 })
            {
                using var owner = (SafeHandle)Activator.CreateInstance(ownerType, new IntPtr(value), false)!;
                Assert.Equal(invalidValues.Contains(value), owner.IsInvalid);
            }
        }
    }

    /// <summary>
    /// Verifies that a COM interface inheriting a Windows.Win32 interface with annotated members generates those members.
    /// </summary>
    /// <param name="allowMarshaling">Whether runtime marshaling is enabled.</param>
    [Theory, CombinatorialData]
    public void CrossWinMD_InheritedMembersWithReleaseMethod(bool allowMarshaling)
    {
        this.generator = this.CreateSuperGenerator([.. DefaultMetadataPaths, CrossWinMDFreeWithMetadataPath], DefaultTestGeneratorOptions with { AllowMarshaling = allowMarshaling });
        this.GenerateApi("IDerivedJob");

        Assert.True(this.IsMethodGenerated("CoTaskMemFree"));
    }

    /// <summary>
    /// Verifies that SafeHandles for same-named value types from different winmds, or pointers to them, released by the same method, get different names.
    /// </summary>
    /// <param name="api">An API from one winmd whose out value is released by <c>CoTaskMemFree</c>.</param>
    /// <param name="otherApi">An API from another winmd whose out value has the same type name.</param>
    /// <param name="owner">The SafeHandle expected for <paramref name="api"/>.</param>
    /// <param name="otherOwner">The SafeHandle expected for <paramref name="otherApi"/>.</param>
    /// <param name="allowMarshaling">Whether runtime marshaling is enabled.</param>
    [Theory]
    [InlineData("CreateFoo", "CreateOtherFoo", "CoTaskMemFreeCrossWinMDFreeWith_HFOOSafeHandle", "CoTaskMemFreeCrossWinMDFreeWithOther_HFOOSafeHandle", false)] // Handle typedefs.
    [InlineData("CreateFoo", "CreateOtherFoo", "CoTaskMemFreeCrossWinMDFreeWith_HFOOSafeHandle", "CoTaskMemFreeCrossWinMDFreeWithOther_HFOOSafeHandle", true)]
    [InlineData("AllocateStruct", "AllocateOtherStruct", "CoTaskMemFreeCrossWinMDFreeWith_ALLOCATEDPointerSafeHandle", "CoTaskMemFreeCrossWinMDFreeWithOther_ALLOCATEDPointerSafeHandle", false)] // Pointers to structs.
    [InlineData("AllocateStruct", "AllocateOtherStruct", "CoTaskMemFreeCrossWinMDFreeWith_ALLOCATEDPointerSafeHandle", "CoTaskMemFreeCrossWinMDFreeWithOther_ALLOCATEDPointerSafeHandle", true)]
    public void CrossWinMD_SafeHandleNamesIncludeValueNamespace(string api, string otherApi, string owner, string otherOwner, bool allowMarshaling)
    {
        this.generator = this.CreateSuperGenerator([.. DefaultMetadataPaths, CrossWinMDFreeWithMetadataPath, CrossWinMDFreeWithOtherMetadataPath], DefaultTestGeneratorOptions with { AllowMarshaling = allowMarshaling });
        Assert.True(this.generator.TryGenerate(api, TestContext.Current.CancellationToken));
        Assert.True(this.generator.TryGenerate(otherApi, TestContext.Current.CancellationToken));
        this.CollectGeneratedCode(this.generator);
        this.AssertNoDiagnostics();

        Assert.NotNull(this.compilation.GetTypeByMetadataName($"Windows.Win32.{owner}"));
        Assert.NotNull(this.compilation.GetTypeByMetadataName($"Windows.Win32.{otherOwner}"));
    }

    /// <summary>
    /// Verifies that a release method defined in several loaded winmds is generated from the winmd that defines the released value,
    /// or when no winmd defines that value, from Windows.Win32.
    /// </summary>
    /// <param name="api">The API whose out value is annotated.</param>
    /// <param name="releaseMethod">The release method, which Windows.Win32 and Windows.Wdk both define.</param>
    [Theory]
    [InlineData("OpenEngine", "FwpmEngineClose0")] // HANDLE is defined in Windows.Win32.
    [InlineData("AllocateWfpMemory", "FwpmFreeMemory0")] // void* is defined in no winmd.
    public void CrossWinMD_ReleaseMethodInSeveralWinmds(string api, string releaseMethod)
    {
        this.generator = this.CreateSuperGenerator([MetadataPath, WdkMetadataPath, CrossWinMDFreeWithMetadataPath], DefaultTestGeneratorOptions);
        this.GenerateApi(api);

        Assert.NotEmpty(this.compilation.GetTypeByMetadataName("Windows.Win32.PInvoke")!.GetMembers(releaseMethod));
        Assert.Empty(this.compilation.GetTypeByMetadataName("Windows.Wdk.PInvoke")?.GetMembers(releaseMethod) ?? []);
    }

    /// <summary>
    /// Verifies that a release method that no loaded winmd defines is ignored rather than failing generation,
    /// leaving the raw native value in the friendly overload.
    /// </summary>
    /// <param name="api">The API to generate.</param>
    /// <param name="member">The method whose friendly overload returns the value.</param>
    /// <param name="valueType">The native value type.</param>
    /// <param name="allowMarshaling">Whether runtime marshaling is enabled.</param>
    [Theory]
    [InlineData("IMissingReleaseResult", "GetName", "PWSTR", false)] // [FreeWith] on a COM out PWSTR.
    [InlineData("IMissingReleaseResult", "GetName", "PWSTR", true)]
    [InlineData("CreateMissing", "CreateMissing", "HMISSING", false)] // [RAIIFree] on a handle typedef.
    [InlineData("CreateMissing", "CreateMissing", "HMISSING", true)]
    public void CrossWinMD_ReleaseMethodNotInLoadedMetadataIsIgnored(string api, string member, string valueType, bool allowMarshaling)
    {
        this.generator = this.CreateSuperGenerator([.. DefaultMetadataPaths, CrossWinMDFreeWithMetadataPath], DefaultTestGeneratorOptions with { AllowMarshaling = allowMarshaling });
        this.GenerateApi(api);

        Assert.Contains(this.FindGeneratedMethod(member), method => method.ParameterList.Parameters.Any(parameter =>
            parameter.Modifiers.Any(SyntaxKind.OutKeyword) && parameter.Type?.ToString().EndsWith("." + valueType, StringComparison.Ordinal) is true));
        Assert.DoesNotContain(this.FindGeneratedMethod(member), method => method.ParameterList.ToString().Contains("SafeHandle"));
    }

    /// <summary>
    /// Verifies that a contextual release method is ignored when no winmd is loaded that defines it,
    /// as when a single <see cref="Generator"/> gets its Windows.Win32 projection from a referenced assembly.
    /// </summary>
    [Fact]
    public void ContextualReleaseMethodNotInLoadedMetadataIsIgnored()
    {
        this.generator = new Generator(CrossWinMDFreeWithMetadataPath, null, [], DefaultTestGeneratorOptions, this.compilation, this.parseOptions);
        this.GenerateApi("AllocateBuffer");

        Assert.False(this.IsMethodGenerated("CoTaskMemFree"));
    }

    /// <summary>
    /// Reproduces the OSClient CsWin32 build configuration: a non-Windows.Win32 metadata assembly generated by
    /// a single <see cref="Generator"/> (no <see cref="SuperGenerator"/> / Windows.Win32 generator to delegate
    /// to), with the Windows.Win32 projection provided by a referenced assembly. The special string typedefs
    /// (<c>PCWSTR</c>, etc.) must be referenced under <c>global::Windows.Win32.Foundation</c>, not under this
    /// assembly's own root namespace (<c>SelfContained.Foundation.PCWSTR</c>, i.e. OSClient's
    /// <c>OSClient.Foundation.PCWSTR</c>), which does not exist and fails to compile with CS0234.
    /// </summary>
    /// <param name="api">The API whose <c>PCWSTR*</c> parameter is projected: <c>Foo</c> (no count, projected
    /// as <c>in PCWSTR</c>) or <c>Bar</c> (counted, projected as <c>ReadOnlySpan&lt;string&gt;</c> with
    /// <c>ArrayPool&lt;PCWSTR&gt;</c> marshaling).</param>
    [Theory]
    [InlineData("Foo")]
    [InlineData("Bar")]
    public void SingleGeneratorQualifiesSpecialTypeDefToWin32Namespace(string api)
    {
        string metadataPath = System.IO.Path.Combine(System.IO.Path.GetDirectoryName(System.Reflection.Assembly.GetExecutingAssembly().Location!)!, "ExternalMetadata", "SelfContained.winmd");

        // The Windows.Win32 projection is referenced (as OSClient references the shared Windows.Win32 output)
        // rather than generated, so PCWSTR must be referenced there.
        this.compilation = this.compilation.AddSyntaxTrees(CSharpSyntaxTree.ParseText(
            "namespace Windows.Win32.Foundation { internal readonly unsafe struct PCWSTR { internal readonly char* Value; internal PCWSTR(char* value) => this.Value = value; public static implicit operator PCWSTR(char* value) => new PCWSTR(value); } }",
            this.parseOptions,
            path: "Win32Stub.cs",
            cancellationToken: TestContext.Current.CancellationToken));

        // A single Generator (not a SuperGenerator) has no Windows.Win32 generator to delegate special-typedef
        // synthesis to; this is the configuration that reproduced the bug.
        this.generator = new Generator(metadataPath, null, [], DefaultTestGeneratorOptions, this.compilation, this.parseOptions);
        Assert.True(this.generator.TryGenerate(api, TestContext.Current.CancellationToken));
        this.CollectGeneratedCode(this.generator);

        // Every reference to PCWSTR (extern method, friendly overload param, fixed block, and any ArrayPool
        // temporaries) must be qualified to Windows.Win32.Foundation so it resolves; before the fix these were
        // SelfContained.Foundation.PCWSTR and did not compile.
        this.AssertNoDiagnostics();
        foreach (SyntaxTree tree in this.compilation.SyntaxTrees)
        {
            Assert.DoesNotContain("winmdroot.Foundation.PCWSTR", tree.ToString());
        }
    }

    [Fact]
    public void TypeDefConstant_NestsConstantIntoStruct()
    {
        string metadataPath = System.IO.Path.Combine(System.IO.Path.GetDirectoryName(System.Reflection.Assembly.GetExecutingAssembly().Location!)!, "ExternalMetadata", "TypeDefConstant.winmd");

        this.generator = new Generator(metadataPath, null, [], DefaultTestGeneratorOptions, this.compilation, this.parseOptions);
        Assert.True(this.generator.TryGenerate("CUSTOM_HANDLE_VALUE", TestContext.Current.CancellationToken));
        this.CollectGeneratedCode(this.generator);
        this.AssertNoDiagnostics();

        // The constant should be nested inside CUSTOM_HANDLE struct, not dumped as a top-level field on the host class.
        StructDeclarationSyntax customHandle = Assert.Single(this.FindGeneratedType("CUSTOM_HANDLE").OfType<StructDeclarationSyntax>());
        Assert.Contains(customHandle.Members.OfType<FieldDeclarationSyntax>(), f => f.Declaration.Variables.Any(v => v.Identifier.ValueText == "CUSTOM_HANDLE_VALUE"));

        // No top-level constant on the host class should be generated.
        Assert.Empty(this.FindGeneratedType(DefaultTestGeneratorOptions.ClassName));
    }

    [Fact]
    public void TypeDefConstant_WithExtensionReceiver_AttachesToStructExtensionBlock()
    {
        string metadataPath = System.IO.Path.Combine(System.IO.Path.GetDirectoryName(System.Reflection.Assembly.GetExecutingAssembly().Location!)!, "ExternalMetadata", "TypeDefConstant.winmd");

        this.parseOptions = this.parseOptions.WithLanguageVersion(LanguageVersion.CSharp14);

        // Provide the receiver and the struct externally so extensionReceiver attaches forwarders to the struct.
        this.compilation = this.AddCode(
            @"namespace TypeDefConstant { internal static class PInvoke { } }
namespace TypeDefConstant.Foundation
{
    internal readonly struct CUSTOM_HANDLE
    {
        internal readonly int Value;
        internal CUSTOM_HANDLE(int value) => this.Value = value;
        public static explicit operator CUSTOM_HANDLE(int value) => new CUSTOM_HANDLE(value);
    }
}",
            fileName: "Refs.cs");

        GeneratorOptions options = new()
        {
            EmitSingleFile = true,
            ClassName = "PInvokeExtensions",
            ExtensionReceiver = "PInvoke",
        };
        this.generator = new Generator(metadataPath, null, [], options, this.compilation, this.parseOptions);

        Assert.True(this.generator.TryGenerate("CUSTOM_HANDLE_VALUE", TestContext.Current.CancellationToken));
        this.CollectGeneratedCode(this.generator);
        this.AssertNoDiagnostics();

        ClassDeclarationSyntax hostClass = Assert.Single(
            this.FindGeneratedType("PInvokeExtensions").OfType<ClassDeclarationSyntax>(),
            c => c.Members.Count > 0);

        // Under extensionReceiver when the struct is external, CUSTOM_HANDLE_VALUE attaches to extension(CUSTOM_HANDLE),
        // not to extension(PInvoke).
        ExtensionBlockDeclarationSyntax structExtension = Assert.Single(
            hostClass.Members.OfType<ExtensionBlockDeclarationSyntax>(),
            b => b.ParameterList!.Parameters.Single().Type!.ToString().Trim() == "global::TypeDefConstant.Foundation.CUSTOM_HANDLE");
        Assert.Contains(structExtension.Members.OfType<PropertyDeclarationSyntax>(), p => p.Identifier.ValueText == "CUSTOM_HANDLE_VALUE");
    }
}
