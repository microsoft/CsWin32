// Copyright (c) Microsoft Corporation. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Microsoft.CodeAnalysis.Diagnostics;
using static Microsoft.CodeAnalysis.CSharp.SyntaxFactory;

namespace Microsoft.Windows.CsWin32.Tests;

/// <summary>
/// Tests user-visible ownership projections, lease behavior, and lifetime diagnostics.
/// </summary>
public class SafeHandleLeaseTests : GeneratorTestBase
{
    /// <summary>
    /// Initializes a new instance of the <see cref="SafeHandleLeaseTests"/> class.
    /// </summary>
    /// <param name="logger">The test output.</param>
    public SafeHandleLeaseTests(ITestOutputHelper logger)
        : base(logger)
    {
    }

    /// <summary>
    /// Verifies native value types and caller compatibility when several resource types share a cleanup function.
    /// </summary>
    /// <param name="attribute">The contextual cleanup attribute.</param>
    /// <param name="allowMarshaling">Whether runtime marshaling is enabled.</param>
    [Theory, CombinatorialData]
    public void ContextualOwnersPreserveTheirNativeTypes(
        [CombinatorialValues("RAIIFree", "FreeWith")] string attribute, bool allowMarshaling)
    {
        this.GenerateFixture(attribute, allowMarshaling, "CreateResource", "CreateOtherResource", "CreatePointer", "AcquirePointer", "AcquireResource", "ConsumeResource", "ConsumePointer");
        this.compilation = this.AddCode("""
            using Windows.Win32;
            using Windows.Win32.Test;
            static unsafe class Usage
            {
                static void Use(FreeSharedRESOURCE_ASafeHandle a, FreeSharedRESOURCE_BSafeHandle b, FreeSharedSafeHandle pointer)
                {
                    using var leaseA = a.Lease();
                    using var leaseB = b.Lease();
                    using var leasePointer = pointer.Lease();
                    RESOURCE_A valueA = leaseA.Value;
                    RESOURCE_B valueB = leaseB.Value;
                    void* valuePointer = leasePointer.Value;
                    FreeSharedSafeHandle compatibleWithExistingOwner = a;
                    PInvoke.ConsumeResource(leaseA.Value);
                    PInvoke.ConsumePointer(leasePointer.Value);
                    PInvoke.AcquirePointer(out FreeSharedSafeHandle ownedPointer);
                    PInvoke.AcquireResource(out FreeSharedRESOURCE_ASafeHandle ownedA);
                }
            }
            """);
        this.AssertNoDiagnostics(logAllGeneratedCode: false);
        Assert.DoesNotContain(this.FindGeneratedMethod("ConsumeResource"), method => method.ParameterList.Parameters[0].Type?.ToString() == "SafeHandle");
        Assert.DoesNotContain(this.FindGeneratedMethod("ConsumePointer"), method => method.ParameterList.Parameters.Any(parameter => parameter.Type?.ToString() == "SafeHandle"));
        foreach (string name in new[] { "FreeSharedSafeHandle", "FreeSharedRESOURCE_ASafeHandle", "FreeSharedRESOURCE_BSafeHandle" })
        {
            INamedTypeSymbol? owner = this.compilation.GetTypeByMetadataName("Windows.Win32." + name);
            Assert.NotNull(owner);
            IPropertySymbol ownerValue = Assert.IsAssignableFrom<IPropertySymbol>(Assert.Single(owner.GetMembers("DangerousValue")));
            INamedTypeSymbol lease = Assert.Single(owner.GetTypeMembers("LeaseScope"));
            IPropertySymbol leaseValue = Assert.IsAssignableFrom<IPropertySymbol>(Assert.Single(lease.GetMembers("Value")));
            Assert.True(SymbolEqualityComparer.Default.Equals(ownerValue.Type, leaseValue.Type));
            Assert.Empty(owner.GetMembers("Value"));
            Assert.Empty(lease.GetMembers("DangerousValue"));
        }
    }

    /// <summary>
    /// Verifies producer-only GDI ownership across an explicit native handle conversion without owning borrowed regions.
    /// </summary>
    /// <param name="allowMarshaling">Whether runtime marshaling is enabled.</param>
    [Theory, CombinatorialData]
    public void ProducerOnlyGdiOwnerPreservesRegionType(bool allowMarshaling)
    {
        this.GenerateFixture("Gdi", allowMarshaling, "CreateRectRgn", "CreateBorrowedRegion");
        this.compilation = this.AddCode("""
            using Windows.Win32;
            using Windows.Win32.Test.Gdi;
            static class Usage
            {
                static void Use()
                {
                    using DeleteObjectHRGNSafeHandle owner = PInvoke.CreateRectRgn_SafeHandle();
                    using var lease = owner.Lease();
                    HRGN region = lease.Value;
                    HGDIOBJ compatible = region;
                    HRGN borrowed = PInvoke.CreateBorrowedRegion();
                }
            }
            """);
        this.AssertNoDiagnostics(logAllGeneratedCode: false);

        INamedTypeSymbol? regionType = this.compilation.GetTypeByMetadataName("Windows.Win32.Test.Gdi.HRGN");
        INamedTypeSymbol? objectType = this.compilation.GetTypeByMetadataName("Windows.Win32.Test.Gdi.HGDIOBJ");
        INamedTypeSymbol? owner = this.compilation.GetTypeByMetadataName("Windows.Win32.DeleteObjectHRGNSafeHandle");
        Assert.NotNull(regionType);
        Assert.NotNull(objectType);
        Assert.NotNull(owner);
        Assert.False(SymbolEqualityComparer.Default.Equals(regionType, objectType));
        IPropertySymbol dangerousValue = Assert.IsAssignableFrom<IPropertySymbol>(Assert.Single(owner.GetMembers("DangerousValue")));
        INamedTypeSymbol lease = Assert.Single(owner.GetTypeMembers("LeaseScope"));
        IPropertySymbol leaseValue = Assert.IsAssignableFrom<IPropertySymbol>(Assert.Single(lease.GetMembers("Value")));
        Assert.True(SymbolEqualityComparer.Default.Equals(regionType, dangerousValue.Type));
        Assert.True(SymbolEqualityComparer.Default.Equals(regionType, leaseValue.Type));

        MethodDeclarationSyntax producer = Assert.Single(this.FindGeneratedMethod("CreateRectRgn_SafeHandle"));
        IMethodSymbol producerSymbol = Assert.IsAssignableFrom<IMethodSymbol>(this.compilation.GetSemanticModel(producer.SyntaxTree).GetDeclaredSymbol(producer, TestContext.Current.CancellationToken));
        Assert.True(SymbolEqualityComparer.Default.Equals(owner, producerSymbol.ReturnType));
        MethodDeclarationSyntax borrowed = Assert.Single(this.FindGeneratedMethod("CreateBorrowedRegion"));
        IMethodSymbol borrowedSymbol = Assert.IsAssignableFrom<IMethodSymbol>(this.compilation.GetSemanticModel(borrowed.SyntaxTree).GetDeclaredSymbol(borrowed, TestContext.Current.CancellationToken));
        Assert.True(SymbolEqualityComparer.Default.Equals(regionType, borrowedSymbol.ReturnType));
        Assert.Empty(this.FindGeneratedMethod("CreateBorrowedRegion_SafeHandle"));

        TypeDeclarationSyntax cleanupOwner = Assert.IsAssignableFrom<TypeDeclarationSyntax>(Assert.Single(this.FindGeneratedType("DeleteObjectSafeHandle")));
        Assert.True(SymbolEqualityComparer.Default.Equals(owner.BaseType, this.compilation.GetSemanticModel(cleanupOwner.SyntaxTree).GetDeclaredSymbol(cleanupOwner, TestContext.Current.CancellationToken)));
        MethodDeclarationSyntax releaseHandle = Assert.Single(cleanupOwner.Members.OfType<MethodDeclarationSyntax>(), method => method.Identifier.ValueText == "ReleaseHandle");
        InvocationExpressionSyntax release = Assert.IsType<InvocationExpressionSyntax>(releaseHandle.ExpressionBody?.Expression);
        SemanticModel model = this.compilation.GetSemanticModel(release.SyntaxTree);
        IMethodSymbol cleanup = Assert.IsAssignableFrom<IMethodSymbol>(model.GetSymbolInfo(release, TestContext.Current.CancellationToken).Symbol);
        Assert.Equal("DeleteObject", cleanup.Name);
        Assert.Equal("BOOL", cleanup.ReturnType.Name);
        Assert.True(SymbolEqualityComparer.Default.Equals(objectType, Assert.Single(cleanup.Parameters).Type));
        Assert.True(SymbolEqualityComparer.Default.Equals(objectType, model.GetTypeInfo(Assert.Single(release.ArgumentList.Arguments).Expression, TestContext.Current.CancellationToken).Type));
    }

    /// <summary>
    /// Verifies that a pointer-sized region without the native conversion cannot share the GDI owner.
    /// </summary>
    /// <param name="allowMarshaling">Whether runtime marshaling is enabled.</param>
    [Theory, CombinatorialData]
    public void ProducerOnlyGdiOwnershipRequiresConversion(bool allowMarshaling)
    {
        this.GenerateFixture("Gdi", allowMarshaling, "CreateRectRgn", "CreateIncompatibleRegion");
        Assert.Single(this.FindGeneratedMethod("CreateRectRgn_SafeHandle"));
        MethodDeclarationSyntax incompatible = Assert.Single(this.FindGeneratedMethod("CreateIncompatibleRegion"));
        Assert.Equal("INCOMPATIBLE_HRGN", Assert.IsType<QualifiedNameSyntax>(incompatible.ReturnType).Right.Identifier.ValueText);
        Assert.Empty(this.FindGeneratedMethod("CreateIncompatibleRegion_SafeHandle"));
        Assert.Empty(this.FindGeneratedType("DeleteObjectINCOMPATIBLE_HRGNSafeHandle"));
    }

    /// <summary>
    /// Verifies that only the Win32 HANDLE gains SafeHandle inputs without type-level ownership annotations.
    /// </summary>
    /// <param name="allowMarshaling">Whether runtime marshaling is enabled.</param>
    /// <param name="useSafeHandles">Whether SafeHandle projection is enabled.</param>
    [Theory, CombinatorialData]
    public void HandleInputsWithoutTypeLevelOwnership(bool allowMarshaling, bool useSafeHandles)
    {
        this.GenerateFixture("RAIIFree", allowMarshaling, ["ConsumeHandle", "ConsumeOtherHandle", "ConsumeResource", "ConsumePointer"], useSafeHandles: useSafeHandles);
        this.compilation = this.AddCode($$"""
            using System.Runtime.InteropServices;
            using Windows.Win32;
            using Windows.Win32.Foundation;
            using Windows.Win32.Test;
            static unsafe class Usage
            {
                static void Use(SafeHandle owner, HANDLE handle, Windows.Win32.Other.HANDLE other, RESOURCE_A resource, void* pointer)
                {
                    PInvoke.ConsumeHandle({{(useSafeHandles ? "owner" : "handle")}});
                    PInvoke.ConsumeOtherHandle(other);
                    PInvoke.ConsumeResource(resource);
                    PInvoke.ConsumePointer(pointer);
                }
            }
            """);
        this.AssertNoDiagnostics(logAllGeneratedCode: false);
        Assert.Equal(useSafeHandles, this.FindGeneratedMethod("ConsumeHandle").Any(method => method.ParameterList.Parameters[0].Type?.ToString() == "SafeHandle"));
        foreach (string name in new[] { "ConsumeOtherHandle", "ConsumeResource", "ConsumePointer" })
        {
            Assert.DoesNotContain(this.FindGeneratedMethod(name), method => method.ParameterList.Parameters[0].Type?.ToString() == "SafeHandle");
        }
    }

    /// <summary>
    /// Verifies that framework value types do not require native metadata definitions for input inference.
    /// </summary>
    [Fact]
    public void FrameworkTypesRemainNativeInputs()
    {
        this.GenerateFixture("RAIIFree", true, "ConsumeGuid");
        this.compilation = this.AddCode("""
            using Windows.Win32;
            static class Usage
            {
                static void Use(System.Guid value) => PInvoke.ConsumeGuid(value);
            }
            """);
        this.AssertNoDiagnostics(logAllGeneratedCode: false);
        Assert.DoesNotContain(this.FindGeneratedMethod("ConsumeGuid"), method => method.ParameterList.Parameters[0].Type?.ToString() == "SafeHandle");
    }

    /// <summary>
    /// Verifies the existing allocated-string annotation with a real native string consumer.
    /// </summary>
    [Fact]
    public async Task KnownFolderPathHasTypedOwnerAndLease()
    {
        this.generator = this.CreateGenerator();
        Assert.True(this.generator.TryGenerate("SHGetKnownFolderPath", CancellationToken.None));
        Assert.True(this.generator.TryGenerate("PathFileExists", CancellationToken.None));
        this.CollectGeneratedCode(this.generator);
        this.compilation = this.AddCode("""
            using Windows.Win32;
            using Windows.Win32.Foundation;
            static class Usage
            {
                static bool Exists(CoTaskMemFreePWSTRSafeHandle path)
                {
                    using var lease = path.Lease();
                    return PInvoke.PathFileExists(lease.Value);
                }
                static void Get(System.Guid folder)
                {
                    PInvoke.SHGetKnownFolderPath(folder, 0, null, out CoTaskMemFreePWSTRSafeHandle path);
                    using (path)
                    {
                        PInvoke.PathFileExists(path.DangerousValue);
                    }
                }
            }
            """);
        this.AssertNoDiagnostics(logAllGeneratedCode: false);
        Assert.Empty(await this.AnalyzeAsync());
    }

    /// <summary>
    /// Verifies that string formatting and span-based copies consume an owned path within the lifetime scope.
    /// </summary>
    /// <param name="framework">The caller's target framework.</param>
    /// <param name="body">The caller's formatting code.</param>
    /// <param name="expectedDiagnostic">The expected diagnostic, or null for a supported pattern.</param>
    [Theory]
    [InlineData("net472", "using (path) { WriteLine($\"Path: {path.DangerousValue}\"); }", null)]
    [InlineData("net8.0", "using (path) { WriteLine($\"Path: {path.DangerousValue}\"); }", null)]
    [InlineData("net472", "using var lease = path.Lease(); WriteLine($\"Path: {lease.Value,20}\");", null)]
    [InlineData("net8.0", "using var lease = path.Lease(); WriteLine($\"Path: {lease.Value,20}\");", null)]
    [InlineData("net472", "string text; using (path) { text = $\"Path: {path.DangerousValue}\"; } WriteLine(text);", null)]
    [InlineData("net8.0", "string text; using (path) { text = $\"Path: {path.DangerousValue}\"; } WriteLine(text);", null)]
    [InlineData("net472", "using var pPath = path; string filePath = System.IO.Path.Combine(pPath.DangerousValue.AsSpan().ToString(), \".earlystart\");", null)]
    [InlineData("net8.0", "using var pPath = path; string filePath = System.IO.Path.Combine(pPath.DangerousValue.AsSpan().ToString(), \".earlystart\");", null)]
    [InlineData("net472", "using var lease = path.Lease(); string text = lease.Value.AsSpan().ToString();", null)]
    [InlineData("net8.0", "using var lease = path.Lease(); string text = lease.Value.AsSpan().ToString();", null)]
    [InlineData("net472", "using (path) { string text = ((Windows.Win32.Foundation.PCWSTR)path.DangerousValue).AsSpan().ToString(); }", null)]
    [InlineData("net8.0", "using (path) { string text = ((Windows.Win32.Foundation.PCWSTR)path.DangerousValue).AsSpan().ToString(); }", null)]
    [InlineData("net472", "string text; using (path) { text = ((path.DangerousValue).AsSpan()).Slice(1).ToString(); } WriteLine(text);", null)]
    [InlineData("net8.0", "string text; using (path) { text = ((path.DangerousValue).AsSpan()).Slice(1).ToString(); } WriteLine(text);", null)]
    [InlineData("net472", "WriteLine(path.DangerousValue.AsSpan().ToString());", "PInvoke016")]
    [InlineData("net8.0", "WriteLine(path.DangerousValue.AsSpan().ToString());", "PInvoke016")]
    [InlineData("net8.0", "int length; char first; using (var lease = path.Lease()) { length = lease.Value.AsSpan().Length; first = lease.Value.AsSpan()[0]; }", null)]
    [InlineData("net8.0", "string copy; char[] chars; using (var lease = path.Lease()) { copy = new string(lease.Value.AsSpan()); chars = lease.Value.AsSpan().ToArray(); }", null)]
    [InlineData("net472", "using (path) { var span = path.DangerousValue.AsSpan(); WriteLine(span.ToString()); }", null)]
    [InlineData("net8.0", "using var lease = path.Lease(); var span = lease.Value.AsSpan().Slice(1); WriteLine(span.ToString());", null)]
    [InlineData("net472", "System.ReadOnlySpan<char> saved; using (path) { saved = ((Windows.Win32.Foundation.PCWSTR)path.DangerousValue).AsSpan(); }", "PInvoke017")]
    [InlineData("net8.0", "System.Span<char> saved; using (var lease = path.Lease()) { saved = lease.Value.AsSpan().Slice(1); }", "PInvoke017")]
    [InlineData("net472", "WriteLine($\"Path: {path.DangerousValue}\");", "PInvoke016")]
    [InlineData("net8.0", "WriteLine($\"Path: {path.DangerousValue}\");", "PInvoke016")]
    [InlineData("net472", "System.FormattableString text; using (path) { text = $\"Path: {path.DangerousValue}\"; } WriteLine(text.ToString());", "PInvoke017")]
    [InlineData("net8.0", "System.FormattableString text; using (path) { text = $\"Path: {path.DangerousValue}\"; } WriteLine(text.ToString());", "PInvoke017")]
    [InlineData("net472", "System.IFormattable text; using (path) { text = $\"Path: {path.DangerousValue}\"; } WriteLine(text.ToString(null, null));", "PInvoke017")]
    [InlineData("net8.0", "System.IFormattable text; using (path) { text = $\"Path: {path.DangerousValue}\"; } WriteLine(text.ToString(null, null));", "PInvoke017")]
    public async Task KnownFolderPathFormattingDiagnostics(string framework, string body, string? expectedDiagnostic)
    {
        this.compilation = this.starterCompilations[framework];
        this.generator = this.CreateGenerator();
        Assert.True(this.generator.TryGenerate("SHGetKnownFolderPath", CancellationToken.None));
        this.CollectGeneratedCode(this.generator);
        this.compilation = this.AddCode($$"""
            using Windows.Win32;
            static class Usage
            {
                static void Use()
                {
                    PInvoke.SHGetKnownFolderPath(default, 0, null, out var path);
                    {{body}}
                }
                static void WriteLine(string text) { }
            }
            """);
        this.AssertNoDiagnostics(logAllGeneratedCode: false);
        ImmutableArray<Diagnostic> diagnostics = await this.AnalyzeAsync();
        if (expectedDiagnostic is null)
        {
            Assert.Empty(diagnostics);
        }
        else
        {
            Diagnostic diagnostic = Assert.Single(diagnostics);
            Assert.Equal(expectedDiagnostic, diagnostic.Id);
            Assert.Equal(DiagnosticSeverity.Error, diagnostic.Severity);
        }
    }

    /// <summary>
    /// Verifies that a bitmap descriptor may be populated locally but must not outlive its lease.
    /// </summary>
    /// <param name="body">Code in the lease scope.</param>
    /// <param name="expectedDiagnostic">The expected diagnostic, if any.</param>
    [Theory]
    [InlineData("PICTDESC desc = new(); desc.bmp.hbitmap = lease.Value; Consume(desc);", null)]
    [InlineData("PICTDESC desc = new(); desc.bmp.hbitmap = lease.Value; outer.picType = desc.picType;", null)]
    [InlineData("PICTDESC desc = new(); desc.bmp.hbitmap = lease.Value; if (flag) return desc;", "PInvoke017")]
    [InlineData("outer.bmp.hbitmap = lease.Value;", "PInvoke017")]
    [InlineData("PICTDESC desc = new(); desc.bmp.hbitmap = lease.Value; System.Action action = () => Consume(desc);", "PInvoke017")]
    [InlineData("bool same = lease.Value.Equals(default(HBITMAP)); DeleteObject(lease.Value);", null)]
    [InlineData("var bitmap = lease.Value; PInvoke.DeleteObject(bitmap);", "PInvoke018")]
    public async Task BitmapDescriptorDiagnostics(string body, string? expectedDiagnostic)
    {
        this.generator = this.CreateGenerator();
        Assert.True(this.generator.TryGenerate("CreateCompatibleBitmap", CancellationToken.None));
        Assert.True(this.generator.TryGenerate("PICTDESC", CancellationToken.None));
        this.CollectGeneratedCode(this.generator);
        this.compilation = this.AddCode($$"""
            using Windows.Win32;
            using Windows.Win32.Graphics.Gdi;
            using Windows.Win32.System.Ole;
            static class Usage
            {
                static void Consume(PICTDESC desc) { }
                static void DeleteObject(HBITMAP bitmap) { }
                static PICTDESC Use(DeleteObjectHBITMAPSafeHandle bitmapHandle, bool flag)
                {
                    PICTDESC outer = new();
                    using (DeleteObjectHBITMAPSafeHandle.LeaseScope lease = bitmapHandle.Lease())
                    {
                        {{body}}
                    }
                    return outer;
                }
            }
            """);
        this.AssertNoDiagnostics(logAllGeneratedCode: false);
        var diagnostics = await this.AnalyzeAsync();
        Assert.Equal(expectedDiagnostic, diagnostics.SingleOrDefault()?.Id);
    }

    /// <summary>
    /// Verifies that returning a span over an owned path is still a resource escape.
    /// </summary>
    /// <param name="framework">The caller's target framework.</param>
    /// <param name="useLease">Whether the caller acquires a lease.</param>
    [Theory, CombinatorialData]
    public async Task KnownFolderPathSpanReturnDiagnostics(
        [CombinatorialValues("net472", "net8.0")] string framework, bool useLease)
    {
        this.compilation = this.starterCompilations[framework];
        this.generator = this.CreateGenerator();
        Assert.True(this.generator.TryGenerate("SHGetKnownFolderPath", CancellationToken.None));
        this.CollectGeneratedCode(this.generator);
        this.compilation = this.AddCode($$"""
            using Windows.Win32;
            static class Usage
            {
                static System.Span<char> Get()
                {
                    PInvoke.SHGetKnownFolderPath(default, 0, null, out var path);
                    using var local = path;
                    {{(useLease ? "using var lease = local.Lease();" : string.Empty)}}
                    return {{(useLease ? "lease.Value" : "local.DangerousValue")}}.AsSpan().Slice(1);
                }
            }
            """);
        this.AssertNoDiagnostics(logAllGeneratedCode: false);
        Diagnostic diagnostic = Assert.Single(await this.AnalyzeAsync());
        Assert.Equal("PInvoke017", diagnostic.Id);
        Assert.Equal(DiagnosticSeverity.Error, diagnostic.Severity);
    }

    /// <summary>
    /// Verifies that the lifetime contract is enforced with errors by default.
    /// </summary>
    [Fact]
    public void LifetimeDiagnosticsAreErrorsByDefault()
    {
        Assert.All(new SafeHandleAnalyzer().SupportedDiagnostics, descriptor =>
        {
            Assert.True(descriptor.IsEnabledByDefault);
            Assert.Equal(DiagnosticSeverity.Error, descriptor.DefaultSeverity);
        });
    }

    /// <summary>
    /// Verifies that incompatible opaque handle cleanup retains the raw API rather than an unsafe owner.
    /// </summary>
    /// <param name="attribute">The cleanup attribute.</param>
    [Theory]
    [InlineData("RAIIFree")]
    [InlineData("FreeWith")]
    public void IncompatibleCleanupDoesNotProduceOwner(string attribute)
    {
        this.GenerateFixture(attribute, true, "IncorrectCleanup");
        Assert.All(this.FindGeneratedMethod("IncorrectCleanup"), method =>
            Assert.Equal("RESOURCE_A", Assert.IsType<QualifiedNameSyntax>(method.ReturnType).Right.Identifier.ValueText));
        Assert.Empty(this.FindGeneratedMethod("IncorrectCleanup_SafeHandle"));
        Assert.Single(this.FindGeneratedMethod("FreeOtherResource"));
    }

    /// <summary>
    /// Verifies that a cleanup function returning <c>BOOLEAN</c> produces a constructible owner for returned and output resources.
    /// </summary>
    /// <param name="attribute">The contextual cleanup attribute.</param>
    /// <param name="allowMarshaling">Whether runtime marshaling is enabled.</param>
    [Theory, CombinatorialData]
    public void BooleanCleanupProducesOwner(
        [CombinatorialValues("RAIIFree", "FreeWith")] string attribute, bool allowMarshaling)
    {
        this.GenerateFixture(attribute, allowMarshaling, "CreateBooleanResource", "AcquireBooleanResource");
        this.compilation = this.AddCode("""
            using Windows.Win32;
            using Windows.Win32.Foundation;
            using Windows.Win32.Test;
            static class Usage
            {
                static void Use()
                {
                    using FreeBooleanSafeHandle created = PInvoke.CreateBooleanResource_SafeHandle();
                    BOOLEAN acquiredResult = PInvoke.AcquireBooleanResource(out FreeBooleanSafeHandle acquired);
                    using (acquired)
                    {
                        using var lease = acquired.Lease();
                        RESOURCE_A value = lease.Value;
                    }
                }
            }
            """);
        this.AssertNoDiagnostics(logAllGeneratedCode: false);
        INamedTypeSymbol? owner = this.compilation.GetTypeByMetadataName("Windows.Win32.FreeBooleanSafeHandle");
        Assert.NotNull(owner);
        Assert.False(owner.IsAbstract);
        TypeDeclarationSyntax ownerDeclaration = Assert.IsAssignableFrom<TypeDeclarationSyntax>(Assert.Single(this.FindGeneratedType("FreeBooleanSafeHandle")));
        MethodDeclarationSyntax releaseHandle = Assert.Single(ownerDeclaration.Members.OfType<MethodDeclarationSyntax>(), method => method.Identifier.ValueText == "ReleaseHandle");
        InvocationExpressionSyntax release = Assert.IsType<InvocationExpressionSyntax>(releaseHandle.ExpressionBody?.Expression);
        Assert.Equal("FreeBoolean", Assert.IsType<MemberAccessExpressionSyntax>(release.Expression).Name.Identifier.ValueText);
    }

    /// <summary>
    /// Verifies that annotated cleanup functions remain callable when ownership projection is unavailable.
    /// </summary>
    /// <param name="attribute">The contextual cleanup attribute.</param>
    /// <param name="allowMarshaling">Whether runtime marshaling is enabled.</param>
    /// <param name="useSafeHandles">Whether SafeHandle projection is enabled.</param>
    [Theory, CombinatorialData]
    public void CleanupDependenciesDoNotRequireSafeHandleProjection(
        [CombinatorialValues("RAIIFree", "FreeWith")] string attribute, bool allowMarshaling, bool useSafeHandles)
    {
        this.GenerateFixture(attribute, allowMarshaling, ["CreateWithContext", "IncorrectCleanup", "AcquirePointer"], useSafeHandles);
        this.compilation = this.AddCode("""
            using Windows.Win32;
            using Windows.Win32.Test;
            static unsafe class Usage
            {
                static void Release(RESOURCE_A resource, RESOURCE_B other, void* pointer, int context)
                {
                    PInvoke.FreeContext(resource, context);
                    PInvoke.FreeOtherResource(other);
                    PInvoke.FreeShared(pointer);
                }
            }
            """);
        this.AssertNoDiagnostics(logAllGeneratedCode: false);
    }

    /// <summary>
    /// Verifies that COM output annotations expose their native cleanup without SafeHandle projection.
    /// </summary>
    /// <param name="allowMarshaling">Whether runtime marshaling is enabled.</param>
    [Theory, CombinatorialData]
    public void ComCleanupDependenciesDoNotRequireSafeHandleProjection(bool allowMarshaling)
    {
        this.generator = this.CreateGenerator(DefaultTestGeneratorOptions with { AllowMarshaling = allowMarshaling, UseSafeHandles = false });
        this.GenerateApi("IBackgroundCopyJob");
        Assert.True(this.IsMethodGenerated("CoTaskMemFree"));
    }

    /// <summary>
    /// Verifies that the real incompatible recording-DC annotations leave the raw methods available.
    /// </summary>
    /// <param name="api">The recording DC factory.</param>
    [Theory]
    [InlineData("CreateMetaFile")]
    [InlineData("CreateEnhMetaFile")]
    public void MetafileRecordingContextsDoNotGetDeletionOwners(string api)
    {
        this.GenerateApi(api);
        Assert.All(this.FindGeneratedMethod(api), method =>
            Assert.Equal("HDC", Assert.IsType<QualifiedNameSyntax>(method.ReturnType).Right.Identifier.ValueText));
        Assert.Empty(this.FindGeneratedMethod(api + "_SafeHandle"));
    }

    /// <summary>
    /// Verifies helpers with caller-supplied cleanup context without changing the factory to an abstract return type.
    /// </summary>
    [Fact]
    public async Task MultiParameterCleanupSupportsDerivedOwner()
    {
        this.GenerateFixture("RAIIFree", true, "CreateWithContext");
        this.compilation = this.AddCode("""
            using Windows.Win32;
            sealed class Owner : FreeContextSafeHandle
            {
                private readonly int context;
                internal Owner(System.IntPtr value, int context) : base(value) { this.context = context; }
                protected override bool ReleaseHandle() => PInvoke.FreeContext(this.DangerousValue, this.context);
            }
            """);
        this.AssertNoDiagnostics(logAllGeneratedCode: false);
        Assert.Empty(await this.AnalyzeAsync());
        Assert.All(this.FindGeneratedMethod("CreateWithContext"), method =>
            Assert.Equal("RESOURCE_A", Assert.IsType<QualifiedNameSyntax>(method.ReturnType).Right.Identifier.ValueText));
    }

    /// <summary>
    /// Verifies that a timer cleanup helper can be requested independently of a contextual factory annotation.
    /// </summary>
    [Fact]
    public void TimerQueueCleanupHelperCanBeRequested()
    {
        this.GenerateApi("DeleteTimerQueueTimerSafeHandle");
        var type = this.compilation.GetTypeByMetadataName("Windows.Win32.DeleteTimerQueueTimerSafeHandle");
        Assert.NotNull(type);
        Assert.True(type.IsAbstract);
        Assert.Equal("HANDLE", Assert.IsAssignableFrom<IPropertySymbol>(Assert.Single(type.GetMembers("DangerousValue"))).Type.Name);
    }

    /// <summary>
    /// Verifies that disabling SafeHandles still exposes ordinary native outputs.
    /// </summary>
    [Fact]
    public void SafeHandlesCanStillBeDisabled()
    {
        this.GenerateFixture("FreeWith", true, ["CreateResource", "AcquirePointer"], useSafeHandles: false);
        Assert.Empty(this.FindGeneratedType("FreeSharedSafeHandle"));
        Assert.All(this.FindGeneratedMethod("CreateResource"), method =>
            Assert.Equal("RESOURCE_A", Assert.IsType<QualifiedNameSyntax>(method.ReturnType).Right.Identifier.ValueText));
    }

    /// <summary>
    /// Verifies that same-named native types retain distinct ownership projections.
    /// </summary>
    [Fact]
    public void NativeNamespacesKeepOwnersDistinct()
    {
        this.GenerateFixture("RAIIFree", true, "CreateDuplicate", "CreateOtherDuplicate");
        this.compilation = this.AddCode("""
            using Windows.Win32;
            static class Usage
            {
                static void Use()
                {
                    using var a = PInvoke.CreateDuplicate_SafeHandle();
                    using var b = PInvoke.CreateOtherDuplicate_SafeHandle();
                    Windows.Win32.Test.DUPLICATE_RESOURCE valueA = a.DangerousValue;
                    Windows.Win32.Other.DUPLICATE_RESOURCE valueB = b.DangerousValue;
                }
            }
            """);
        this.AssertNoDiagnostics(logAllGeneratedCode: false);
    }

    /// <summary>
    /// Verifies that a predeclared canonical owner need not support inheritance or the new typed helpers.
    /// </summary>
    [Fact]
    public void ExistingSealedOwnerRemainsUsable()
    {
        this.compilation = this.starterCompilations["net8.0"];
        this.compilation = this.AddCode("""
            namespace Windows.Win32
            {
                sealed class FreeSharedSafeHandle : global::System.Runtime.InteropServices.SafeHandle
                {
                    public FreeSharedSafeHandle() : base(global::System.IntPtr.Zero, true) { }
                    public FreeSharedSafeHandle(global::System.IntPtr value, bool ownsHandle = true) : base(global::System.IntPtr.Zero, ownsHandle) { this.SetHandle(value); }
                    public override bool IsInvalid => this.handle == global::System.IntPtr.Zero;
                    protected override bool ReleaseHandle() => true;
                }
            }
            """);
        this.GenerateFixture("RAIIFree", true, ["CreateResource"], useSafeHandles: true, preserveCompilation: true);
        this.compilation = this.AddCode("""
            using Windows.Win32;
            static class Usage
            {
                static void Use()
                {
                    using var owner = PInvoke.CreateResource_SafeHandle();
                    Windows.Win32.Test.RESOURCE_A value = owner.DangerousValue;
                }
            }
            """);
        this.AssertNoDiagnostics(logAllGeneratedCode: false);
    }

    /// <summary>
    /// Verifies leases against older reference assemblies.
    /// </summary>
    /// <param name="framework">The caller's target framework.</param>
    [Theory]
    [InlineData("net35")]
    [InlineData("net472")]
    [InlineData("netstandard2.0")]
    public void LeasesCompileForSupportedFrameworks(string framework)
    {
        this.compilation = this.starterCompilations[framework];
        this.GenerateFixture("RAIIFree", true, ["CreateResource", "ConsumeResource"], useSafeHandles: true, preserveCompilation: true);
        this.compilation = this.AddCode("""
            using Windows.Win32;
            static class Usage
            {
                static void Use(FreeSharedRESOURCE_ASafeHandle owner)
                {
                    using var lease = owner.Lease();
                    PInvoke.ConsumeResource(lease.Value);
                }
            }
            """);
        this.AssertNoDiagnostics(logAllGeneratedCode: false);
    }

    /// <summary>
    /// Verifies that generated leases do not change the nullability context of other generated members.
    /// </summary>
    [Fact]
    public void NullableEnabledProjectsCompile()
    {
        this.compilation = this.starterCompilations["net8.0"].WithOptions(
            this.starterCompilations["net8.0"].Options.WithNullableContextOptions(NullableContextOptions.Enable));
        this.GenerateFixture("RAIIFree", true, ["CreateResource", "CreateOtherResource"], useSafeHandles: true, preserveCompilation: true);
        this.AssertNoDiagnostics(logAllGeneratedCode: false);
    }

    /// <summary>
    /// Verifies accepted and rejected lifetime patterns through their diagnostics.
    /// </summary>
    /// <param name="body">The caller's code.</param>
    /// <param name="expectedDiagnostic">The expected diagnostic, or null for a supported pattern.</param>
    [Theory]
    [InlineData("using var lease = owner.Lease(); PInvoke.ConsumeResource(lease.Value);", null)]
    [InlineData("using (var lease = owner.Lease()) { PInvoke.ConsumeResource(lease.Value); }", null)]
    [InlineData("using (owner) { PInvoke.ConsumeResource(owner.DangerousValue); }", null)]
    [InlineData("using var local = owner; PInvoke.ConsumeResource(local.DangerousValue);", null)]
    [InlineData("using var lease = owner.Lease(); string text = lease.Value.ToString();", null)]
    [InlineData("using var lease = owner.Lease(); bool empty = lease.Value.IsNull;", null)]
    [InlineData("_ = nameof(owner.DangerousValue);", null)]
    [InlineData("using var lease = owner.Lease(); _ = nameof(lease.Value.Value);", null)]
    [InlineData("PInvoke.ConsumeResource(owner.DangerousValue);", "PInvoke016")]
    [InlineData("var lease = owner.Lease(); PInvoke.ConsumeResource(lease.Value);", "PInvoke015")]
    [InlineData("PInvoke.ConsumeResource(owner.Lease().Value);", "PInvoke015")]
    [InlineData("using var lease = owner.Lease(); var copy = lease;", "PInvoke015")]
    [InlineData("using var lease = owner.Lease(); lease.Dispose();", "PInvoke015")]
    [InlineData("using var lease = owner.Lease(); PassLease(lease);", "PInvoke015")]
    [InlineData("using var lease = owner.Lease(); var saved = lease.Value; PInvoke.ConsumeResource(saved);", null)]
    [InlineData("using (owner) { var saved = owner.DangerousValue; PInvoke.ConsumeResource(saved); }", null)]
    [InlineData("using var lease = owner.Lease(); if (lease.Value is var saved) Store = saved;", "PInvoke017")]
    [InlineData("using var lease = owner.Lease(); var saved = lease.Value; Store = saved = lease.Value;", "PInvoke017")]
    [InlineData("using (owner) { var saved = owner.DangerousValue; var copy = saved; Store = copy; }", "PInvoke017")]
    [InlineData("using var lease = owner.Lease(); var saved = lease.Value; PInvoke.FreeShared(saved.Value);", "PInvoke018")]
    [InlineData("using (owner) { System.Action action = () => PInvoke.ConsumeResource(owner.DangerousValue); }", "PInvoke016")]
    [InlineData("using var lease = owner.Lease(); PInvoke.FreeShared(lease.Value.Value);", "PInvoke018")]
    [InlineData("using (owner) { PInvoke.FreeShared(owner.DangerousValue.Value); }", "PInvoke018")]
    public async Task LifetimeUsageDiagnostics(string body, string? expectedDiagnostic)
    {
        this.GenerateFixture("RAIIFree", true, "CreateResource", "ConsumeResource");
        this.compilation = this.AddCode($$"""
            using Windows.Win32;
            static unsafe class Usage
            {
                static void Use(FreeSharedRESOURCE_ASafeHandle owner) { {{body}} }
                static Windows.Win32.Test.RESOURCE_A Store { get; set; }
                static void PassLease(FreeSharedRESOURCE_ASafeHandle.LeaseScope lease) { }
            }
            """);
        this.AssertNoDiagnostics(logAllGeneratedCode: false);
        var diagnostics = await this.AnalyzeAsync();
        diagnostics = diagnostics.Where(diagnostic => diagnostic.Location.SourceSpan.Start < this.compilation.SyntaxTrees.Last().GetText().ToString().IndexOf("static void PassLease", StringComparison.Ordinal)).ToImmutableArray();
        if (expectedDiagnostic is null)
        {
            Assert.Empty(diagnostics);
        }
        else
        {
            Assert.Contains(diagnostics, diagnostic => diagnostic.Id == expectedDiagnostic);
            Assert.All(diagnostics, diagnostic => Assert.Equal(DiagnosticSeverity.Error, diagnostic.Severity));
        }
    }

    /// <summary>
    /// Verifies that lifetime errors identify the owner's or lease's actual accessor.
    /// </summary>
    [Fact]
    public async Task LifetimeDiagnosticsIdentifyAccessor()
    {
        this.GenerateFixture("RAIIFree", true, "CreateResource", "ConsumeResource");
        this.compilation = this.AddCode("""
            using Windows.Win32;
            static unsafe class Usage
            {
                internal static Windows.Win32.Test.RESOURCE_A savedOwner, savedLease;
                static void Use(FreeSharedRESOURCE_ASafeHandle owner)
                {
                    PInvoke.ConsumeResource(owner.DangerousValue);
                    using (owner)
                    {
                        savedOwner = owner.DangerousValue;
                        PInvoke.FreeShared(owner.DangerousValue.Value);
                        using var lease = owner.Lease();
                        savedLease = lease.Value;
                        PInvoke.FreeShared(lease.Value.Value);
                    }
                }
            }
            """);
        this.AssertNoDiagnostics(logAllGeneratedCode: false);
        var diagnostics = await this.AnalyzeAsync();
        Assert.Equal(
            [
                "Read DangerousValue inside the owner's using scope, or acquire a lease in a using local",
                "Do not return DangerousValue or store it outside its lifetime scope",
                "Do not pass DangerousValue to 'FreeShared'; dispose the SafeHandle instead",
                "Do not return Value or store it outside its lifetime scope",
                "Do not pass Value to 'FreeShared'; dispose the SafeHandle instead",
            ],
            diagnostics.OrderBy(diagnostic => diagnostic.Location.SourceSpan.Start).Select(diagnostic => diagnostic.GetMessage()).ToArray());
    }

    /// <summary>
    /// Verifies forbidden lease declarations even when the compiler permits them in ref structs or method signatures.
    /// </summary>
    /// <param name="declaration">The declaration that stores or transfers the lease.</param>
    [Theory]
    [InlineData("ref struct Storage { internal FreeSharedRESOURCE_ASafeHandle.LeaseScope Field; }")]
    [InlineData("static class Storage { static void Use(FreeSharedRESOURCE_ASafeHandle.LeaseScope lease) { } }")]
    [InlineData("static class Storage { static FreeSharedRESOURCE_ASafeHandle.LeaseScope Get() => default; }")]
    [InlineData("ref struct Storage { internal FreeSharedRESOURCE_ASafeHandle.LeaseScope Property { get; set; } }")]
    public async Task LeaseStorageAndTransfersAreDiagnosed(string declaration)
    {
        this.GenerateFixture("RAIIFree", true, "CreateResource");
        this.compilation = this.AddCode("using Windows.Win32;\n" + declaration);
        Assert.Contains(await this.AnalyzeAsync(), diagnostic => diagnostic.Id == "PInvoke015");
    }

    /// <summary>
    /// Observes reference balance, acquisition failures, failure outputs, and allocation counts.
    /// </summary>
    [Fact]
    public void LeaseAndFailureOutputRuntimeBehavior()
    {
        this.GenerateFixture("RAIIFree", true, "CreateResource", "AcquirePointer", "CreateUnsigned", "CreateUnsigned32");
        foreach (SyntaxTree tree in this.compilation.SyntaxTrees.ToArray())
        {
            var methods = tree.GetRoot(TestContext.Current.CancellationToken).DescendantNodes().OfType<MethodDeclarationSyntax>()
                .Where(method => method.Modifiers.Any(SyntaxKind.ExternKeyword) && method.Identifier.ValueText is "FreeShared" or "AcquirePointer" or "FreeUnsigned" or "FreeUnsigned32").ToArray();
            if (methods.Length == 0)
            {
                continue;
            }

            SyntaxNode rewritten = tree.GetRoot(TestContext.Current.CancellationToken).ReplaceNodes(methods, (original, current) =>
                current.WithAttributeLists(default)
                    .WithModifiers(TokenList(current.Modifiers.Where(modifier => !modifier.IsKind(SyntaxKind.ExternKeyword))))
                    .WithBody(ParseStatement(original.Identifier.ValueText switch
                    {
                        "FreeShared" => "{ TestBackend.Frees++; }",
                        "FreeUnsigned" => "{ if (resource.Value != unchecked((nuint)(nint)(-2))) throw new global::System.Exception(\"Lost unsigned bits during cleanup.\"); }",
                        "FreeUnsigned32" => "{ if (resource.Value != 0xfffffffeu) throw new global::System.Exception(\"Lost unsigned 32-bit value during cleanup.\"); }",
                        _ => "{ *resource = (void*)1; return -1; }",
                    }) as BlockSyntax)
                    .WithSemicolonToken(default));
            this.compilation = this.compilation.ReplaceSyntaxTree(tree, CSharpSyntaxTree.ParseText(rewritten.ToFullString(), this.parseOptions, tree.FilePath, cancellationToken: TestContext.Current.CancellationToken));
        }

        this.compilation = this.AddCode("""
            using System;
            using Windows.Win32;
            internal static class TestBackend { internal static int Frees; }
            /// <summary>Executes the generated owners and leases.</summary>
            public static unsafe class RuntimeUsage
            {
                /// <summary>Returns the allocation count for a warmed-up lease loop.</summary>
                public static long Run()
                {
                    TestBackend.Frees = 0;
                    var owner = new FreeSharedRESOURCE_ASafeHandle((IntPtr)1);
                    try
                    {
                        using var lease = owner.Lease();
                        owner.Dispose();
                        if (TestBackend.Frees != 0 || (nint)lease.Value.Value != 1) throw new Exception("Released while leased.");
                        throw new InvalidOperationException();
                    }
                    catch (InvalidOperationException) { }
                    if (TestBackend.Frees != 1) throw new Exception("Unbalanced exceptional cleanup.");
                    bool rejected = false;
                    try { using var invalidLease = owner.Lease(); }
                    catch (ObjectDisposedException) { rejected = true; }
                    if (!rejected || TestBackend.Frees != 1) throw new Exception("Acquired a closed resource.");

                    int result = PInvoke.AcquirePointer(out FreeSharedSafeHandle allocation);
                    if (result != -1 || (nint)allocation.DangerousValue != 1) throw new Exception("Lost failure output.");
                    allocation.Dispose();
                    if (TestBackend.Frees != 2) throw new Exception("Did not release failure output.");

                    using (var unsigned = new FreeUnsignedSafeHandle((IntPtr)(-2)))
                    {
                        using var lease = unsigned.Lease();
                        if (lease.Value.Value != unchecked((nuint)(nint)(-2))) throw new Exception("Lost unsigned native value.");
                    }

                    using (var unsigned = new FreeUnsigned32SafeHandle(unchecked((IntPtr)(nint)(nuint)0xfffffffeu)))
                    {
                        using var lease = unsigned.Lease();
                        if (lease.Value.Value != 0xfffffffeu) throw new Exception("Lost unsigned 32-bit native value.");
                    }

                    using var measuredOwner = new FreeSharedRESOURCE_ASafeHandle((IntPtr)1);
                    for (int i = 0; i < 100; i++) { using var lease = measuredOwner.Lease(); }
                    long before = GC.GetAllocatedBytesForCurrentThread();
                    for (int i = 0; i < 1000; i++)
                    {
                        using var lease = measuredOwner.Lease();
                        if ((nint)lease.Value.Value != 1) throw new Exception("Wrong native value.");
                    }
                    if (TestBackend.Frees != 2) throw new Exception("Lease disposed the owner.");
                    return GC.GetAllocatedBytesForCurrentThread() - before;
                }
            }
            """);
        using var stream = new MemoryStream();
        var emitted = this.compilation.Emit(stream, cancellationToken: TestContext.Current.CancellationToken);
        Assert.True(emitted.Success, string.Join(Environment.NewLine, emitted.Diagnostics));
        Assembly assembly = Assembly.Load(stream.ToArray());
        Assert.Equal(0L, assembly.GetType("RuntimeUsage")!.GetMethod("Run")!.Invoke(null, null));
        Assert.Equal(3, assembly.GetType("TestBackend")!.GetField("Frees", BindingFlags.NonPublic | BindingFlags.Static)!.GetValue(null));
    }

    private Task<ImmutableArray<Diagnostic>> AnalyzeAsync() => this.compilation.WithAnalyzers(
        ImmutableArray.Create<DiagnosticAnalyzer>(new SafeHandleAnalyzer())).GetAnalyzerDiagnosticsAsync();

    private void GenerateFixture(string attribute, bool allowMarshaling, params string[] apis) =>
        this.GenerateFixture(attribute, allowMarshaling, apis, useSafeHandles: true);

    private void GenerateFixture(string attribute, bool allowMarshaling, string[] apis, bool useSafeHandles, bool preserveCompilation = false)
    {
        if (!preserveCompilation)
        {
            this.compilation = this.starterCompilations["net8.0"];
        }

        string metadataPath = Path.Combine(Path.GetDirectoryName(Assembly.GetExecutingAssembly().Location!)!, "ExternalMetadata", "SafeHandleOwnership.winmd");
        this.generator = new Generator(metadataPath, null, [], DefaultTestGeneratorOptions with { AllowMarshaling = allowMarshaling, UseSafeHandles = useSafeHandles }, this.compilation, this.parseOptions);
        foreach (string api in apis)
        {
            string apiNamespace = api.StartsWith("Create", StringComparison.Ordinal) || api.StartsWith("Acquire", StringComparison.Ordinal) || api == "IncorrectCleanup"
                ? $"Windows.Win32.Test.{attribute}"
                : "Windows.Win32.Test";
            Assert.True(this.generator.TryGenerate($"{apiNamespace}.{api}", CancellationToken.None));
        }

        this.CollectGeneratedCode(this.generator);
        this.AssertNoDiagnostics(logAllGeneratedCode: false);
    }
}
