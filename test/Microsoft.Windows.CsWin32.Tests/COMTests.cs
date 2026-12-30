// Copyright (c) Microsoft Corporation. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

public class COMTests : GeneratorTestBase
{
    private const string WinRTCustomMarshalerClass = "WinRTCustomMarshaler";
    private const string WinRTCustomMarshalerNamespace = "Windows.Win32.CsWin32.InteropServices";
    private const string WinRTCustomMarshalerFullName = WinRTCustomMarshalerNamespace + "." + WinRTCustomMarshalerClass;

    public COMTests(ITestOutputHelper logger)
        : base(logger)
    {
    }

    [Fact]
    public void FriendlyOverloadOfCOMInterfaceRemovesParameter()
    {
        const string ifaceName = "IEnumDebugPropertyInfo";
        this.GenerateApi(ifaceName);
        Assert.Contains(this.FindGeneratedMethod("Next"), m => m.ParameterList.Parameters.Count == 3 && m.ParameterList.Parameters[0].Modifiers.Any(SyntaxKind.ThisKeyword));
    }

    [Fact]
    public void PreserveSigRetValParametersInUnmanagedComWrappersCompile()
    {
        this.compilation = this.starterCompilations["net10.0"];
        this.parseOptions = this.parseOptions.WithLanguageVersion(LanguageVersion.CSharp14);
        this.generator = this.CreateGenerator(new GeneratorOptions
        {
            AllowMarshaling = true,
            ComInterop = new()
            {
                PreserveSigMethods = ["*"],
                UseComSourceGenerators = true,
            },
        });

        Assert.True(this.generator.TryGenerate("LPFNACCESSIBLECHILDREN", CancellationToken.None));
        this.CollectGeneratedCode(this.generator);
        this.AssertNoDiagnostics(
            this.compilation,
            logAllGeneratedCode: false,
            acceptable: d => d.Id is "CS8795" or "CS1574");
    }

    [Theory]
    [InlineData("IHTMLDocument")]
    [InlineData("IHTMLDocument2")]
    public void IDispatchInterfaceIsDual(string ifaceName)
    {
        // Interfaces that derive from IDispatch are also IUnknown.
        // We should label them as such iff members are defined on the interface (beyond those defined on IDispatch).
        this.GenerateApi(ifaceName);
        InterfaceDeclarationSyntax iface = (InterfaceDeclarationSyntax)this.FindGeneratedType(ifaceName).Single();
        AttributeSyntax ifaceAttr = iface.AttributeLists.SelectMany(al => al.Attributes).Single(att => att.Name.ToString() == "InterfaceType");
        var arg = Assert.IsType<MemberAccessExpressionSyntax>(ifaceAttr.ArgumentList?.Arguments[0].Expression);
        Assert.Equal(nameof(ComInterfaceType.InterfaceIsDual), arg.Name.Identifier.ValueText);
    }

    [Fact]
    public void InheritedCOMInterfaceMethodsUseBaseMethodDocs()
    {
        this.generator = this.CreateGenerator(includeDocs: true);
        this.GenerateApi("IShellDispatch2");

        InterfaceDeclarationSyntax baseInterface = Assert.Single(this.FindGeneratedType("IShellDispatch").OfType<InterfaceDeclarationSyntax>());
        MethodDeclarationSyntax baseFileRun = Assert.Single(baseInterface.Members.OfType<MethodDeclarationSyntax>(), m => m.Identifier.ValueText == "FileRun");

        InterfaceDeclarationSyntax derivedInterface = Assert.Single(this.FindGeneratedType("IShellDispatch2").OfType<InterfaceDeclarationSyntax>());
        MethodDeclarationSyntax derivedFileRun = Assert.Single(derivedInterface.Members.OfType<MethodDeclarationSyntax>(), m => m.Identifier.ValueText == "FileRun");
        MethodDeclarationSyntax derivedIsRestricted = Assert.Single(derivedInterface.Members.OfType<MethodDeclarationSyntax>(), m => m.Identifier.ValueText == "IsRestricted");

        Assert.Equal("void", derivedFileRun.ReturnType.ToString());
        Assert.Empty(derivedFileRun.ParameterList.Parameters);
        Assert.Contains(derivedFileRun.Modifiers, m => m.IsKind(SyntaxKind.NewKeyword));
        string? baseFileRunDocs = GetDocumentationComment(baseFileRun);
        Assert.NotNull(baseFileRunDocs);
        Assert.Equal(baseFileRunDocs, GetDocumentationComment(derivedFileRun));
        Assert.NotNull(GetDocumentationComment(derivedIsRestricted));
    }

    [Fact]
    public void CreateDispatcherQueueController_CreatesWinRTCustomMarshaler()
    {
        this.GenerateApi("CreateDispatcherQueueController");
        Assert.Single(this.FindGeneratedType(WinRTCustomMarshalerClass));
    }

    [Fact]
    public void IGraphicsEffectD2D1Interop_ProjectsIPropertyValueParameter()
    {
        this.GenerateApi("IGraphicsEffectD2D1Interop");
        InterfaceDeclarationSyntax iface = (InterfaceDeclarationSyntax)this.FindGeneratedType("IGraphicsEffectD2D1Interop").Single();
        MethodDeclarationSyntax getPropertyMember = (MethodDeclarationSyntax)iface.Members[3];
        ParameterSyntax iPropertyValueParameter = getPropertyMember.ParameterList.Parameters[1];
        Assert.Equal("global::Windows.Foundation.IPropertyValue", iPropertyValueParameter.Type?.ToString());
    }

    [Theory, PairwiseData]
    public void IInspectableDerivedInterface_UsesGeneratedIInspectableBase(bool useComSourceGenerators)
    {
        const string ifaceName = "ISoftwareBitmapNativeFactory";
        if (useComSourceGenerators)
        {
            this.compilation = this.starterCompilations["net10.0"];
            this.parseOptions = this.parseOptions.WithLanguageVersion(GetLanguageVersionForTfm("net10.0") ?? LanguageVersion.Latest);
        }

        this.generator = this.CreateGenerator(DefaultTestGeneratorOptions with
        {
            ComInterop = new GeneratorOptions.ComInteropOptions { UseComSourceGenerators = useComSourceGenerators },
        });
        Assert.True(this.generator.TryGenerate(ifaceName, CancellationToken.None));
        this.CollectGeneratedCode(this.generator);
        this.AssertNoDiagnostics(
            this.compilation,
            logAllGeneratedCode: false,
            acceptable: diagnostic => useComSourceGenerators && diagnostic.Id is "CS8795" or "CS1574");

        InterfaceDeclarationSyntax iface = Assert.Single(this.FindGeneratedType(ifaceName).OfType<InterfaceDeclarationSyntax>());
        BaseTypeSyntax baseType = Assert.Single(iface.BaseList!.Types);
        Assert.EndsWith(".IInspectable", baseType.Type.ToString());
        Assert.Contains(
            iface.AttributeLists.SelectMany(static list => list.Attributes),
            static attribute => attribute.Name is IdentifierNameSyntax { Identifier.ValueText: "InterfaceType" }
                && attribute.ArgumentList?.Arguments[0].Expression is MemberAccessExpressionSyntax
                {
                    Name: IdentifierNameSyntax { Identifier.ValueText: nameof(ComInterfaceType.InterfaceIsIUnknown) },
                });

        InterfaceDeclarationSyntax inspectable = Assert.Single(this.FindGeneratedType("IInspectable").OfType<InterfaceDeclarationSyntax>());
        Assert.Equal(
            ["GetIids", "GetRuntimeClassName", "GetTrustLevel"],
            inspectable.Members.OfType<MethodDeclarationSyntax>().Select(static method => method.Identifier.ValueText));
        Assert.Contains(
            inspectable.AttributeLists.SelectMany(static list => list.Attributes),
            attribute => attribute.Name is IdentifierNameSyntax identifier
                && identifier.Identifier.ValueText == (useComSourceGenerators ? "GeneratedComInterface" : "ComImport"));

        // Make sure the WinRT marshaler was not brought in
        Assert.Empty(this.FindGeneratedType(WinRTCustomMarshalerClass));
    }

    [Theory, PairwiseData]
    public void COMPropertiesAreGeneratedAsInterfaceProperties(bool allowMarshaling)
    {
        const string ifaceName = "IADsClass";
        this.generator = this.CreateGenerator(DefaultTestGeneratorOptions with { AllowMarshaling = allowMarshaling });
        this.GenerateApi(ifaceName);
        InterfaceDeclarationSyntax ifaceSyntax;
        if (allowMarshaling)
        {
            ifaceSyntax = Assert.Single(this.FindGeneratedType(ifaceName).OfType<InterfaceDeclarationSyntax>());
        }
        else
        {
            StructDeclarationSyntax structSyntax = (StructDeclarationSyntax)Assert.Single(this.FindGeneratedType(ifaceName));
            ifaceSyntax = Assert.Single(structSyntax.Members.OfType<InterfaceDeclarationSyntax>(), m => m.Identifier.ValueText == "Interface");
        }

        // Check a property where we expect just a getter.
        Assert.NotNull(FindAccessor(ifaceSyntax, "PrimaryInterface", SyntaxKind.GetAccessorDeclaration));
        Assert.Null(FindAccessor(ifaceSyntax, "PrimaryInterface", SyntaxKind.SetAccessorDeclaration));

        // Check a property where we expect both a getter and setter.
        Assert.NotNull(FindAccessor(ifaceSyntax, "CLSID", SyntaxKind.GetAccessorDeclaration));
        Assert.NotNull(FindAccessor(ifaceSyntax, "CLSID", SyntaxKind.SetAccessorDeclaration));
    }

    /// <summary>
    /// Verifies that property eligibility depends on signature parameters rather than optional return metadata rows.
    /// </summary>
    /// <param name="allowMarshaling">Whether to project managed interfaces or unmanaged structs.</param>
    /// <param name="preserveSig">Whether the configuration preserves all method signatures.</param>
    [Theory, CombinatorialData]
    public void COMPropertiesWithOptionalReturnRows(bool allowMarshaling, bool preserveSig)
    {
        string metadataPath = Path.Combine(Path.GetDirectoryName(Assembly.GetExecutingAssembly().Location!)!, "ExternalMetadata", "ComProperties.winmd");
        this.generator = this.CreateSuperGenerator(
            [.. DefaultMetadataPaths, metadataPath],
            DefaultTestGeneratorOptions with
            {
                AllowMarshaling = allowMarshaling,
                ComInterop = new() { PreserveSigMethods = preserveSig ? ["*"] : [] },
            });
        Assert.True(this.generator.TryGenerate("IOptionalReturnRow", CancellationToken.None));
        this.CollectGeneratedCode(this.generator);

        BaseTypeDeclarationSyntax declaration = Assert.Single(this.FindGeneratedType("IOptionalReturnRow"));
        InterfaceDeclarationSyntax iface = allowMarshaling
            ? Assert.IsType<InterfaceDeclarationSyntax>(declaration)
            : Assert.Single(Assert.IsType<StructDeclarationSyntax>(declaration).Members.OfType<InterfaceDeclarationSyntax>());
        foreach (string suffix in new[] { "WithReturnRow", "WithoutReturnRow" })
        {
            Assert.Equal(!preserveSig, FindAccessor(iface, suffix, SyntaxKind.GetAccessorDeclaration) is not null);
            Assert.Equal(!preserveSig, FindAccessor(iface, suffix, SyntaxKind.SetAccessorDeclaration) is not null);
            Assert.Equal(!preserveSig, FindAccessor(iface, "Set" + suffix, SyntaxKind.SetAccessorDeclaration) is not null);
            if (!allowMarshaling)
            {
                Assert.Equal(!preserveSig, FindAccessor(declaration, suffix, SyntaxKind.GetAccessorDeclaration) is not null);
                Assert.Equal(!preserveSig, FindAccessor(declaration, suffix, SyntaxKind.SetAccessorDeclaration) is not null);
                Assert.Equal(!preserveSig, FindAccessor(declaration, "Set" + suffix, SyntaxKind.SetAccessorDeclaration) is not null);
            }

            foreach (string exclusion in new[] { "NotOut", "NotHresult", "Preserved", "NotSpecialName", "Indexed", "Zero" })
            {
                Assert.Null(FindAccessor(iface, exclusion + suffix, SyntaxKind.GetAccessorDeclaration));
                Assert.Contains(iface.Members.OfType<MethodDeclarationSyntax>(), m => m.Identifier.ValueText == "get_" + exclusion + suffix);
            }
        }

        if (!preserveSig)
        {
            this.compilation = this.AddCode($$"""
                static unsafe class Consumer
                {
                    static void Use(ComProperties.IOptionalReturnRow{{(allowMarshaling ? string.Empty : "*")}} value)
                    {
                        value{{(allowMarshaling ? "." : "->")}}WithReturnRow = value{{(allowMarshaling ? "." : "->")}}WithoutReturnRow;
                        value{{(allowMarshaling ? "." : "->")}}WithoutReturnRow = value{{(allowMarshaling ? "." : "->")}}WithReturnRow;
                        value{{(allowMarshaling ? "." : "->")}}SetWithReturnRow = 1;
                        value{{(allowMarshaling ? "." : "->")}}SetWithoutReturnRow = 2;
                    }
                }
                """);
        }

        this.AssertNoDiagnostics(logAllGeneratedCode: false);
    }

    [Theory, PairwiseData]
    public void COMPropertiesAreGeneratedAsInterfaceProperties_NonConsecutiveAccessors(bool allowMarshaling)
    {
        const string ifaceName = "IUIAutomationProxyFactoryEntry";
        this.generator = this.CreateGenerator(DefaultTestGeneratorOptions with { AllowMarshaling = allowMarshaling });
        this.GenerateApi(ifaceName);
        InterfaceDeclarationSyntax ifaceSyntax;
        if (allowMarshaling)
        {
            ifaceSyntax = Assert.Single(this.FindGeneratedType(ifaceName).OfType<InterfaceDeclarationSyntax>());
        }
        else
        {
            StructDeclarationSyntax structSyntax = (StructDeclarationSyntax)Assert.Single(this.FindGeneratedType(ifaceName));
            ifaceSyntax = Assert.Single(structSyntax.Members.OfType<InterfaceDeclarationSyntax>(), m => m.Identifier.ValueText == "Interface");
        }

        // Check for a property where the interface declares the getter and setter in non-consecutive rows of the VMT.
        Assert.Null(FindAccessor(ifaceSyntax, "ClassName", SyntaxKind.GetAccessorDeclaration));
        Assert.Null(FindAccessor(ifaceSyntax, "ClassName", SyntaxKind.SetAccessorDeclaration));
    }

    [Fact]
    public void COMPropertiesAreGeneratedAsStructProperties()
    {
        const string ifaceName = "IADsClass";
        this.generator = this.CreateGenerator(DefaultTestGeneratorOptions with { AllowMarshaling = false });
        this.GenerateApi(ifaceName);
        StructDeclarationSyntax structSyntax = Assert.Single(this.FindGeneratedType(ifaceName).OfType<StructDeclarationSyntax>());

        // Check a property where we expect just a getter.
        Assert.NotNull(FindAccessor(structSyntax, "PrimaryInterface", SyntaxKind.GetAccessorDeclaration));
        Assert.Null(FindAccessor(structSyntax, "PrimaryInterface", SyntaxKind.SetAccessorDeclaration));

        // Check a property where we expect both a getter and setter.
        Assert.NotNull(FindAccessor(structSyntax, "CLSID", SyntaxKind.GetAccessorDeclaration));
        Assert.NotNull(FindAccessor(structSyntax, "CLSID", SyntaxKind.SetAccessorDeclaration));
    }

    [Fact]
    public void COMPropertiesAreGeneratedAsStructProperties_NonConsecutiveAccessors()
    {
        const string ifaceName = "IUIAutomationProxyFactoryEntry";
        this.generator = this.CreateGenerator(DefaultTestGeneratorOptions with { AllowMarshaling = false });
        this.GenerateApi(ifaceName);
        StructDeclarationSyntax structSyntax = Assert.Single(this.FindGeneratedType(ifaceName).OfType<StructDeclarationSyntax>());

        // Check for a property where the interface declares the getter and setter in non-consecutive rows of the VMT.
        // For structs, we can still declare both as accessors because we implement them, provided they have the same type.
        Assert.NotNull(FindAccessor(structSyntax, "CanCheckBaseClass", SyntaxKind.GetAccessorDeclaration));
        Assert.NotNull(FindAccessor(structSyntax, "CanCheckBaseClass", SyntaxKind.SetAccessorDeclaration));

        // And in some cases, the types are *not* the same, so don't generate any property.
        Assert.Null(FindAccessor(structSyntax, "ClassName", SyntaxKind.GetAccessorDeclaration));
        Assert.Null(FindAccessor(structSyntax, "ClassName", SyntaxKind.SetAccessorDeclaration));
        Assert.Contains(structSyntax.Members.OfType<MethodDeclarationSyntax>(), m => m.Identifier.ValueText == "get_ClassName");
        Assert.Contains(structSyntax.Members.OfType<MethodDeclarationSyntax>(), m => m.Identifier.ValueText == "put_ClassName");
    }

    /// <summary>
    /// Verifies that IPicture can be generated.
    /// It is a special case because of <see href="https://github.com/microsoft/win32metadata/issues/1367">this metadata bug</see>.
    /// </summary>
    [Fact]
    public void COMPropertiesAreGeneratedAsStructProperties_NonConsecutiveAccessors_IPicture()
    {
        this.generator = this.CreateGenerator(DefaultTestGeneratorOptions with { AllowMarshaling = false });
        this.GenerateApi("IPicture");
    }

    [Theory, PairwiseData]
    public void COMPropertiesAreGeneratedAsMethodsWhenTheirReturnTypesDiffer([CombinatorialValues(0, 1, 2)] int marshaling)
    {
        const string ifaceName = "IHTMLImgElement";
        this.generator = this.CreateGenerator(DefaultTestGeneratorOptions with { AllowMarshaling = marshaling > 0, ComInterop = new GeneratorOptions.ComInteropOptions { UseIntPtrForComOutPointers = marshaling == 1 } });
        this.GenerateApi(ifaceName);
        InterfaceDeclarationSyntax ifaceSyntax;
        if (marshaling > 0)
        {
            ifaceSyntax = Assert.Single(this.FindGeneratedType(ifaceName).OfType<InterfaceDeclarationSyntax>());
        }
        else
        {
            StructDeclarationSyntax structSyntax = (StructDeclarationSyntax)Assert.Single(this.FindGeneratedType(ifaceName));
            ifaceSyntax = Assert.Single(structSyntax.Members.OfType<InterfaceDeclarationSyntax>(), m => m.Identifier.ValueText == "Interface");
        }

        if (marshaling == 1)
        {
            Assert.DoesNotContain(ifaceSyntax.Members.OfType<PropertyDeclarationSyntax>(), m => m.Identifier.ValueText == "border");
            Assert.Contains(ifaceSyntax.Members.OfType<MethodDeclarationSyntax>(), m => m.Identifier.ValueText == "put_border");
            Assert.Contains(ifaceSyntax.Members.OfType<MethodDeclarationSyntax>(), m => m.Identifier.ValueText == "get_border");
        }
        else
        {
            Assert.NotNull(FindAccessor(ifaceSyntax, "border", SyntaxKind.GetAccessorDeclaration));
            Assert.NotNull(FindAccessor(ifaceSyntax, "border", SyntaxKind.SetAccessorDeclaration));
        }
    }

    [Fact]
    public void WinRTInterfaceDoesntBringInMarshalerIfParamNotObject()
    {
        const string WinRTInteropInterfaceName = "IGraphicsEffectD2D1Interop";

        this.generator = this.CreateGenerator();
        Assert.True(this.generator.TryGenerate(WinRTInteropInterfaceName, CancellationToken.None));
        this.CollectGeneratedCode(this.generator);
        this.AssertNoDiagnostics();

        // Make sure the WinRT marshaler was not brought in
        Assert.Empty(this.FindGeneratedType(WinRTCustomMarshalerClass));
    }

    [Fact]
    public void WinRTInterfaceWithWinRTOutObjectUsesMarshaler()
    {
        const string WinRTInteropInterfaceName = "ICompositorDesktopInterop";
        const string WinRTClassName = "Windows.UI.Composition.Desktop.DesktopWindowTarget";

        this.GenerateApi(WinRTInteropInterfaceName);

        InterfaceDeclarationSyntax interfaceDeclaration = (InterfaceDeclarationSyntax)Assert.Single(this.FindGeneratedType(WinRTInteropInterfaceName));
        MethodDeclarationSyntax method = (MethodDeclarationSyntax)interfaceDeclaration.Members.First();
        ParameterSyntax lastParam = method.ParameterList.Parameters.Last();

        Assert.Equal($"global::{WinRTClassName}", lastParam.Type?.ToString());
        Assert.True(lastParam.Modifiers.Any(SyntaxKind.OutKeyword));

        AttributeSyntax marshalAsAttr = Assert.Single(FindAttribute(lastParam.AttributeLists, "MarshalAs"));

        Assert.True(marshalAsAttr.ArgumentList?.Arguments[0].ToString() == "UnmanagedType.CustomMarshaler");
        Assert.Single(marshalAsAttr.ArgumentList.Arguments, arg => arg.ToString() == $"MarshalCookie = \"{WinRTClassName}\"");
        Assert.Single(marshalAsAttr.ArgumentList.Arguments, arg => arg.ToString() == $"MarshalType = \"{WinRTCustomMarshalerFullName}\"");

        // Make sure the WinRT marshaler was brought in
        Assert.Single(this.FindGeneratedType(WinRTCustomMarshalerClass));
    }

    [Fact]
    public void MethodWithHRParameter()
    {
        this.compilation = this.starterCompilations["net8.0"];
        this.generator = this.CreateGenerator(DefaultTestGeneratorOptions with { AllowMarshaling = false });
        Assert.True(this.generator.TryGenerate("IFileOpenDialog", CancellationToken.None));
        this.CollectGeneratedCode(this.generator);
        this.AssertNoDiagnostics();
    }

    [Fact]
    public void AssociatedEnumOnMethodParameters()
    {
        this.GenerateApi("IShellFolderView");

        InterfaceDeclarationSyntax ifaceSyntax = Assert.Single(this.FindGeneratedType("IShellFolderView").OfType<InterfaceDeclarationSyntax>());
        MethodDeclarationSyntax methodSyntax = Assert.Single(ifaceSyntax.Members.OfType<MethodDeclarationSyntax>(), m => m.Identifier.ValueText == "Select");
        ParameterSyntax parameter = Assert.Single(methodSyntax.ParameterList.Parameters);
        Assert.Equal("SFVS_SELECT", Assert.IsType<QualifiedNameSyntax>(parameter.Type).Right.Identifier.ValueText);
    }

    [Fact]
    public void IShellFolderViewDual_ApplicationPropertyHasMarshalAsAttribute()
    {
        this.GenerateApi("IShellFolderViewDual");

        InterfaceDeclarationSyntax ifaceSyntax = Assert.Single(this.FindGeneratedType("IShellFolderViewDual").OfType<InterfaceDeclarationSyntax>());
        PropertyDeclarationSyntax applicationProperty = Assert.Single(ifaceSyntax.Members.OfType<PropertyDeclarationSyntax>(), p => p.Identifier.ValueText == "Application");
        AccessorDeclarationSyntax getAccessor = Assert.Single(applicationProperty.AccessorList!.Accessors, a => a.Kind() == SyntaxKind.GetAccessorDeclaration);

        // Check that the return attribute list has MarshalAs attribute
        AttributeSyntax marshalAsAttr = Assert.Single(FindAttribute(getAccessor.AttributeLists, "MarshalAs"));

        // Verify it's using the correct UnmanagedType for IDispatch
        Assert.NotNull(marshalAsAttr.ArgumentList);
        Assert.Contains(marshalAsAttr.ArgumentList.Arguments, arg =>
            arg.Expression is MemberAccessExpressionSyntax { Name: IdentifierNameSyntax { Identifier: { ValueText: "IDispatch" } } });
    }

    [Theory, CombinatorialData]
    public void InterestingUnmarshaledComInterfaces(
        [CombinatorialValues(
        "IUnknown",
        "IDispatch",
        "IInspectable")]
        string api,
        [CombinatorialMemberData(nameof(TFMDataNoNetFx35))]
        string tfm)
    {
        this.compilation = this.starterCompilations[tfm];
        this.generator = this.CreateGenerator(DefaultTestGeneratorOptions with { AllowMarshaling = false });
        this.GenerateApi(api);
    }

    [Theory]
    [CombinatorialData]
    public void InterestingComInterfaces(
        [CombinatorialValues(
            "IVssCreateWriterMetadata", // A non-COM compliant interface (since it doesn't derive from IUnknown).
            "IProtectionPolicyManagerInterop3", // An IInspectable-derived interface.
            "ICompositionCapabilitiesInteropFactory", // An interface with managed types.
            "IPicture", // An interface with properties that cannot be represented as properties.
            "ID2D1DeviceContext2", // CreateLookupTable3D takes fixed length arrays as parameters
            "IVPBaseConfig", // GetConnectInfo has a CountParamIndex that points to an [In, Out] parameter.
            "IXAudio2SourceVoice", // Requires switch to unmanaged IXAudio2Voice struct which verifies type names retain the _unmanaged suffix everywhere required.
            "MSP_EVENT_INFO", // Generates ITStream_unmanaged and ITTerminal_unmanaged
            "IWMDMDevice2")] // The GetSpecifyPropertyPages method has an NativeArrayInfo.CountParamIndex pointing at an [Out] parameter.
        string api,
        bool allowMarshaling)
    {
        this.compilation = this.starterCompilations["net8.0"];
        this.generator = this.CreateGenerator(DefaultTestGeneratorOptions with { AllowMarshaling = allowMarshaling });
        this.GenerateApi(api);
    }

    /// <summary>
    /// Verifies that COM methods that accept `[Optional, In]` parameters are declared as pointers
    /// rather than `in` parameters, since the marshaller will throw NRE if the reference is null (via <see cref="Unsafe.NullRef{T}"/>).
    /// </summary>
    /// <seealso href="https://github.com/microsoft/CsWin32/issues/1081"/>
    [Fact]
    public void OptionalInPointerParameterExposedAsPointer()
    {
        this.GenerateApi("IMMDevice");

        MethodDeclarationSyntax comMethod = this.FindGeneratedMethod("Activate").First(m => !m.Modifiers.Any(SyntaxKind.StaticKeyword));
        ParameterSyntax optionalInParam = comMethod.ParameterList.Parameters[2];
        Assert.Empty(optionalInParam.Modifiers);
        Assert.IsType<PointerTypeSyntax>(optionalInParam.Type);
    }

    [Fact]
    public void EnvironmentFailFast()
    {
        this.compilation = this.starterCompilations["net8.0"];
        this.generator = this.CreateGenerator(DefaultTestGeneratorOptions with { AllowMarshaling = false });

        // Emit something into the Environment namespace, to invite collisions.
        Assert.True(this.generator.TryGenerate("ENCLAVE_IDENTITY", CancellationToken.None));

        // Emit the interface that can require Environment.FailFast.
        Assert.True(this.generator.TryGenerate("ITypeInfo", CancellationToken.None));

        this.CollectGeneratedCode(this.generator);
        this.AssertNoDiagnostics();
    }

    [Fact]
    public void ComOutPtrTypedAsOutObject()
    {
        const string methodName = "CoCreateInstance";
        this.GenerateApi(methodName);
        Assert.Contains(this.FindGeneratedMethod(methodName), m => m.ParameterList.Parameters.Last() is { } last && last.Modifiers.Any(SyntaxKind.OutKeyword) && last.Type is PredefinedTypeSyntax { Keyword: { RawKind: (int)SyntaxKind.ObjectKeyword } });
    }

    [Fact]
    public void ComOutPtrTypedAsIntPtr()
    {
        const string methodName = "CoCreateInstance";
        this.generator = this.CreateGenerator(new GeneratorOptions { ComInterop = new() { UseIntPtrForComOutPointers = true } });
        this.GenerateApi(methodName);
        Assert.Contains(this.FindGeneratedMethod(methodName), m => m.ParameterList.Parameters.Last() is { } last && last.Modifiers.Any(SyntaxKind.OutKeyword) && last.Type is IdentifierNameSyntax { Identifier: { ValueText: "IntPtr" } });
    }

    [Fact]
    public void ComOutPtrGenericOverload_Marshaling_IShellItem()
    {
        const string methodName = "BindToHandler";
        this.generator = this.CreateGenerator(new GeneratorOptions { AllowMarshaling = true });
        this.GenerateApi("IShellItem");

        // Verify a generic <T> overload was generated with `out T` and `where T : class`.
        // Scope to the IShellItem extension class by checking the first parameter has `this` and refers to IShellItem.
        MethodDeclarationSyntax genericOverload = Assert.Single(
            this.FindGeneratedMethod(methodName),
            m => m.TypeParameterList?.Parameters.Count == 1
                && m.ParameterList.Parameters.FirstOrDefault() is { } first
                && first.Modifiers.Any(SyntaxKind.ThisKeyword)
                && first.Type?.ToString().Contains("IShellItem") == true);
        Assert.Contains(genericOverload.ConstraintClauses, cc => cc.Constraints.Any(c => c is ClassOrStructConstraintSyntax { ClassOrStructKeyword.RawKind: (int)SyntaxKind.ClassKeyword }));

        // The last parameter should be `out T`.
        ParameterSyntax ppvParam = genericOverload.ParameterList.Parameters.Last();
        Assert.True(ppvParam.Modifiers.Any(SyntaxKind.OutKeyword));
        Assert.IsType<IdentifierNameSyntax>(ppvParam.Type);
        Assert.Equal("T", ((IdentifierNameSyntax)ppvParam.Type).Identifier.ValueText);
    }

    [Fact]
    public void ComOutPtrGenericOverload_NoMarshaling_IShellItem()
    {
        const string methodName = "BindToHandler";
        this.generator = this.CreateGenerator(new GeneratorOptions { AllowMarshaling = false });
        this.GenerateApi("IShellItem");

        // Verify a generic <T> overload was generated with `out T*` and `where T : unmanaged`.
        MethodDeclarationSyntax genericOverload = Assert.Single(
            this.FindGeneratedMethod(methodName),
            m => m.TypeParameterList?.Parameters.Count == 1 && m.Parent is StructDeclarationSyntax { Identifier.ValueText: "IShellItem" });
        Assert.Contains(genericOverload.ConstraintClauses, cc => cc.Constraints.Any(c => c is TypeConstraintSyntax { Type: IdentifierNameSyntax { Identifier.ValueText: "unmanaged" } }));

        // The last parameter should be `out T*`.
        ParameterSyntax ppvParam = genericOverload.ParameterList.Parameters.Last();
        Assert.True(ppvParam.Modifiers.Any(SyntaxKind.OutKeyword));
        Assert.IsType<PointerTypeSyntax>(ppvParam.Type);
        Assert.Equal("T", ((IdentifierNameSyntax)((PointerTypeSyntax)ppvParam.Type).ElementType).Identifier.ValueText);
    }

    [Fact]
    public void ComOutPtrGenericOverload_OptOut()
    {
        const string methodName = "BindToHandler";
        this.generator = this.CreateGenerator(new GeneratorOptions
        {
            AllowMarshaling = true,
            FriendlyOverloads = new GeneratorOptions.FriendlyOverloadOptions { ComOutPtrGenericOverloads = false },
        });
        this.GenerateApi("IShellItem");

        // With the opt-out, no generic overloads should be generated for COM interface methods.
        Assert.DoesNotContain(
            this.FindGeneratedMethod(methodName),
            m => m.TypeParameterList?.Parameters.Count == 1);
    }

    [Fact]
    public void ComOutPtrGenericOverload_CoCreateInstance()
    {
        // CoCreateInstance follows the IID_PPV_ARGS pattern — the friendly overload should be generic.
        const string methodName = "CoCreateInstance";
        this.GenerateApi(methodName);

        MethodDeclarationSyntax genericOverload = Assert.Single(
            this.FindGeneratedMethod(methodName),
            m => m.TypeParameterList?.Parameters.Count == 1);

        // 4 parameters: rclsid, pUnkOuter, dwClsContext, ppv (riid removed).
        Assert.Equal(4, genericOverload.ParameterList.Parameters.Count);
    }

    [Fact]
    public void ComOutPtrGenericOverload_IntPtrMode_Skipped()
    {
        // When UseIntPtrForComOutPointers is true, no generic overload should be generated.
        const string methodName = "BindToHandler";
        this.generator = this.CreateGenerator(new GeneratorOptions
        {
            AllowMarshaling = true,
            ComInterop = new GeneratorOptions.ComInteropOptions { UseIntPtrForComOutPointers = true },
        });
        this.GenerateApi("IShellItem");

        Assert.DoesNotContain(
            this.FindGeneratedMethod(methodName),
            m => m.TypeParameterList?.Parameters.Count == 1);
    }

    /// <summary>
    /// Regression test for <see href="https://github.com/microsoft/CsWin32/issues/1604">#1604</see>.
    /// D3D12 device creation methods like CreateCommandQueue should get generic overloads.
    /// </summary>
    [Theory, PairwiseData]
    public void ComOutPtrGenericOverload_D3D12_CreateCommandQueue(bool allowMarshaling)
    {
        const string methodName = "CreateCommandQueue";
        this.generator = this.CreateGenerator(new GeneratorOptions { AllowMarshaling = allowMarshaling });
        this.GenerateApi("ID3D12Device");

        // Verify a generic <T> overload was generated.
        Assert.Contains(
            this.FindGeneratedMethod(methodName),
            m => m.TypeParameterList?.Parameters.Count == 1);
    }

    /// <summary>
    /// Regression test for <see href="https://github.com/microsoft/CsWin32/issues/1608">#1608</see>.
    /// Optional IID_PPV_ARGS out parameters should still get managed generic overloads.
    /// </summary>
    [Theory, PairwiseData]
    public void ComOutPtrGenericOverload_D3D12_OptionalOutCreateCommittedResource(bool useComSourceGenerators)
    {
        const string methodName = "CreateCommittedResource";
        if (useComSourceGenerators)
        {
            this.compilation = this.starterCompilations["net10.0"];
            this.parseOptions = this.parseOptions.WithLanguageVersion(GetLanguageVersionForTfm("net10.0") ?? LanguageVersion.Latest);
        }

        this.generator = this.CreateGenerator(new GeneratorOptions
        {
            AllowMarshaling = true,
            ComInterop = new GeneratorOptions.ComInteropOptions { UseComSourceGenerators = useComSourceGenerators },
        });
        Assert.True(this.generator.TryGenerate("ID3D12Device", CancellationToken.None));
        this.CollectGeneratedCode(this.generator);
        this.AssertNoDiagnostics(
            this.compilation,
            logAllGeneratedCode: false,
            acceptable: d => useComSourceGenerators && (d.Id is "CS8795" or "CS1574"));

        List<MethodDeclarationSyntax> genericOverloads = this.FindGeneratedMethod(methodName)
            .Where(m => m.TypeParameterList?.Parameters.Count == 1
                && m.ParameterList.Parameters.FirstOrDefault() is { } first
                && first.Modifiers.Any(SyntaxKind.ThisKeyword)
                && first.Type?.ToString().Contains("ID3D12Device") == true)
            .ToList();

        Assert.Contains(genericOverloads, m =>
            IsClassConstrainedGeneric(m)
            && m.ParameterList.Parameters.All(p => p.Identifier.ValueText != "riidResource")
            && m.ParameterList.Parameters.Last() is { Identifier.ValueText: "ppvResource", Type: IdentifierNameSyntax { Identifier.ValueText: "T" } } ppv
            && ppv.Modifiers.Any(SyntaxKind.OutKeyword));
    }

    /// <summary>
    /// Regression test for <see href="https://github.com/microsoft/CsWin32/issues/374">#374</see>.
    /// IMoniker.BindToObject should get a generic overload.
    /// </summary>
    [Theory, PairwiseData]
    public void ComOutPtrGenericOverload_IMoniker_BindToObject(bool allowMarshaling)
    {
        const string methodName = "BindToObject";
        this.generator = this.CreateGenerator(new GeneratorOptions { AllowMarshaling = allowMarshaling });
        this.GenerateApi("IMoniker");

        Assert.Contains(
            this.FindGeneratedMethod(methodName),
            m => m.TypeParameterList?.Parameters.Count == 1);
    }

    [Fact]
    public void AutoWinRTMarshalling_GeneratesInternalHelpers()
    {
        this.GenerateMarshaledComApi("IShellItem");

        var marshaller = Assert.IsType<ClassDeclarationSyntax>(Assert.Single(this.FindGeneratedType("ComOrWinRTObjectMarshaller")));
        Assert.Contains(marshaller.Modifiers, m => m.IsKind(SyntaxKind.InternalKeyword));
        Assert.Contains(marshaller.AttributeLists, al => IsAttributePresent(al, "global::System.CodeDom.Compiler.GeneratedCode"));

        var helper = Assert.IsType<ClassDeclarationSyntax>(Assert.Single(this.FindGeneratedType("ComOutPtr")));
        Assert.Contains(helper.Modifiers, m => m.IsKind(SyntaxKind.InternalKeyword));
        Assert.Contains(helper.AttributeLists, al => IsAttributePresent(al, "global::System.CodeDom.Compiler.GeneratedCode"));
        Assert.NotEmpty(helper.GetLeadingTrivia().SelectMany(trivia => trivia.GetStructure()?.DescendantNodes().OfType<XmlElementSyntax>() ?? []));
        Assert.Contains(helper.Members.OfType<MethodDeclarationSyntax>(), m => m.Identifier.ValueText == "FromManaged");

        Assert.Empty(this.FindGeneratedType("ComOutPtrMarshalling"));
        Assert.Empty(this.FindGeneratedType("ComOutPtrHelpers"));
        Assert.Empty(this.FindGeneratedType("IShellItem__ComOutPtrRaw"));
    }

    [Fact]
    public void AutoWinRTMarshalling_FriendlyOverloadHasGenericSignature()
    {
        this.GenerateMarshaledComApi("IShellItem");

        MethodDeclarationSyntax overload = this.FindComOutPtrOverload("BindToHandler", "IShellItem");
        Assert.Equal(4, overload.ParameterList.Parameters.Count);
        Assert.True(IsClassConstrainedGeneric(overload));
        Assert.Contains(overload.TypeParameterList!.Parameters.Single().AttributeLists, al => IsAttributePresent(al, "DynamicallyAccessedMembers"));
        Assert.Equal("T", overload.ParameterList.Parameters.Last().Type!.ToString());
    }

    [Fact]
    public void AutoWinRTMarshalling_FlatPInvokeUsesCustomMarshaller()
    {
        this.GenerateMarshaledComApi("SHCreateItemFromParsingName");

        MethodDeclarationSyntax declaration = Assert.Single(
            this.FindGeneratedMethod("SHCreateItemFromParsingName"),
            m => m.TypeParameterList is null && FindAttribute(m.AttributeLists, "LibraryImport").Any());
        Assert.Equal("global::System.Guid*", declaration.ParameterList.Parameters[^2].Type!.ToString());

        ParameterSyntax ppv = declaration.ParameterList.Parameters.Last();
        Assert.True(ppv.Modifiers.Any(SyntaxKind.OutKeyword));
        Assert.Equal("object", ppv.Type!.ToString());
        AssertMarshallerType(ppv, "ComOrWinRTObjectMarshaller");
        Assert.Empty(FindAttribute(ppv.AttributeLists, "MarshalAs"));

        Assert.Empty(this.FindGeneratedMethod("SHCreateItemFromParsingName__ComOutPtrRaw"));
        this.FindComOutPtrOverload("SHCreateItemFromParsingName", "PInvoke");
    }

    [Theory]
    [InlineData("IShellItem", "BindToHandler", "IShellItem", false)]
    [InlineData("SHCreateItemFromParsingName", "SHCreateItemFromParsingName", "PInvoke", false)]
    [InlineData("IShellItem", "BindToHandler", "IShellItem", true)]
    [InlineData("SHCreateItemFromParsingName", "SHCreateItemFromParsingName", "PInvoke", true)]
    public void AutoWinRTMarshalling_OnlyBuiltInComUsesTypedConversion(string api, string method, string declaringType, bool useComSourceGenerators)
    {
        this.GenerateMarshaledComApi(api, useComSourceGenerators: useComSourceGenerators);

        MethodDeclarationSyntax overload = this.FindComOutPtrOverload(method, declaringType);
        IEnumerable<MemberAccessExpressionSyntax> conversions = overload.DescendantNodes().OfType<MemberAccessExpressionSyntax>()
            .Where(access => access.Name.Identifier.ValueText == "ConvertToManaged");
        if (useComSourceGenerators && api == "SHCreateItemFromParsingName")
        {
            Assert.Empty(conversions);
        }
        else
        {
            Assert.Equal(!useComSourceGenerators, Assert.Single(conversions).Name is GenericNameSyntax);
        }

        var marshaller = Assert.IsType<ClassDeclarationSyntax>(Assert.Single(this.FindGeneratedType("ComOrWinRTObjectMarshaller")));
        Assert.Equal(
            useComSourceGenerators ? 0 : 2,
            marshaller.Members.OfType<MethodDeclarationSyntax>().Count(m => m.Identifier.ValueText == "ConvertToManaged" && m.TypeParameterList is not null));
    }

    [Fact]
    public void AutoWinRTMarshalling_GeneratedComUsesNativeOutputPointer()
    {
        this.GenerateMarshaledComApi("IShellItem");

        var iface = Assert.IsType<InterfaceDeclarationSyntax>(Assert.Single(this.FindGeneratedType("IShellItem")));
        MethodDeclarationSyntax method = Assert.Single(iface.Members.OfType<MethodDeclarationSyntax>(), m => m.Identifier.ValueText == "BindToHandler");

        ParameterSyntax riid = method.ParameterList.Parameters[^2];
        Assert.Equal("global::System.Guid*", riid.Type!.ToString());
        Assert.Empty(FindAttribute(riid.AttributeLists, "global::System.Runtime.InteropServices.Marshalling.MarshalUsing"));

        ParameterSyntax ppv = method.ParameterList.Parameters.Last();
        Assert.Equal("void*", ppv.Type!.ToString());
        Assert.True(ppv.Modifiers.Any(SyntaxKind.OutKeyword));
        Assert.Empty(FindAttribute(ppv.AttributeLists, "global::System.Runtime.InteropServices.Marshalling.MarshalUsing"));
        Assert.Empty(FindAttribute(ppv.AttributeLists, "MarshalAs"));
    }

    [Fact]
    public void AutoWinRTMarshalling_NativeMethodsOptOutPreservesLegacyProjection()
    {
        this.GenerateMarshaledComApi(
            "IShellItem",
            options => options with
            {
                ComInterop = options.ComInterop with { AutoWinRTMarshalling = false },
            });

        Assert.Empty(this.FindGeneratedType("ComOrWinRTObjectMarshaller"));
        Assert.Single(this.FindGeneratedType("ComOutPtr"));
        var iface = Assert.IsType<InterfaceDeclarationSyntax>(Assert.Single(this.FindGeneratedType("IShellItem")));
        MethodDeclarationSyntax method = Assert.Single(iface.Members.OfType<MethodDeclarationSyntax>(), m => m.Identifier.ValueText == "BindToHandler");
        Assert.Equal("global::System.Guid*", method.ParameterList.Parameters[^2].Type!.ToString());
        Assert.Equal("void*", method.ParameterList.Parameters.Last().Type!.ToString());
        Assert.Empty(FindAttribute(method.ParameterList.Parameters.Last().AttributeLists, "MarshalAs"));

        MethodDeclarationSyntax overload = this.FindComOutPtrOverload("BindToHandler", "IShellItem");
        Assert.DoesNotContain(overload.TypeParameterList!.Parameters.Single().AttributeLists, al => IsAttributePresent(al, "DynamicallyAccessedMembers"));
    }

    [Fact]
    public void AutoWinRTMarshalling_WithoutCsWinRTOmitsAdaptiveProjection()
    {
        this.GenerateMarshaledComApi("IShellItem", withCsWinRT: false);

        Assert.Empty(this.FindGeneratedType("ComOrWinRTObjectMarshaller"));
        Assert.Single(this.FindGeneratedType("ComOutPtr"));
        Assert.DoesNotContain(
            this.compilation.SyntaxTrees.SelectMany(tree => tree.GetRoot().DescendantNodes().OfType<AttributeSyntax>()),
            attribute => IsMarshallerAttribute(attribute, "ComOrWinRTObjectMarshaller"));
    }

    [Fact]
    public void AutoWinRTMarshalling_FriendlyOverloadOptOutStillMarshalsAbi()
    {
        this.GenerateMarshaledComApi(
            "IShellItem",
            options => options with
            {
                FriendlyOverloads = new GeneratorOptions.FriendlyOverloadOptions { ComOutPtrGenericOverloads = false },
            });

        Assert.Single(this.FindGeneratedType("ComOrWinRTObjectMarshaller"));
        Assert.Single(this.FindGeneratedType("ComOutPtr"));
        Assert.DoesNotContain(this.FindGeneratedMethod("BindToHandler"), m => m.TypeParameterList?.Parameters.Count == 1);

        var iface = Assert.IsType<InterfaceDeclarationSyntax>(Assert.Single(this.FindGeneratedType("IShellItem")));
        MethodDeclarationSyntax method = Assert.Single(iface.Members.OfType<MethodDeclarationSyntax>(), m => m.Identifier.ValueText == "BindToHandler");
        Assert.Equal("void*", method.ParameterList.Parameters.Last().Type!.ToString());
        Assert.Empty(method.ParameterList.Parameters.Last().AttributeLists);
    }

    [Theory, PairwiseData]
    public void IClassFactory_UsesNativeComOutPtrAbi(bool useComSourceGenerators, bool autoWinRTMarshalling)
    {
        if (useComSourceGenerators)
        {
            this.compilation = this.starterCompilations["net10.0"];
            this.parseOptions = this.parseOptions.WithLanguageVersion(GetLanguageVersionForTfm("net10.0") ?? LanguageVersion.Latest);
        }

        this.generator = this.CreateGenerator(new GeneratorOptions
        {
            AllowMarshaling = true,
            ComInterop = new GeneratorOptions.ComInteropOptions
            {
                UseComSourceGenerators = useComSourceGenerators,
                AutoWinRTMarshalling = autoWinRTMarshalling,
            },
        });
        this.GenerateApi("IClassFactory");

        var iface = Assert.IsType<InterfaceDeclarationSyntax>(Assert.Single(this.FindGeneratedType("IClassFactory")));
        MethodDeclarationSyntax method = Assert.Single(iface.Members.OfType<MethodDeclarationSyntax>(), m => m.Identifier.ValueText == "CreateInstance");
        ParameterSyntax ppv = method.ParameterList.Parameters.Last();
        Assert.Equal("void*", ppv.Type!.ToString());
        Assert.True(ppv.Modifiers.Any(SyntaxKind.OutKeyword));
        Assert.Empty(ppv.AttributeLists);

        MethodDeclarationSyntax overload = this.FindComOutPtrOverload("CreateInstance", "IClassFactory");
        InvocationExpressionSyntax invocation = Assert.Single(overload.DescendantNodes().OfType<InvocationExpressionSyntax>(), i => i.Expression.ToString().EndsWith(".CreateInstance", StringComparison.Ordinal));
        Assert.True(invocation.ArgumentList.Arguments.Last().RefKindKeyword.IsKind(SyntaxKind.OutKeyword));
        Assert.Single(this.FindGeneratedType("ComOutPtr"));
    }

    [Theory, PairwiseData]
    public void NonCOMInterfaceReferences(bool allowMarshaling)
    {
        var options = DefaultTestGeneratorOptions with { AllowMarshaling = allowMarshaling };
        this.generator = this.CreateGenerator(options);
        const string methodName = "D3DCompile"; // A method whose signature references non-COM interface ID3DInclude
        this.GenerateApi(methodName);

        // The generated methods MUST reference the "interface" (which must actually be generated as a struct) by pointer.
        Assert.Contains(this.FindGeneratedType("ID3DInclude"), t => t is StructDeclarationSyntax);
        Assert.All(this.FindGeneratedMethod(methodName), m =>
        {
            var parameter = m.ParameterList.Parameters.First(x => x.Identifier.ValueText == "pInclude");
            Assert.True(parameter.Type is PointerTypeSyntax { ElementType: QualifiedNameSyntax { Right: IdentifierNameSyntax { Identifier: { ValueText: "ID3DInclude" } } } });
        });
    }

    [Theory, PairwiseData]
    public void COMInterfaceWithSupportedOSPlatform(bool netstandard, bool allowMarshaling)
    {
        this.compilation = this.starterCompilations[netstandard ? "netstandard2.0" : "net8.0"];
        const string typeName = "IInkCursors";
        this.generator = this.CreateGenerator(DefaultTestGeneratorOptions with { AllowMarshaling = allowMarshaling });
        this.GenerateApi(typeName);

        var iface = this.FindGeneratedType(typeName).Single();

        if (netstandard)
        {
            Assert.DoesNotContain(iface.AttributeLists, al => IsAttributePresent(al, "SupportedOSPlatform"));
        }
        else
        {
            Assert.Contains(iface.AttributeLists, al => IsAttributePresent(al, "SupportedOSPlatform"));
        }
    }

    [Fact]
    public void IStream_ProducesPopulateVTable()
    {
        this.compilation = this.starterCompilations["net8.0"];
        const string typeName = "IStream";
        this.generator = this.CreateGenerator(DefaultTestGeneratorOptions with { AllowMarshaling = false });
        this.GenerateApi(typeName);
        var iface = (StructDeclarationSyntax)this.FindGeneratedType(typeName).Single();
        Assert.Single(iface.Members.OfType<MethodDeclarationSyntax>(), m => m.Identifier.ValueText == "PopulateVTable");
    }

    [Fact]
    public void IPersistFile_DerivesFromIComIID()
    {
        this.compilation = this.starterCompilations["net8.0"];
        const string typeName = "IPersistFile";
        this.generator = this.CreateGenerator(DefaultTestGeneratorOptions with { AllowMarshaling = false });
        this.GenerateApi(typeName);
        var iface = (StructDeclarationSyntax)this.FindGeneratedType(typeName).Single();
        Assert.NotNull(iface.BaseList);
        Assert.Single(iface.BaseList.Types, bt => bt.Type.ToString().Contains("IComIID"));
    }

    [Theory, PairwiseData]
    public void ITypeNameBuilder_ToStringOverload(bool allowMarshaling)
    {
        const string typeName = "ITypeNameBuilder";
        this.generator = this.CreateGenerator(DefaultTestGeneratorOptions with { AllowMarshaling = allowMarshaling });
        this.GenerateApi(typeName);
    }

    [Fact]
    public void ReferencesToStructWithFlexibleArrayAreAlwaysPointers()
    {
        this.GenerateApi("IAMLine21Decoder");
        Assert.All(this.FindGeneratedMethod("SetOutputFormat"), m => Assert.IsType<PointerTypeSyntax>(m.ParameterList.Parameters[0].Type));

        // Assert that the 'unmanaged' declaration of the struct is the *only* declaration.
        Assert.Single(this.FindGeneratedType("BITMAPINFO"));
        Assert.Empty(this.FindGeneratedType("BITMAPINFO_unmanaged"));
    }

    [Theory]
    [CombinatorialData]
    public void COMInterfaceIIDInterfaceOnAppropriateTFMs(
        bool allowMarshaling,
        [CombinatorialValues("net8.0", "net9.0")] string tfm)
    {
        const string structName = "IEnumBstr";
        this.compilation = this.starterCompilations[tfm];
        this.parseOptions = this.parseOptions.WithLanguageVersion(GetLanguageVersionForTfm(tfm) ?? LanguageVersion.Latest);
        this.generator = this.CreateGenerator(DefaultTestGeneratorOptions with { AllowMarshaling = allowMarshaling });
        this.GenerateApi(structName);

        BaseTypeDeclarationSyntax type = this.FindGeneratedType(structName).Single();
        IEnumerable<BaseTypeSyntax> actual = type.BaseList?.Types ?? Enumerable.Empty<BaseTypeSyntax>();
        Predicate<BaseTypeSyntax> predicate = t => t.Type.ToString().Contains("IComIID");

        // Static interface members requires C# 11 and .NET 7+.
        // And COM *interfaces* are not allowed to have them, so assert we only generate them on structs.
        if (this.parseOptions.LanguageVersion >= LanguageVersion.CSharp11 && type is StructDeclarationSyntax)
        {
            Assert.Contains(actual, predicate);
        }
        else
        {
            Assert.DoesNotContain(actual, predicate);
        }
    }

    /// <summary>
    /// Regression test for <see href="https://github.com/microsoft/CsWin32/issues/1704">issue 1704</see>:
    /// the <c>IComIID</c> interface (and its attachment on generated COM structs) must also be emitted
    /// on target frameworks that do not support static abstract interface members
    /// (<c>net472</c>, <c>netstandard2.0</c>), using an instance-form property.
    /// </summary>
    [Theory]
    [CombinatorialData]
    public void COMInterfaceIIDInterfaceOnDownlevelTFMs(
        [CombinatorialValues("net472", "netstandard2.0")] string tfm)
    {
        const string structName = "IEnumBstr";
        this.compilation = this.starterCompilations[tfm];
        this.generator = this.CreateGenerator(DefaultTestGeneratorOptions with { AllowMarshaling = false });
        this.GenerateApi(structName);

        BaseTypeDeclarationSyntax type = this.FindGeneratedType(structName).Single();
        Assert.IsType<StructDeclarationSyntax>(type);
        IEnumerable<BaseTypeSyntax> baseTypes = type.BaseList?.Types ?? Enumerable.Empty<BaseTypeSyntax>();
        Assert.Contains(baseTypes, t => t.Type.ToString().Contains("IComIID"));

        // The IComIID interface itself must be generated.
        InterfaceDeclarationSyntax icomIidDecl = Assert.IsType<InterfaceDeclarationSyntax>(this.FindGeneratedType("IComIID").Single());

        // Its Guid property must be instance-form (no 'static' modifier) on these TFMs,
        // and must be `ref readonly Guid` to match the dotnet/winforms polyfill shape.
        PropertyDeclarationSyntax guidProp = icomIidDecl.Members.OfType<PropertyDeclarationSyntax>().Single(p => p.Identifier.ValueText == "Guid");
        Assert.DoesNotContain(guidProp.Modifiers, m => m.IsKind(SyntaxKind.StaticKeyword));
        Assert.DoesNotContain(guidProp.Modifiers, m => m.IsKind(SyntaxKind.AbstractKeyword));
        string guidPropText = guidProp.NormalizeWhitespace().ToFullString();
        Assert.Contains("ref readonly Guid Guid", guidPropText);

        // And the struct must contain an explicit interface implementation of IComIID.Guid,
        // also as `ref readonly Guid` (matching the WinForms `ref Unsafe.AsRef(in IID_Guid)` pattern).
        var explicitImpl = ((StructDeclarationSyntax)type).Members.OfType<PropertyDeclarationSyntax>()
            .SingleOrDefault(p => p.ExplicitInterfaceSpecifier is not null && p.Identifier.ValueText == "Guid");
        Assert.NotNull(explicitImpl);
        Assert.DoesNotContain(explicitImpl!.Modifiers, m => m.IsKind(SyntaxKind.StaticKeyword));
        string implText = explicitImpl.NormalizeWhitespace().ToFullString();
        Assert.Contains("ref readonly Guid IComIID.Guid", implText);
        Assert.Contains("Unsafe.AsRef(in IID_Guid)", implText);
    }

    /// <summary>
    /// Multi-targeting regression test for <see href="https://github.com/microsoft/CsWin32/issues/1704">issue 1704</see>.
    /// Mirrors the issue's repro project (TargetFrameworks = net10.0;net472 with the exact
    /// NativeMethods.txt content) and asserts that <c>IComIID</c> is generated, attached, and
    /// usable as a generic type constraint on every TFM a typical multi-targeted project
    /// might build for — not only those that support static abstract interface members.
    /// </summary>
    [Theory]
    [CombinatorialData]
    public void IComIID_MultiTargeting_Issue1704(
        [CombinatorialValues("net472", "netstandard2.0", "net8.0", "net9.0", "net10.0")] string tfm)
    {
        this.compilation = this.starterCompilations[tfm];
        this.parseOptions = this.parseOptions.WithLanguageVersion(GetLanguageVersionForTfm(tfm) ?? LanguageVersion.Latest);
        this.generator = this.CreateGenerator(DefaultTestGeneratorOptions with { AllowMarshaling = false });

        // The exact NativeMethods.txt content from the issue repro.
        Assert.True(this.generator.TryGenerate("GetRunningObjectTable", CancellationToken.None));
        Assert.True(this.generator.TryGenerate("IRunningObjectTable", CancellationToken.None));
        Assert.True(this.generator.TryGenerate("IMoniker", CancellationToken.None));
        Assert.True(this.generator.TryGenerate("CoCreateInstance", CancellationToken.None));
        this.CollectGeneratedCode(this.generator);
        this.AssertNoDiagnostics();

        // 1. The IComIID interface itself must be generated on every TFM.
        InterfaceDeclarationSyntax icomIidDecl = Assert.IsType<InterfaceDeclarationSyntax>(this.FindGeneratedType("IComIID").Single());

        // 2. Every generated COM struct must list IComIID in its base list.
        foreach (string structName in new[] { "IRunningObjectTable", "IMoniker" })
        {
            BaseTypeDeclarationSyntax type = this.FindGeneratedType(structName).Single();
            Assert.IsType<StructDeclarationSyntax>(type);
            IEnumerable<BaseTypeSyntax> baseTypes = type.BaseList?.Types ?? Enumerable.Empty<BaseTypeSyntax>();
            Assert.Contains(baseTypes, t => t.Type.ToString().Contains("IComIID"));
        }

        // 3. Consumer code that uses IComIID as a generic constraint must compile on every TFM.
        //    Use the WinForms-style `ref readonly Guid` pattern (see dotnet/winforms IDataObject.cs)
        //    which is uniform across both static-abstract and downlevel forms — only the call site differs.
        bool hasStaticAbstract = this.parseOptions.LanguageVersion >= LanguageVersion.CSharp11
            && (tfm.StartsWith("net8", StringComparison.Ordinal)
                || tfm.StartsWith("net9", StringComparison.Ordinal)
                || tfm.StartsWith("net10", StringComparison.Ordinal));

        string consumerSnippet = hasStaticAbstract
            ? """
                using System;
                using Windows.Win32;
                using Windows.Win32.System.Com;

                internal static unsafe class Issue1704Consumer
                {
                    private static ref readonly Guid GetIID<T>() where T : unmanaged, IComIID => ref T.Guid;
                    public static Guid M() => GetIID<IRunningObjectTable>();
                }
                """
            : """
                using System;
                using Windows.Win32;
                using Windows.Win32.System.Com;

                internal static unsafe class Issue1704Consumer
                {
                    private static ref readonly Guid GetIID<T>() where T : unmanaged, IComIID
                    {
                        T local = default;
                        return ref ((IComIID)local).Guid;
                    }

                    public static Guid M() => GetIID<IRunningObjectTable>();
                }
                """;

        this.compilation = this.AddCode(consumerSnippet);
        this.AssertNoDiagnostics(this.compilation, logAllGeneratedCode: false);
    }

    [Fact]
    public void FunctionPointersAsParameters()
    {
        this.GenerateApi("IContextCallback");
        MethodDeclarationSyntax method = this.FindGeneratedMethod("ContextCallback").Single(m => m.Parent is InterfaceDeclarationSyntax);
        ParameterSyntax parameter = method.ParameterList.Parameters[0];
        Assert.Contains(
            parameter.AttributeLists,
            al => al.Attributes.Any(a =>
            a is
            {
                Name: IdentifierNameSyntax { Identifier.ValueText: "MarshalAs" },
                ArgumentList.Arguments: [{ Expression: MemberAccessExpressionSyntax { Name: IdentifierNameSyntax { Identifier.ValueText: "FunctionPtr" } } }],
            }));
    }

    [Fact]
    public void NoFunctionPointerForFARPROC()
    {
        this.GenerateApi("GetProcAddress");
        MethodDeclarationSyntax method = this.FindGeneratedMethod("GetProcAddress").Single(m => m.Modifiers.Any(SyntaxKind.ExternKeyword));
        Assert.DoesNotContain(
            method.AttributeLists,
            al => al.Target is { Identifier.RawKind: (int)SyntaxKind.ReturnKeyword } && al.Attributes.Any(a =>
            a is
            {
                Name: IdentifierNameSyntax { Identifier.ValueText: "MarshalAs" },
                ArgumentList.Arguments: [{ Expression: MemberAccessExpressionSyntax { Name: IdentifierNameSyntax { Identifier.ValueText: "FunctionPtr" } } }],
            }));
    }

    [Theory, PairwiseData]
    public void IUnknown_QueryInterfaceGenericHelper(bool friendlyOverloads)
    {
        this.generator = this.CreateGenerator(new GeneratorOptions { AllowMarshaling = false, FriendlyOverloads = new GeneratorOptions.FriendlyOverloadOptions { Enabled = friendlyOverloads } });

        this.GenerateApi("IUnknown");
        bool matchFound = this.FindGeneratedMethod("QueryInterface").Any(m => m.TypeParameterList?.Parameters.Count == 1);
        Assert.Equal(friendlyOverloads, matchFound);
    }

    [Fact]
    public void IUnknown_Derived_QueryInterfaceGenericHelper()
    {
        this.generator = this.CreateGenerator(new GeneratorOptions { AllowMarshaling = false });

        this.GenerateApi("ITypeLib");
        Assert.Contains(
            this.FindGeneratedMethod("QueryInterface"),
            m => m.Parent is StructDeclarationSyntax { Identifier.Text: "ITypeLib" } && m.TypeParameterList?.Parameters.Count == 1);
    }

    [Theory, PairwiseData]
    public void TestGenerateCoCreateableClass(bool useIntPtrForComOutPtr)
    {
        this.generator = this.CreateGenerator(new GeneratorOptions { AllowMarshaling = false, ComInterop = new GeneratorOptions.ComInteropOptions { UseIntPtrForComOutPointers = useIntPtrForComOutPtr } });

        this.GenerateApi("ShellLink");

        var shellLinkType = Assert.Single(this.FindGeneratedType("ShellLink"));

        // Check that it does not have the ComImport attribute.
        Assert.DoesNotContain(shellLinkType.AttributeLists, al => al.Attributes.Any(attr => attr.Name.ToString().Contains("ComImport")));

        if (!useIntPtrForComOutPtr)
        {
            // Check that it contains a CreateInstance method
            Assert.Contains(shellLinkType.DescendantNodes().OfType<MethodDeclarationSyntax>(), method => method.Identifier.Text == "CreateInstance");
        }
    }

    [Fact]
    public void CocreatableClass_CreateInstancePreservesGenericTypeFieldsForAot()
    {
        this.GenerateMarshaledComApi("ShellLink");

        ClassDeclarationSyntax shellLinkType = Assert.IsType<ClassDeclarationSyntax>(
            Assert.Single(this.FindGeneratedType("ShellLink")));
        MethodDeclarationSyntax createInstance = Assert.Single(
            shellLinkType.Members.OfType<MethodDeclarationSyntax>(),
            method => method.Identifier.ValueText == "CreateInstance");
        TypeParameterSyntax typeParameter = Assert.Single(createInstance.TypeParameterList!.Parameters);

        Assert.Contains(
            typeParameter.AttributeLists,
            attributeList => IsAttributePresent(attributeList, "DynamicallyAccessedMembers"));
    }

    [Theory]
    [InlineData(true, "net472")]
    [InlineData(true, "net8.0")]
    [InlineData(false, "net472")]
    [InlineData(false, "net8.0")]
    public void COMInterfaceStructReturn(bool allowMarshaling, string tfm)
    {
        this.compilation = this.starterCompilations[tfm];
        this.compilation = this.compilation.WithOptions(this.compilation.Options.WithPlatform(Platform.X64));

        this.generator = this.CreateGenerator(new GeneratorOptions { AllowMarshaling = allowMarshaling });

        Assert.True(this.generator.TryGenerate("ID2D1RenderTarget", CancellationToken.None));
        Assert.True(this.generator.TryGenerate("ID3D12Device1", CancellationToken.None));
        Assert.True(this.generator.TryGenerate("ID3D12Device9", CancellationToken.None));
        Assert.True(this.generator.TryGenerate("ID3D12StateObjectProperties2", CancellationToken.None));
        this.CollectGeneratedCode(this.generator);
        this.AssertNoDiagnostics();

        var methods = this.FindGeneratedMethod("GetSize");

        // TODO: Check "GetResourceAllocationInfo"
    }

    /// <summary>
    /// Regression test for <see href="https://github.com/microsoft/CsWin32/issues/1703">issue 1703</see>:
    /// generated COM struct wrappers contain CCW thunks annotated with
    /// <c>[UnmanagedCallersOnly(CallConvs = new[] { typeof(CallConvStdcall) })]</c>, whose array-valued argument
    /// trips <c>CS3016 "Arrays as attribute arguments is not CLS-compliant"</c> under
    /// <c>[assembly: CLSCompliant(true)]</c> (a Roslyn limitation, dotnet/roslyn#68526). The generator suppresses
    /// <c>CS3016</c> in the generated file's header pragma — at the thunk site where it is reported — rather than by
    /// stamping <c>[CLSCompliant(false)]</c> on the struct, so consumers do not have to hand-author partials per type.
    /// </summary>
    [Theory]
    [CombinatorialData]
    public void COMStructWrappers_AreClsClean_Issue1703(
        [CombinatorialValues("net8.0", "net9.0", "net10.0")] string tfm)
    {
        this.compilation = this.starterCompilations[tfm];
        this.parseOptions = this.parseOptions.WithLanguageVersion(GetLanguageVersionForTfm(tfm) ?? LanguageVersion.Latest);
        this.generator = this.CreateGenerator(DefaultTestGeneratorOptions with { AllowMarshaling = false });

        // The exact NativeMethods.txt content from the issue repro.
        Assert.True(this.generator.TryGenerate("ITypeInfo", CancellationToken.None));
        Assert.True(this.generator.TryGenerate("ITypeLib", CancellationToken.None));
        Assert.True(this.generator.TryGenerate("IRecordInfo", CancellationToken.None));
        this.CollectGeneratedCode(this.generator);
        this.AssertNoDiagnostics();

        // The generator suppresses CS3016 at the thunk site; it does NOT stamp [CLSCompliant(false)] on the struct,
        // because that type-level attribute would induce CS3019/CS3021 that leak onto consumer partials (see
        // COMStructWrappers_FriendlyHelperPartial_*). No generated COM struct should carry a CLSCompliant attribute.
        foreach (string structName in new[] { "ITypeInfo", "ITypeLib", "IRecordInfo" })
        {
            var type = Assert.IsType<StructDeclarationSyntax>(this.FindGeneratedType(structName).Single());
            Assert.DoesNotContain(
                type.AttributeLists.SelectMany(al => al.Attributes),
                a => a.Name.ToString() is "CLSCompliant" or "System.CLSCompliant");
        }

        // End-to-end: a consuming assembly marked [assembly: CLSCompliant(true)] must compile
        // entirely clean — no CS3016, no CS3019, no CS3021.
        this.compilation = this.AddCode("""
            using System;

            [assembly: CLSCompliant(true)]

            internal static class Issue1703Consumer
            {
                public static void Touch()
                {
                    // Mere presence of the generated types in this CLS-compliant assembly used to trip CS3016.
                    _ = typeof(Windows.Win32.System.Com.ITypeInfo);
                    _ = typeof(Windows.Win32.System.Com.ITypeLib);
                    _ = typeof(Windows.Win32.System.Ole.IRecordInfo);
                }
            }
            """);
        this.AssertNoDiagnostics(this.compilation, logAllGeneratedCode: false);
    }

    /// <summary>
    /// Cross-compilation matrix for <see href="https://github.com/microsoft/CsWin32/issues/1703">issue 1703</see> over the
    /// default (internal) projection: every combination of target framework (<c>net472</c> / <c>net10.0</c>) and whether the
    /// consuming assembly declares <c>[assembly: CLSCompliant(true)]</c> must compile free of the issue-1703 CLS diagnostics,
    /// and no generated COM struct may carry a <c>[CLSCompliant]</c> attribute.
    /// </summary>
    /// <remarks>
    /// The relevant diagnostics are genuinely enabled in every cell (see
    /// <see cref="COMStructWrappers_ClsPragmaSuppressionsAreLoadBearing_Issue1703"/>):
    /// <list type="bullet">
    /// <item><c>CS3016</c> (array-valued attribute arguments) fires on the CCW thunks when the consuming assembly is CLS-compliant; the generator suppresses it in the generated file's header pragma, at the thunk site where it is reported.</item>
    /// <item><c>CS3019</c>/<c>CS3021</c> never arise because the generator emits no <c>[CLSCompliant(false)]</c> attribute.</item>
    /// </list>
    /// The CCW thunks (and thus the array-valued attribute) exist only on modern .NET; downlevel TFMs emit neither and are
    /// trivially clean. The <em>public</em> projection is intentionally excluded here and covered separately by
    /// <see cref="COMStructWrappers_PublicProjection_OmitsClsSuppression_Issue1703"/>.
    /// </remarks>
    [Theory]
    [CombinatorialData]
    public void COMStructWrappers_ClsComplianceMatrix_Issue1703(
        [CombinatorialValues("net472", "net10.0")] string tfm,
        bool assemblyClsCompliant)
    {
        this.compilation = this.starterCompilations[tfm];
        if (GetLanguageVersionForTfm(tfm) is LanguageVersion languageVersion)
        {
            this.parseOptions = this.parseOptions.WithLanguageVersion(languageVersion);
        }

        this.generator = this.CreateGenerator(DefaultTestGeneratorOptions with { AllowMarshaling = false });

        Assert.True(this.generator.TryGenerate("ITypeInfo", CancellationToken.None));
        Assert.True(this.generator.TryGenerate("ITypeLib", CancellationToken.None));
        Assert.True(this.generator.TryGenerate("IRecordInfo", CancellationToken.None));
        this.CollectGeneratedCode(this.generator);

        // No generated COM struct (nor its nested CCW Interface subtype) carries a CLSCompliant attribute in any cell.
        foreach (string structName in new[] { "ITypeInfo", "ITypeLib", "IRecordInfo" })
        {
            var type = Assert.IsType<StructDeclarationSyntax>(this.FindGeneratedType(structName).Single());
            Assert.DoesNotContain(
                type.AttributeLists.SelectMany(al => al.Attributes),
                a => a.Name.ToString() is "CLSCompliant" or "System.CLSCompliant");

            var nestedInterface = type.Members.OfType<InterfaceDeclarationSyntax>().SingleOrDefault(i => i.Identifier.ValueText == "Interface");
            Assert.NotNull(nestedInterface);
            Assert.DoesNotContain(
                nestedInterface!.AttributeLists.SelectMany(al => al.Attributes),
                a => a.Name.ToString() is "CLSCompliant" or "System.CLSCompliant");
        }

        // End-to-end: the internal-projection consumer build is free of the issue-1703 diagnostics regardless of its
        // assembly-level CLS posture.
        // - With [assembly: CLSCompliant(true)]: CS3016 (array attr args) is at risk; suppressed at the thunk site.
        // - Without it: nothing CLS-related fires (no attribute, and CS3016 only fires under assembly CLS-compliance).
        string assemblyAttribute = assemblyClsCompliant ? "[assembly: System.CLSCompliant(true)]" : string.Empty;
        this.compilation = this.AddCode($$"""
            {{assemblyAttribute}}

            internal static class ClsMatrixConsumer
            {
                public static void Touch()
                {
                    _ = typeof(Windows.Win32.System.Com.ITypeInfo);
                    _ = typeof(Windows.Win32.System.Com.ITypeLib);
                    _ = typeof(Windows.Win32.System.Ole.IRecordInfo);
                }
            }
            """);
        Assert.DoesNotContain(
            this.compilation.GetDiagnostics(TestContext.Current.CancellationToken),
            d => d.Id is "CS3016" or "CS3019" or "CS3021");
    }

    /// <summary>
    /// Coverage for <see href="https://github.com/microsoft/CsWin32/issues/1703">issue 1703</see> when the generator emits
    /// <em>public</em> types (<see cref="GeneratorOptions.Public"/> = <see langword="true"/>): the CS3016 suppression is
    /// <em>not</em> baked into the generated file. A public projection is part of the consumer's CLS surface, which they own;
    /// CsWin32 must not unilaterally silence a CLS diagnostic about it (and public COM interop is inherently non-CLS-compliant
    /// anyway). The internal projection — the default and the #1703 scenario — does carry the suppression, asserted here as a
    /// contrast so a regression in either direction is caught.
    /// </summary>
    [Fact]
    public void COMStructWrappers_PublicProjection_OmitsClsSuppression_Issue1703()
    {
        this.compilation = this.starterCompilations["net10.0"];
        this.parseOptions = this.parseOptions.WithLanguageVersion(GetLanguageVersionForTfm("net10.0") ?? LanguageVersion.Latest);

        // Internal (default) projection: the generated file header suppresses CS3016.
        var internalGenerator = this.CreateGenerator(DefaultTestGeneratorOptions with { AllowMarshaling = false });
        Assert.True(internalGenerator.TryGenerate("ITypeInfo", CancellationToken.None));
        Assert.True(GeneratedFilesDisableWarning(internalGenerator, "CS3016"));

        // Public projection: the generated file header does NOT suppress CS3016 — the consumer owns their public CLS surface.
        var publicGenerator = this.CreateGenerator(DefaultTestGeneratorOptions with { AllowMarshaling = false, Public = true });
        Assert.True(publicGenerator.TryGenerate("ITypeInfo", CancellationToken.None));
        Assert.False(GeneratedFilesDisableWarning(publicGenerator, "CS3016"));

        // Neither projection emits a [CLSCompliant] attribute on the struct.
        this.CollectGeneratedCode(publicGenerator);
        var type = Assert.IsType<StructDeclarationSyntax>(this.FindGeneratedType("ITypeInfo").Single());
        Assert.DoesNotContain(
            type.AttributeLists.SelectMany(al => al.Attributes),
            a => a.Name.ToString() is "CLSCompliant" or "System.CLSCompliant");

        bool GeneratedFilesDisableWarning(IGenerator generator, string warningId) =>
            generator.GetCompilationUnits(TestContext.Current.CancellationToken)
                .Any(unit => unit.Value.GetText(Encoding.UTF8).ToString() is string text
                    && text.Contains("#pragma warning disable", StringComparison.Ordinal)
                    && System.Text.RegularExpressions.Regex.IsMatch(text, $@"#pragma warning disable[^\r\n]*\b{warningId}\b"));
    }

    [Theory, PairwiseData]
    public void IVTableRespectsConfiguredVisibility(bool publicVisibility)
    {
        this.compilation = this.starterCompilations["net10.0"];
        this.parseOptions = this.parseOptions.WithLanguageVersion(GetLanguageVersionForTfm("net10.0") ?? LanguageVersion.Latest);
        this.generator = this.CreateGenerator(DefaultTestGeneratorOptions with { AllowMarshaling = false, Public = publicVisibility });

        Assert.True(this.generator.TryGenerate("ITypeInfo", CancellationToken.None));
        this.CollectGeneratedCode(this.generator);

        BaseTypeDeclarationSyntax[] ivtableInterfaces = this.FindGeneratedType("IVTable").ToArray();
        Assert.Equal(2, ivtableInterfaces.Length);
        SyntaxKind expectedVisibility = publicVisibility ? SyntaxKind.PublicKeyword : SyntaxKind.InternalKeyword;
        Assert.All(ivtableInterfaces, declaration => Assert.Contains(declaration.Modifiers, modifier => modifier.IsKind(expectedVisibility)));
        this.AssertNoDiagnostics();
    }

    [Theory, PairwiseData]
    public void IVTableHonorsExistingTypeVisibility(bool existingTypeIsVisible)
    {
        this.compilation = this.starterCompilations["net10.0"];
        this.parseOptions = this.parseOptions.WithLanguageVersion(GetLanguageVersionForTfm("net10.0") ?? LanguageVersion.Latest);
        string visibility = existingTypeIsVisible ? "public" : "internal";
        CSharpCompilation referencedProject = this.AddCode(
            $$"""
                namespace Windows.Win32
                {
                    {{visibility}} unsafe interface IVTable
                    {
                    }

                    {{visibility}} unsafe interface IVTable<TComInterface, TVTable> : IVTable
                        where TComInterface : unmanaged, IVTable<TComInterface, TVTable>
                        where TVTable : unmanaged
                    {
                        static abstract void PopulateVTable(TVTable* vtable);
                    }
                }
                """,
            compilation: this.compilation.WithAssemblyName("IVTableReference"));
        this.AssertNoDiagnostics(referencedProject, acceptable: diagnostic => diagnostic.Id == "CS1591");

        this.compilation = this.compilation.AddReferences(referencedProject.ToMetadataReference());
        this.generator = this.CreateGenerator(DefaultTestGeneratorOptions with { AllowMarshaling = false, Public = true });
        Assert.True(this.generator.TryGenerate("ITypeInfo", CancellationToken.None));
        this.CollectGeneratedCode(this.generator);

        Assert.Equal(existingTypeIsVisible ? 0 : 2, this.FindGeneratedType("IVTable").Count());
        this.AssertNoDiagnostics();
    }

    /// <summary>
    /// Regression for the dotnet/winforms#14639 scenario behind <see href="https://github.com/microsoft/CsWin32/issues/1703">issue 1703</see>:
    /// a consumer adds a friendly-helper <c>partial</c> to a generated CCW-bearing COM struct (extremely common) and the
    /// consuming assembly does <em>not</em> declare <c>[assembly: CLSCompliant]</c>. The earlier
    /// <c>[CLSCompliant(false)]</c> approach broke this: that type-level attribute induces <c>CS3021</c>, which Roslyn
    /// reports against the <em>type symbol</em> at the consumer's partial — a file the generated header pragma cannot
    /// reach. Suppressing <c>CS3016</c> at the thunk site instead (and emitting no attribute) keeps this clean.
    /// </summary>
    [Theory]
    [CombinatorialData]
    public void COMStructWrappers_FriendlyHelperPartial_NoAssemblyClsAttribute_Issue1703(
        [CombinatorialValues("net472", "net10.0")] string tfm)
    {
        this.compilation = this.starterCompilations[tfm];
        if (GetLanguageVersionForTfm(tfm) is LanguageVersion languageVersion)
        {
            this.parseOptions = this.parseOptions.WithLanguageVersion(languageVersion);
        }

        this.generator = this.CreateGenerator(DefaultTestGeneratorOptions with { AllowMarshaling = false });
        Assert.True(this.generator.TryGenerate("ITypeInfo", CancellationToken.None));
        this.CollectGeneratedCode(this.generator);

        // A consumer-authored partial of the generated struct, with no [assembly: CLSCompliant] anywhere.
        this.compilation = this.AddCode("""
            namespace Windows.Win32.System.Com
            {
                internal unsafe partial struct ITypeInfo
                {
                    internal int FriendlyHelper() => 42;
                }
            }
            """);
        this.AssertNoDiagnostics(this.compilation, logAllGeneratedCode: false);
    }

    /// <summary>
    /// Companion to <see cref="COMStructWrappers_FriendlyHelperPartial_NoAssemblyClsAttribute_Issue1703"/> for the
    /// CLS-compliant consumer: a friendly-helper <c>partial</c> on a generated CCW-bearing COM struct under
    /// <c>[assembly: CLSCompliant(true)]</c> must also stay clean. The earlier attribute approach induced <c>CS3019</c>
    /// on the consumer's partial here; suppressing <c>CS3016</c> at the thunk site (no attribute) avoids it.
    /// </summary>
    [Fact]
    public void COMStructWrappers_FriendlyHelperPartial_WithAssemblyClsAttribute_Issue1703()
    {
        this.compilation = this.starterCompilations["net10.0"];
        this.parseOptions = this.parseOptions.WithLanguageVersion(GetLanguageVersionForTfm("net10.0") ?? LanguageVersion.Latest);
        this.generator = this.CreateGenerator(DefaultTestGeneratorOptions with { AllowMarshaling = false });
        Assert.True(this.generator.TryGenerate("ITypeInfo", CancellationToken.None));
        this.CollectGeneratedCode(this.generator);

        this.compilation = this.AddCode("""
            [assembly: System.CLSCompliant(true)]

            namespace Windows.Win32.System.Com
            {
                internal unsafe partial struct ITypeInfo
                {
                    internal int FriendlyHelper() => 42;
                }
            }
            """);
        this.AssertNoDiagnostics(this.compilation, logAllGeneratedCode: false);
    }

    /// <summary>
    /// Proves the <c>CS3016</c> suppression for <see href="https://github.com/microsoft/CsWin32/issues/1703">issue 1703</see>
    /// is load-bearing: <c>CS3016</c> is genuinely enabled by the compiler and would fire on the CCW thunks if the
    /// generated file's header pragma were absent. This guards against the matrix tests passing vacuously because CLS
    /// checking was somehow disabled in the harness.
    /// </summary>
    [Fact]
    public void COMStructWrappers_ClsPragmaSuppressionsAreLoadBearing_Issue1703()
    {
        this.compilation = this.starterCompilations["net10.0"];
        this.parseOptions = this.parseOptions.WithLanguageVersion(GetLanguageVersionForTfm("net10.0") ?? LanguageVersion.Latest);
        this.generator = this.CreateGenerator(DefaultTestGeneratorOptions with { AllowMarshaling = false });
        Assert.True(this.generator.TryGenerate("ITypeInfo", CancellationToken.None));

        // Re-parse the generated code with the file-level "#pragma warning disable" directives removed.
        SyntaxTree[] unsuppressedTrees = this.generator.GetCompilationUnits(CancellationToken.None)
            .Select(unit => CSharpSyntaxTree.ParseText(
                StripWarningDisablePragmas(unit.Value.GetText(Encoding.UTF8).ToString()),
                this.parseOptions,
                path: unit.Key))
            .ToArray();

        // With the pragma removed and the assembly marked CLS-compliant, the CCW thunks' array-valued
        // [UnmanagedCallersOnly(CallConvs = new[]{...})] attribute surfaces CS3016.
        CSharpCompilation unsuppressed = this.compilation
            .AddSyntaxTrees(unsuppressedTrees)
            .AddSyntaxTrees(CSharpSyntaxTree.ParseText("[assembly: System.CLSCompliant(true)]", this.parseOptions, path: "AssemblyInfo.cs", cancellationToken: TestContext.Current.CancellationToken));
        Assert.Contains(unsuppressed.GetDiagnostics(TestContext.Current.CancellationToken), d => d.Id == "CS3016");

        // And because the generator emits no [CLSCompliant] attribute, the unsuppressed code shows neither CS3019 nor CS3021.
        Assert.DoesNotContain(unsuppressed.GetDiagnostics(TestContext.Current.CancellationToken), d => d.Id is "CS3019" or "CS3021");

        // Sanity: as actually generated (pragma intact), a CLS-compliant consumer sees none of CS3016/3019/3021.
        this.CollectGeneratedCode(this.generator);
        this.compilation = this.AddCode("[assembly: System.CLSCompliant(true)]");
        Assert.DoesNotContain(this.compilation.GetDiagnostics(TestContext.Current.CancellationToken), d => d.Id is "CS3016" or "CS3019" or "CS3021");
    }

    private static string StripWarningDisablePragmas(string code) =>
        string.Join("\n", code.Split('\n').Where(line => !line.TrimStart().StartsWith("#pragma warning disable", StringComparison.Ordinal)));

    private static bool IsClassConstrainedGeneric(MethodDeclarationSyntax method) =>
        method.ConstraintClauses.Any(cc => cc.Constraints.Any(c => c is ClassOrStructConstraintSyntax { ClassOrStructKeyword.RawKind: (int)SyntaxKind.ClassKeyword }));

    private static string? GetDocumentationComment(MemberDeclarationSyntax member) =>
        member.GetLeadingTrivia()
            .Select(t => t.GetStructure())
            .OfType<DocumentationCommentTriviaSyntax>()
            .SingleOrDefault()
            ?.ToFullString();

    private static void AssertMarshallerType(ParameterSyntax parameter, string expectedTypeName)
    {
        AttributeSyntax marshalUsing = Assert.Single(FindAttribute(parameter.AttributeLists, "global::System.Runtime.InteropServices.Marshalling.MarshalUsing"));
        Assert.True(IsMarshallerAttribute(marshalUsing, expectedTypeName));
    }

    private static bool IsMarshallerAttribute(AttributeSyntax attribute, string expectedTypeName) =>
        attribute.Name.GetLastToken().ValueText is "MarshalUsing" or "MarshalUsingAttribute"
        && attribute.ArgumentList?.Arguments is [AttributeArgumentSyntax { Expression: TypeOfExpressionSyntax typeOf }]
        && typeOf.Type.GetLastToken().ValueText == expectedTypeName;

    /// <summary>
    /// Generates an API with marshaling and C#/WinRT references enabled.
    /// </summary>
    /// <param name="apiName">The API to generate.</param>
    /// <param name="optionsModifier">An optional transformation of the generator options.</param>
    /// <param name="withCsWinRT"><see langword="false"/> to drop the C#/WinRT references from the compilation.</param>
    /// <param name="useComSourceGenerators"><see langword="true"/> to generate source-generated COM declarations.</param>
    private void GenerateMarshaledComApi(
        string apiName,
        Func<GeneratorOptions, GeneratorOptions>? optionsModifier = null,
        bool withCsWinRT = true,
        bool useComSourceGenerators = true)
    {
        this.compilation = this.starterCompilations["net10.0"];
        if (!withCsWinRT)
        {
            this.compilation = this.compilation.RemoveReferences(
                [.. this.compilation.References.Where(r => r is PortableExecutableReference { FilePath: string path }
                    && Path.GetFileName(path) is "WinRT.Runtime.dll" or "Microsoft.Windows.SDK.NET.dll")]);
        }

        this.parseOptions = this.parseOptions.WithLanguageVersion(GetLanguageVersionForTfm("net10.0") ?? LanguageVersion.Latest);
        GeneratorOptions options = DefaultTestGeneratorOptions with
        {
            AllowMarshaling = true,
            ComInterop = new GeneratorOptions.ComInteropOptions { UseComSourceGenerators = useComSourceGenerators },
        };
        this.generator = this.CreateGenerator(optionsModifier?.Invoke(options) ?? options);
        Assert.True(this.generator.TryGenerate(apiName, CancellationToken.None));
        this.CollectGeneratedCode(this.generator);

        // CS8795: [LibraryImport] and [GeneratedComInterface] partials are implemented by build-task mode, which this harness does not run.
        this.AssertNoDiagnostics(
            this.compilation,
            logAllGeneratedCode: false,
            acceptable: d => useComSourceGenerators && d.Id is "CS8795" or "CS1574");
    }

    /// <summary>
    /// Finds a generic COM output pointer friendly overload.
    /// </summary>
    /// <param name="methodName">The friendly overload name.</param>
    /// <param name="declaringTypeHint">A substring of the receiver type (for extension methods) or the host class name.</param>
    /// <returns>The generic friendly overload.</returns>
    private MethodDeclarationSyntax FindComOutPtrOverload(string methodName, string declaringTypeHint)
    {
        List<MethodDeclarationSyntax> overloads = [.. this.FindGeneratedMethod(methodName)
            .Where(m => m.TypeParameterList?.Parameters.Count == 1
                && (m.ParameterList.Parameters.FirstOrDefault()?.Type?.ToString().Contains(declaringTypeHint, StringComparison.Ordinal) is true
                    || (m.Parent as ClassDeclarationSyntax)?.Identifier.ValueText == declaringTypeHint))];

        return Assert.Single(overloads);
    }
}
