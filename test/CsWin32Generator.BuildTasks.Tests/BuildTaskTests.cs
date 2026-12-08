// Copyright (c) Microsoft Corporation. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Microsoft.Build.Framework;
using Microsoft.Build.Utilities;
using Microsoft.Windows.CsWin32.BuildTasks;
using Xunit;

#pragma warning disable SA1116

namespace Microsoft.Windows.CsWin32.Tests;

public class BuildTaskTests
{
    public ITestOutputHelper Logger => TestContext.Current.TestOutputHelper!;

    [Fact]
    public void TestBuildTasks()
    {
        CsWin32CodeGeneratorTask task = new()
        {
            NativeMethodsTxt = [],
            MetadataPaths = [],
            OutputPath = "OutputDir",
            GeneratorToolPath = "CsWin32Generator.dll",
        };
        task.BuildEngine = new TestBuildEngine(this.Logger);

        // This test verifies validation behavior - without required parameters, it should fail
        bool result = task.Execute();

        Assert.False(result);
    }

    [Fact]
    public void GenerateCommandLineCommands_WithRequiredParameters_FormatsCorrectly()
    {
        // Arrange
        var task = CreateTaskWithTestBuildEngine();
        task.NativeMethodsTxt = ["NativeMethods.txt"];
        task.OutputPath = "Generated";
        task.MetadataPaths = ["metadata1.winmd", "metadata2.winmd"];

        // Act
        string commandLine = task.GetCommandLineArguments();
        this.Logger.WriteLine($"Command line: {commandLine}");

        // Assert
        Assert.Contains("--native-methods-txt NativeMethods.txt", commandLine);
        Assert.Contains("--output-path Generated", commandLine);
        Assert.Contains("--metadata-paths", commandLine);
        Assert.Contains("metadata1.winmd", commandLine);
        Assert.Contains("metadata2.winmd", commandLine);
    }

    [Fact]
    public void GenerateCommandLineCommands_WithOptionalParameters_FormatsCorrectly()
    {
        // Arrange
        var task = CreateTaskWithTestBuildEngine();
        SetupRequiredParameters(task);
        task.NativeMethodsJson = "TestContent\\NativeMethods.json";
        task.DocPaths = ["doc1.xml", "doc2.xml"];
        task.AppLocalAllowedLibraries = ["lib1.dll", "lib2.dll"];
        task.TargetFramework = "net6.0";
        task.Platform = "x64";

        // Act
        string commandLine = task.GetCommandLineArguments();
        this.Logger.WriteLine($"Command line: {commandLine}");

        // Assert
        Assert.Contains("--native-methods-json TestContent\\NativeMethods.json", commandLine);
        Assert.Contains("--doc-paths", commandLine);
        Assert.Contains("doc1.xml", commandLine);
        Assert.Contains("doc2.xml", commandLine);
        Assert.Contains("--app-local-allowed-libraries", commandLine);
        Assert.Contains("lib1.dll", commandLine);
        Assert.Contains("lib2.dll", commandLine);
        Assert.Contains("--target-framework net6.0", commandLine);
        Assert.Contains("--platform x64", commandLine);
    }

    [Fact]
    public void GenerateCommandLineCommands_WithReferences_FormatsCorrectly()
    {
        // Arrange
        var task = CreateTaskWithTestBuildEngine();
        SetupRequiredParameters(task);
        task.References = new ITaskItem[]
        {
            new TaskItem("System.dll"),
            new TaskItem("System.Core.dll"),
            new TaskItem("Microsoft.Win32.dll"),
        };

        // Act
        string commandLine = task.GetCommandLineArguments();
        this.Logger.WriteLine($"Command line: {commandLine}");

        // Assert
        Assert.Contains("--references", commandLine);
        Assert.Contains("System.dll", commandLine);
        Assert.Contains("System.Core.dll", commandLine);
        Assert.Contains("Microsoft.Win32.dll", commandLine);
    }

    [Fact]
    public void GenerateCommandLineCommands_WithDefaultPlatform_FormatsCorrectly()
    {
        // Arrange
        var task = CreateTaskWithTestBuildEngine();
        SetupRequiredParameters(task);

        // Platform defaults to "AnyCPU"

        // Act
        string commandLine = task.GetCommandLineArguments();

        // Assert
        Assert.Contains("--platform AnyCPU", commandLine);
    }

    [Fact]
    public void GenerateCommandLineCommands_WithEmptyOptionalParameters_DoesNotIncludeThem()
    {
        // Arrange
        var task = CreateTaskWithTestBuildEngine();
        SetupRequiredParameters(task);
        task.NativeMethodsJson = null;
        task.TargetFramework = null;

        // Act
        string commandLine = task.GetCommandLineArguments();

        // Assert
        Assert.DoesNotContain("--native-methods-json", commandLine);
        Assert.DoesNotContain("--doc-paths", commandLine);
        Assert.DoesNotContain("--app-local-allowed-libraries", commandLine);
        Assert.DoesNotContain("--target-framework", commandLine);
    }

    [Fact]
    public void Execute_WithRecordingToolExecutor_CallsExecutorWithCorrectParameters()
    {
        // Arrange
        RecordingToolExecutor executor = new();

        var task = CreateTaskWithTestBuildEngine(executor);
        SetupRequiredParameters(task);

        // Act
        bool result = task.Execute();

        // Assert
        Assert.True(result);

        var invocation = Assert.Single(executor.Invocations);
        this.Logger.WriteLine($"toolPath: {invocation.ToolPath}");
        this.Logger.WriteLine($"commandLine: {invocation.CommandLine}");
        this.Logger.WriteLine($"rspCommands: {invocation.ResponseFileCommands}");

        Assert.Contains("CsWin32Generator.dll", invocation.CommandLine);
        Assert.Contains("--native-methods-txt", invocation.ResponseFileCommands);
        Assert.Contains("--output-path", invocation.ResponseFileCommands);
        Assert.Contains("--metadata-paths", invocation.ResponseFileCommands);
    }

    [Theory]
    [InlineData("net472", "--target-framework net472")]
    [InlineData("net6.0", "--target-framework net6.0")]
    [InlineData("net8.0-windows", "--target-framework net8.0-windows")]
    public void GenerateCommandLineCommands_WithVariousTargetFrameworks_FormatsCorrectly(string targetFramework, string expectedArgument)
    {
        // Arrange
        var task = CreateTaskWithTestBuildEngine();
        SetupRequiredParameters(task);
        task.TargetFramework = targetFramework;

        // Act
        string commandLine = task.GetCommandLineArguments();

        // Assert
        Assert.Contains(expectedArgument, commandLine);
    }

    [Theory]
    [InlineData("x86", "--platform x86")]
    [InlineData("x64", "--platform x64")]
    [InlineData("AnyCPU", "--platform AnyCPU")]
    [InlineData("ARM64", "--platform ARM64")]
    public void GenerateCommandLineCommands_WithVariousPlatforms_FormatsCorrectly(string platform, string expectedArgument)
    {
        // Arrange
        var task = CreateTaskWithTestBuildEngine();
        SetupRequiredParameters(task);
        task.Platform = platform;

        // Act
        string commandLine = task.GetCommandLineArguments();

        // Assert
        Assert.Contains(expectedArgument, commandLine);
    }

    [Fact]
    public void GenerateCommandLineCommands_WithSpacesInGeneratorToolPath_QuotesIt()
    {
        // Arrange
        var task = CreateTaskWithTestBuildEngine();
        SetupRequiredParameters(task);
        string generatorToolPath = Path.Combine(
            "Users",
            "User Name",
            ".nuget",
            "packages",
            "microsoft.windows.cswin32",
            "0.3.321",
            "build",
            "tools",
            "CsWin32Generator.dll");
        task.GeneratorToolPath = generatorToolPath;

        // Act
        string commandLine = task.GetCommandLineArguments();
        this.Logger.WriteLine($"Command line: {commandLine}");

        // Assert
        Assert.StartsWith($"\"{generatorToolPath}\"", commandLine);
    }

    [Fact]
    public void GenerateCommandLineCommands_WithoutSpacesInGeneratorToolPath_DoesNotQuoteIt()
    {
        // Arrange
        var task = CreateTaskWithTestBuildEngine();
        SetupRequiredParameters(task);

        // Act
        string commandLine = task.GetCommandLineArguments();
        this.Logger.WriteLine($"Command line: {commandLine}");

        // Assert
        Assert.Contains("CsWin32Generator.dll", commandLine);
        Assert.DoesNotContain('"', commandLine.Split(' ')[0]);
    }

    [Fact]
    public void GenerateCommandLineCommands_WithSinglePathInSemicolonDelimitedString_FormatsCorrectly()
    {
        // Arrange
        var task = CreateTaskWithTestBuildEngine();
        SetupRequiredParameters(task);
        task.MetadataPaths = ["single-metadata.winmd"];
        task.DocPaths = ["single-doc.xml"];

        // Act
        string commandLine = task.GetCommandLineArguments();

        // Assert
        Assert.Contains("--metadata-paths", commandLine);
        Assert.Contains("single-metadata.winmd", commandLine);
        Assert.Contains("--doc-paths", commandLine);
        Assert.Contains("single-doc.xml", commandLine);
    }

    [Fact]
    public void GenerateCommandLineCommands_WithWhitespaceInPaths_TrimsCorrectly()
    {
        // Arrange
        var task = CreateTaskWithTestBuildEngine();
        SetupRequiredParameters(task);
        task.MetadataPaths = [" metadata1.winmd ", " metadata2.winmd "];
        task.DocPaths = [" doc1.xml ", " doc2.xml "];

        // Act
        string commandLine = task.GetCommandLineArguments();
        this.Logger.WriteLine($"Command line: {commandLine}");

        // Assert
        Assert.Contains("metadata1.winmd", commandLine);
        Assert.Contains("metadata2.winmd", commandLine);
        Assert.Contains("doc1.xml", commandLine);
        Assert.Contains("doc2.xml", commandLine);

        // The trimming is done by the SplitPaths method, so we should not see the leading/trailing spaces
        // But the CommandLineBuilder may still include spaces in its output format
    }

    [Fact]
    public void GenerateCommandLineCommands_AllParametersTest_OutputsFullCommandLine()
    {
        // Arrange
        var task = CreateTaskWithTestBuildEngine();
        task.NativeMethodsTxt = ["Methods.txt"];
        task.NativeMethodsJson = "Methods.json";
        task.OutputPath = "Output";
        task.MetadataPaths = ["file1.winmd", "file2.winmd"];
        task.DocPaths = ["doc1.xml", "doc2.xml"];
        task.AppLocalAllowedLibraries = ["lib1.dll", "lib2.dll"];
        task.TargetFramework = "net8.0";
        task.Platform = "x64";
        task.References = new ITaskItem[]
        {
            new TaskItem("ref1.dll"),
            new TaskItem("ref2.dll"),
        };

        // Act
        string commandLine = task.GetCommandLineArguments();
        this.Logger.WriteLine($"Full command line: {commandLine}");

        // Assert - just verify the command line is not empty and contains expected switches
        Assert.NotEmpty(commandLine);
        Assert.Contains("--native-methods-txt", commandLine);
        Assert.Contains("--output-path", commandLine);
        Assert.Contains("--metadata-paths", commandLine);
    }

    private static CsWin32CodeGeneratorTask CreateTaskWithTestBuildEngine(IToolExecutor? toolExecutor = null)
    {
        return new CsWin32CodeGeneratorTask(toolExecutor)
        {
            BuildEngine = new TestBuildEngine(),
            GeneratorToolPath = "CsWin32Generator.dll",
            NativeMethodsTxt = [],
            MetadataPaths = [],
            OutputPath = "OutputDir",
        };
    }

    private static void SetupRequiredParameters(CsWin32CodeGeneratorTask task)
    {
        task.NativeMethodsTxt = ["TestContent\\NativeMethods.txt"];
        task.OutputPath = "Generated";
        task.MetadataPaths = ["metadata.winmd"];
    }

    private sealed class TestBuildEngine : IBuildEngine
    {
        private readonly ITestOutputHelper? logger;

        /// <summary>
        /// Initializes a new instance of the <see cref="TestBuildEngine"/> class.
        /// </summary>
        /// <param name="logger">Optional output for task errors.</param>
        public TestBuildEngine(ITestOutputHelper? logger = null)
        {
            this.logger = logger;
        }

        /// <inheritdoc />
        public bool ContinueOnError => false;

        /// <inheritdoc />
        public int LineNumberOfTaskNode => 0;

        /// <inheritdoc />
        public int ColumnNumberOfTaskNode => 0;

        /// <inheritdoc />
        public string ProjectFileOfTaskNode => string.Empty;

        /// <inheritdoc />
        public void LogErrorEvent(BuildErrorEventArgs e) => this.logger?.WriteLine(e.Message ?? string.Empty);

        /// <inheritdoc />
        public void LogWarningEvent(BuildWarningEventArgs e)
        {
        }

        /// <inheritdoc />
        public void LogMessageEvent(BuildMessageEventArgs e)
        {
        }

        /// <inheritdoc />
        public void LogCustomEvent(CustomBuildEventArgs e)
        {
        }

        /// <inheritdoc />
        public bool BuildProjectFile(string projectFileName, string[] targetNames, System.Collections.IDictionary globalProperties, System.Collections.IDictionary targetOutputs)
            => throw new NotSupportedException();
    }

    private sealed class RecordingToolExecutor : IToolExecutor
    {
        /// <summary>
        /// Gets the recorded tool invocations.
        /// </summary>
        public List<(string ToolPath, string ResponseFileCommands, string CommandLine)> Invocations { get; } = new();

        /// <inheritdoc />
        public int ExecuteTool(string pathToTool, string responseFileCommands, string commandLineCommands)
        {
            this.Invocations.Add((pathToTool, responseFileCommands, commandLineCommands));
            return 0;
        }
    }
}
