// Copyright (c) Microsoft Corporation. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

public class HandleTests : GeneratorTestBase
{
    public HandleTests(ITestOutputHelper logger)
        : base(logger)
    {
    }

    [Theory, PairwiseData]
    public void BSTR_FieldsDoNotBecomeSafeHandles(bool allowMarshaling)
    {
        var options = DefaultTestGeneratorOptions with { AllowMarshaling = allowMarshaling };
        this.GenerateApi("DebugPropertyInfo");
        StructDeclarationSyntax structDecl = Assert.IsType<StructDeclarationSyntax>(this.FindGeneratedType("DebugPropertyInfo").Single());
        var bstrField = structDecl.Members.OfType<FieldDeclarationSyntax>().First(m => m.Declaration.Variables.Any(v => v.Identifier.ValueText == "m_bstrName"));
        Assert.Equal("BSTR", Assert.IsType<QualifiedNameSyntax>(bstrField.Declaration.Type).Right.Identifier.ValueText);
    }

    [Fact]
    public void ProcessHeapGetsNoCleanupSafeHandle()
    {
        this.GenerateApi("GetProcessHeap");
        Assert.Empty(this.FindGeneratedType("HeapDestroySafeHandle"));
        Assert.All(this.FindGeneratedMethod("GetProcessHeap"), method =>
            Assert.Equal("HANDLE", Assert.IsType<QualifiedNameSyntax>(method.ReturnType).Right.Identifier.ValueText));
    }

    [Fact]
    public void CreateFileUsesSafeHandles()
    {
        this.GenerateApi("CreateFile");

        Assert.Contains(
            this.FindGeneratedMethod("CreateFile"),
            createFileMethod => createFileMethod!.ReturnType.ToString() == "Microsoft.Win32.SafeHandles.SafeFileHandle"
                && createFileMethod.ParameterList.Parameters.Last().Type?.ToString() == "SafeHandle");
    }

    [Fact]
    public void OutHandleParameterBecomesSafeHandle()
    {
        this.generator = this.CreateGenerator();
        const string methodName = "TcAddFilter";
        Assert.True(this.generator.TryGenerate(methodName, CancellationToken.None));
        this.CollectGeneratedCode(this.generator);
        this.AssertNoDiagnostics();

        Assert.Contains(
            this.FindGeneratedMethod(methodName),
            method => method!.ParameterList.Parameters[2].Type is QualifiedNameSyntax { Right: { Identifier: { ValueText: nameof(Microsoft.Win32.SafeHandles.SafeFileHandle) } } });

        Assert.Contains(
            this.FindGeneratedMethod(methodName),
            method => method!.ParameterList.Parameters[0].Type is IdentifierNameSyntax { Identifier: { ValueText: nameof(SafeHandle) } });
    }

    [Fact]
    public void AvoidSafeHandles()
    {
        this.generator = this.CreateGenerator(DefaultTestGeneratorOptions with { UseSafeHandles = false });
        this.GenerateApi("GetExitCodeThread");
        MethodDeclarationSyntax friendlyOverload = Assert.Single(this.FindGeneratedMethod("GetExitCodeThread"), m => m.ParameterList.Parameters[^1].Modifiers.Any(SyntaxKind.OutKeyword));
        Assert.Equal("HANDLE", Assert.IsType<QualifiedNameSyntax>(friendlyOverload.ParameterList.Parameters[0].Type).Right.Identifier.ValueText);
    }

    [Fact]
    public void SafeHandleInWDK()
    {
        this.generator = this.CreateGenerator(DefaultTestGeneratorOptions);
        this.GenerateApi("OROpenHive");
    }

    [Fact]
    public void ExternalWideHandleRetainsRawInput()
    {
        this.generator = this.CreateSuperGenerator(DefaultMetadataPaths, DefaultTestGeneratorOptions);
        this.GenerateApi("EtwWrite");

        Assert.Empty(this.FindGeneratedType("EventUnregisterSafeHandle"));
        Assert.All(this.FindGeneratedMethod("EtwWrite"), method =>
            Assert.EndsWith(".REGHANDLE", method.ParameterList.Parameters[0].Type!.ToString()));
    }

    /// <summary>
    /// Verifies that MSIHANDLE is wrapped with a SafeHandle even though it is a 32-bit handle.
    /// This is safe because we never pass SafeHandle directly to extern methods, so we can fix the length of the parameter or return value.
    /// </summary>
    [Fact]
    public void MSIHANDLE_BecomesSafeHandle()
    {
        this.generator = this.CreateGenerator();
        this.GenerateApi("MsiGetLastErrorRecord");

        Assert.Contains(
            this.FindGeneratedMethod("MsiGetLastErrorRecord"),
            method => method!.ReturnType is QualifiedNameSyntax { Right: { Identifier: { ValueText: "MSIHANDLE" } } });

        Assert.Contains(
            this.FindGeneratedMethod("MsiGetLastErrorRecord_SafeHandle"),
            method => method!.ReturnType?.ToString() == "global::Windows.Win32.MsiCloseHandleSafeHandle");

        MethodDeclarationSyntax releaseMethod = this.FindGeneratedMethod("MsiCloseHandle").Single();
        Assert.Equal("MSIHANDLE", Assert.IsType<QualifiedNameSyntax>(releaseMethod!.ParameterList.Parameters[0].Type).Right.Identifier.ValueText);
    }

    [Theory]
    [InlineData("HANDLE")]
    [InlineData("HGDIOBJ")]
    public void HandleStructsHaveIsNullProperty(string handleName)
    {
        // A null HGDIOBJ has a specific meaning beyond just the concept of an invalid handle:
        // https://learn.microsoft.com/windows/win32/api/wingdi/nf-wingdi-selectobject#return-value
        this.AssertGeneratedMember(handleName, "IsNull", "internal bool IsNull => Value == default;");
    }

    [Theory]
    [InlineData("HANDLE")]
    [InlineData("HGDIOBJ")]
    [InlineData("HMODULE")]
    public void HandleStructsHaveStaticNullMember(string handleName)
    {
        // A null HGDIOBJ has a specific meaning beyond just the concept of an invalid handle:
        // https://learn.microsoft.com/windows/win32/api/wingdi/nf-wingdi-selectobject#return-value
        this.AssertGeneratedMember(handleName, "Null", $"internal static {handleName} Null => default;");
    }

    [Theory]
    [InlineData("HANDLE")]
    [InlineData("HGDIOBJ")]
    [InlineData("HWND")]
    public void HandleTypeDefsUseVoidStarAsFieldType(string handleType)
    {
        this.generator = this.CreateGenerator();
        Assert.True(this.generator.TryGenerate(handleType, CancellationToken.None));
        this.CollectGeneratedCode(this.generator);
        this.AssertNoDiagnostics();
        StructDeclarationSyntax hwnd = Assert.IsType<StructDeclarationSyntax>(this.FindGeneratedType(handleType).Single());
        FieldDeclarationSyntax field = hwnd.Members.OfType<FieldDeclarationSyntax>().Single();
        Assert.True(field.Declaration.Type is PointerTypeSyntax { ElementType: PredefinedTypeSyntax { Keyword: { RawKind: (int)SyntaxKind.VoidKeyword } } });
    }

    [Fact]
    public void SafeHandleOverloadsGeneratedFor_HGDIObj()
    {
        this.GenerateApi("GetObject");
        Assert.Contains(
            this.FindGeneratedMethod("GetObject"),
            method => method!.ParameterList.Parameters[0].Type is IdentifierNameSyntax { Identifier: { ValueText: "SafeHandle" } });
    }

    [Fact]
    public void ReleaseMethodGeneratedWithHandleStruct()
    {
        this.GenerateApi("HANDLE");
        Assert.True(this.IsMethodGenerated("CloseHandle"));
    }

    [Theory]
    [InlineData("ICOpen")]
    [InlineData("CM_Register_Notification")]
    [InlineData("AllocateAndInitializeSid")]
    public void ReleaseMethodGeneratedWithUncommonReturnType(string api)
    {
        this.GenerateApi(api);
    }

    /// <summary>
    /// Verifies complete producer invalid-value sets, legacy fallbacks, and cache isolation in either generation order.
    /// </summary>
    /// <param name="allowMarshaling">Whether runtime marshaling is enabled.</param>
    /// <param name="reverseOrder">Whether producers are generated in reverse order.</param>
    /// <param name="framework">The caller's target framework.</param>
    [Theory, CombinatorialData]
    public void ProducerInvalidHandleValues(bool allowMarshaling, bool reverseOrder, [CombinatorialValues("net472", "net8.0")] string framework)
    {
        this.compilation = this.starterCompilations[framework].WithOptions(this.starterCompilations[framework].Options.WithOverflowChecks(true));
        string metadataPath = Path.Combine(Path.GetDirectoryName(Assembly.GetExecutingAssembly().Location!)!, "ExternalMetadata", "SafeHandleOwnership.winmd");
        this.generator = new Generator(metadataPath, null, [], DefaultTestGeneratorOptions with { AllowMarshaling = allowMarshaling, Public = true }, this.compilation, this.parseOptions);
        string[] apis =
        [
            "CreatePointerBoth", "AcquirePointerBoth", "CreatePointerBothReordered", "CreatePointerMinusOne", "AcquirePointerMinusOne", "CreatePointerLegacy", "AcquirePointerLegacy",
            "CreateResourceZero", "AcquireResourceZero", "CreateResourceLegacy", "AcquireResourceLegacy",
            "CreateHandleZero", "AcquireHandleZero", "CreateHandleBoth", "CreateHandleLegacy",
        ];
        foreach (string api in reverseOrder ? apis.AsEnumerable().Reverse() : apis)
        {
            Assert.True(this.generator.TryGenerate($"Windows.Win32.Test.InvalidValues.{api}", CancellationToken.None));
        }

        this.CollectGeneratedCode(this.generator);
        this.AssertNoDiagnostics(logAllGeneratedCode: false);

        string pointerBoth = GetOwnerTypeName("CreatePointerBoth");
        string pointerLegacy = GetOwnerTypeName("CreatePointerLegacy");
        string resourceZero = GetOwnerTypeName("CreateResourceZero");
        string resourceLegacy = GetOwnerTypeName("CreateResourceLegacy");
        string handleZero = GetOwnerTypeName("CreateHandleZero");
        Assert.Equal(pointerBoth, GetOwnerTypeName("AcquirePointerBoth"));
        Assert.Equal(pointerBoth, GetOwnerTypeName("CreatePointerBothReordered"));
        Assert.Equal(GetOwnerTypeName("CreatePointerMinusOne"), GetOwnerTypeName("AcquirePointerMinusOne"));
        Assert.Equal(pointerLegacy, GetOwnerTypeName("AcquirePointerLegacy"));
        Assert.Equal(resourceZero, GetOwnerTypeName("AcquireResourceZero"));
        Assert.Equal(resourceLegacy, GetOwnerTypeName("AcquireResourceLegacy"));
        Assert.Equal(handleZero, GetOwnerTypeName("AcquireHandleZero"));
        Assert.NotEqual(pointerBoth, pointerLegacy);
        Assert.NotEqual(resourceZero, resourceLegacy);
        Assert.Equal("global::Windows.Win32.FreeInvalidSafeHandle", pointerLegacy);
        Assert.Equal("global::Windows.Win32.FreeTypedSafeHandle", resourceLegacy);
        Assert.Equal("Microsoft.Win32.SafeHandles.SafeFileHandle", GetOwnerTypeName("CreateHandleLegacy"));
        Assert.Equal(GetOwnerTypeName("CreateHandleLegacy"), GetOwnerTypeName("CreateHandleBoth"));
        Assert.NotEqual(GetOwnerTypeName("CreateHandleLegacy"), handleZero);

        foreach (SyntaxTree tree in this.compilation.SyntaxTrees.ToArray())
        {
            MethodDeclarationSyntax[] methods = tree.GetRoot(TestContext.Current.CancellationToken).DescendantNodes().OfType<MethodDeclarationSyntax>()
                .Where(method => method.Modifiers.Any(SyntaxKind.ExternKeyword) && method.Identifier.ValueText is "FreeInvalid" or "CreatePointerMinusOne" or "AcquirePointerMinusOne").ToArray();
            if (methods.Length == 0)
            {
                continue;
            }

            SyntaxNode rewritten = tree.GetRoot(TestContext.Current.CancellationToken).ReplaceNodes(methods, (original, current) =>
                current.WithAttributeLists(default)
                    .WithModifiers(SyntaxFactory.TokenList(current.Modifiers.Where(modifier => !modifier.IsKind(SyntaxKind.ExternKeyword))))
                    .WithBody((BlockSyntax)SyntaxFactory.ParseStatement(original.Identifier.ValueText switch
                    {
                        "FreeInvalid" => "{ InvalidValueRuntime.Frees++; }",
                        "CreatePointerMinusOne" => "{ if (InvalidValueRuntime.Throw) throw new global::System.InvalidOperationException(); return default; }",
                        _ => "{ if (InvalidValueRuntime.Throw) throw new global::System.InvalidOperationException(); *resource = default; return 0; }",
                    }))
                    .WithSemicolonToken(default));
            this.compilation = this.compilation.ReplaceSyntaxTree(tree, CSharpSyntaxTree.ParseText(rewritten.ToFullString(), this.parseOptions, tree.FilePath, cancellationToken: TestContext.Current.CancellationToken));
        }

        this.compilation = this.AddCode("""
            /// <summary>Exercises failed producer calls without native dependencies.</summary>
            public static class InvalidValueRuntime
            {
                /// <summary>Counts cleanup calls.</summary>
                public static int Frees;
                /// <summary>Controls whether the producer fails before assigning its handle.</summary>
                public static bool Throw = true;
                /// <summary>Calls both kinds of failing producer.</summary>
                public static void Run()
                {
                    try { Windows.Win32.PInvoke.CreatePointerMinusOne_SafeHandle(); }
                    catch (System.InvalidOperationException) { }
                    try { Windows.Win32.PInvoke.AcquirePointerMinusOne(out var owner); }
                    catch (System.InvalidOperationException) { }
                }
                /// <summary>Verifies that a successful zero-valued handle is owned, not rejected.</summary>
                public static void Succeed()
                {
                    Throw = false;
                    using var returned = Windows.Win32.PInvoke.CreatePointerMinusOne_SafeHandle();
                    Windows.Win32.PInvoke.AcquirePointerMinusOne(out var output);
                    using (output)
                    {
                        if (returned.IsInvalid || output.IsInvalid) throw new System.Exception("Zero is valid for this producer.");
                    }
                }
            }
            """);
        using var stream = new MemoryStream();
        var emitted = this.compilation.Emit(stream, cancellationToken: TestContext.Current.CancellationToken);
        Assert.True(emitted.Success, string.Join(Environment.NewLine, emitted.Diagnostics));
        Assembly assembly = Assembly.Load(stream.ToArray());
        AssertInvalidValues(pointerBoth, -1, 0);
        AssertInvalidValues(GetOwnerTypeName("CreatePointerMinusOne"), -1);
        AssertInvalidValues(pointerLegacy, 0);
        AssertInvalidValues(resourceZero, 0);
        AssertInvalidValues(resourceLegacy, -1, 0);
        AssertInvalidValues(handleZero, 0);
        Assert.True(assembly.GetType(pointerLegacy.Replace("global::", string.Empty))!.IsAssignableFrom(assembly.GetType(pointerBoth.Replace("global::", string.Empty))));
        Assert.True(assembly.GetType(resourceLegacy.Replace("global::", string.Empty))!.IsAssignableFrom(assembly.GetType(resourceZero.Replace("global::", string.Empty))));
        Type runtime = assembly.GetType("InvalidValueRuntime")!;
        runtime.GetMethod("Run")!.Invoke(null, null);
        GC.Collect();
        GC.WaitForPendingFinalizers();
        Assert.Equal(0, runtime.GetField("Frees")!.GetValue(null));
        runtime.GetMethod("Succeed")!.Invoke(null, null);
        Assert.Equal(2, runtime.GetField("Frees")!.GetValue(null));

        string GetOwnerTypeName(string api)
        {
            MethodDeclarationSyntax method = api.StartsWith("Create", StringComparison.Ordinal)
                ? Assert.Single(this.FindGeneratedMethod(api + "_SafeHandle"))
                : Assert.Single(this.FindGeneratedMethod(api), method => method.ParameterList.Parameters[0].Modifiers.Any(SyntaxKind.OutKeyword));
            return api.StartsWith("Create", StringComparison.Ordinal) ? method.ReturnType.ToString() : method.ParameterList.Parameters[0].Type!.ToString();
        }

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

    [Theory]
    [InlineData("HDC")]
    public void InterestingHandles(string api) => this.GenerateApi(api);

    [Theory]
    [InlineData("HWND")]
    [InlineData("PSID")]
    public void VerifyHandlesHaveImplicitIntPtrCast(string api)
    {
        this.GenerateApi(api);
        BaseTypeDeclarationSyntax type = Assert.Single(this.FindGeneratedType(api));
        IEnumerable<string> methods = type.DescendantNodes().OfType<ConversionOperatorDeclarationSyntax>()
            .Select(x => x.Type).OfType<IdentifierNameSyntax>().Select(x => x.Identifier.ValueText);
        Assert.Contains("IntPtr", methods);
    }
}
