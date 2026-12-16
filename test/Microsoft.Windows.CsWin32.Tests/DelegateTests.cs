// Copyright (c) Microsoft Corporation. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

public class DelegateTests : GeneratorTestBase
{
    public DelegateTests(ITestOutputHelper logger)
        : base(logger)
    {
    }

    [Theory]
    [CombinatorialData]
    public void InterestingDelegates(
        [CombinatorialValues(
        "LPD3DHAL_RENDERSTATECB")] // A delegate with a pointer parameter to a managed struct.
        string name,
        bool allowMarshaling)
    {
        var options = DefaultTestGeneratorOptions with
        {
            AllowMarshaling = allowMarshaling,
        };
        this.GenerateApi(name);
    }

    /// <summary>
    /// Verifies that callback tables retain each pointer indirection and can dispatch through their entries.
    /// </summary>
    /// <param name="allowMarshaling">Whether to enable marshaling.</param>
    /// <param name="useComSourceGenerators">Whether to enable source-generated COM interop.</param>
    [Theory, CombinatorialData]
    public void CallbackPointerFieldsPreserveIndirection(bool allowMarshaling, bool useComSourceGenerators)
    {
        this.compilation = this.starterCompilations["net8.0"];
        string metadataPath = Path.Combine(Path.GetDirectoryName(MetadataPath)!, "ExternalMetadata", "CallbackPointers.winmd");
        var options = DefaultTestGeneratorOptions with
        {
            AllowMarshaling = allowMarshaling,
            ComInterop = new() { UseComSourceGenerators = useComSourceGenerators },
        };
        this.generator = new Generator(metadataPath, null, [], options, this.compilation, this.parseOptions);
        this.GenerateApi("DISPATCH_TABLE");

        var table = (StructDeclarationSyntax)Assert.Single(this.FindGeneratedType("DISPATCH_TABLE"));
        PointerTypeSyntax entries = Assert.IsType<PointerTypeSyntax>(this.FindFieldDeclaration(table, "DispatchTable")!.Value.Field.Declaration.Type);
        Assert.IsType<FunctionPointerTypeSyntax>(entries.ElementType);
        PointerTypeSyntax indirectEntries = Assert.IsType<PointerTypeSyntax>(this.FindFieldDeclaration(table, "IndirectDispatchTable")!.Value.Field.Declaration.Type);
        Assert.IsType<FunctionPointerTypeSyntax>(Assert.IsType<PointerTypeSyntax>(indirectEntries.ElementType).ElementType);

        this.compilation = this.AddCode("""
            using System.Runtime.CompilerServices;
            using System.Runtime.InteropServices;
            using Windows.Win32.Test;

            /// <summary>Exercises native callback table dispatch.</summary>
            public static unsafe class Consumer
            {
                /// <summary>Dispatches through two entries and returns their result.</summary>
                public static int Run()
                {
                    int message = 0;
                    delegate* unmanaged[Stdcall]<int*, void>* callbacks = stackalloc delegate* unmanaged[Stdcall]<int*, void>[2];
                    callbacks[0] = &First;
                    callbacks[1] = &Second;
                    DISPATCH_TABLE table = default;
                    table.DispatchTable = callbacks;
                    table.IndirectDispatchTable = &callbacks;
                    table.DispatchTable[0](&message);
                    (*table.IndirectDispatchTable)[1](&message);
                    return message;
                }

                [UnmanagedCallersOnly(CallConvs = new[] { typeof(CallConvStdcall) })]
                private static void First(int* message) => *message = 40;

                [UnmanagedCallersOnly(CallConvs = new[] { typeof(CallConvStdcall) })]
                private static void Second(int* message) => *message += 2;
            }
            """);
        this.AssertNoDiagnostics();
        using MemoryStream stream = new();
        Assert.True(this.compilation.Emit(stream, cancellationToken: TestContext.Current.CancellationToken).Success);
        Assembly assembly = Assembly.Load(stream.ToArray());
        Assert.Equal(42, assembly.GetType("Consumer")!.GetMethod("Run")!.Invoke(null, null));
    }

    /// <summary>
    /// Verifies that native callback signatures distinguish callbacks from pointers to callbacks.
    /// </summary>
    /// <param name="allowMarshaling">Whether to enable marshaling.</param>
    [Theory, CombinatorialData]
    public void CallbackPointerParametersPreserveIndirection(bool allowMarshaling)
    {
        string metadataPath = Path.Combine(Path.GetDirectoryName(MetadataPath)!, "ExternalMetadata", "CallbackPointers.winmd");
        this.generator = new Generator(metadataPath, null, [], DefaultTestGeneratorOptions with { AllowMarshaling = allowMarshaling }, this.compilation, this.parseOptions);
        this.GenerateApi("CALLBACK_RECEIVER");

        TypeSyntax? parameterType;
        if (allowMarshaling)
        {
            DelegateDeclarationSyntax receiver = Assert.Single(this.compilation.SyntaxTrees.SelectMany(tree => tree.GetRoot().DescendantNodes().OfType<DelegateDeclarationSyntax>()), declaration => declaration.Identifier.ValueText == "CALLBACK_RECEIVER");
            parameterType = receiver.ParameterList.Parameters[0].Type;
        }
        else
        {
            var receiver = (StructDeclarationSyntax)Assert.Single(this.FindGeneratedType("CALLBACK_RECEIVER"));
            FunctionPointerTypeSyntax callback = Assert.IsType<FunctionPointerTypeSyntax>(this.FindFieldDeclaration(receiver, "Value")!.Value.Field.Declaration.Type);
            parameterType = callback.ParameterList.Parameters[0].Type;
        }

        PointerTypeSyntax entries = Assert.IsType<PointerTypeSyntax>(parameterType);
        Assert.IsType<FunctionPointerTypeSyntax>(entries.ElementType);
    }
}
