using System.Collections.Immutable;
using System.Globalization;
using System.Reflection;
using System.Text;
using BenchmarkDotNet.Attributes;
using Cntryl.Conventions.Testing.Analyzers;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.Diagnostics;

namespace Cntryl.Conventions.Analyzers.Benchmarks;

[MemoryDiagnoser]
public class AnalyzerBenchmarks
{
    static readonly MetadataReference[] RuntimeReferences =
    [
        MetadataReference.CreateFromFile(typeof(object).Assembly.Location),
        MetadataReference.CreateFromFile(Assembly.Load("System.Runtime").Location),
    ];

    static readonly ImmutableArray<DiagnosticAnalyzer> GeneralAnalyzers =
    [
        new DeclarationWrappingAnalyzer(),
        new ControlFlowSpacingAnalyzer(),
    ];

    static readonly ImmutableArray<DiagnosticAnalyzer> DeclarationWrappingAnalyzers =
    [
        new DeclarationWrappingAnalyzer(),
    ];

    static readonly ImmutableArray<DiagnosticAnalyzer> ControlFlowAnalyzers =
    [
        new ControlFlowSpacingAnalyzer(),
    ];

    static readonly ImmutableArray<DiagnosticAnalyzer> TestNamingAnalyzers =
    [
        new TestNamingAnalyzer(),
    ];

    static readonly ImmutableArray<DiagnosticAnalyzer> TestStructureAnalyzers =
    [
        new TestStructureAnalyzer(),
    ];

    static readonly ImmutableArray<DiagnosticAnalyzer> TestAnalyzers =
    [
        new TestNamingAnalyzer(),
        new TestStructureAnalyzer(),
    ];

    Lazy<CSharpCompilation> _compilation = null!;
    Lazy<CSharpCompilation> _denseControlFlowCompilation = null!;
    Lazy<CSharpCompilation> _denseTestCompilation = null!;
    Lazy<CSharpCompilation> _partialTestCompilation = null!;
    Lazy<CSharpCompilation> _soloControlFlowCompilation = null!;
    Lazy<CSharpCompilation> _lambdaHeavyCompilation = null!;
    Lazy<CSharpCompilation> _invalidTestCompilation = null!;
    Lazy<CSharpCompilation> _sparseTestCompilation = null!;

    [GlobalSetup]
    public void Setup()
    {
        _compilation = new(CreateCompilation);
        _denseControlFlowCompilation = new(CreateDenseControlFlowCompilation);
        _denseTestCompilation = new(CreateDenseTestCompilation);
        _partialTestCompilation = new(CreatePartialTestCompilation);
        _soloControlFlowCompilation = new(CreateSoloControlFlowCompilation);
        _lambdaHeavyCompilation = new(CreateLambdaHeavyCompilation);
        _invalidTestCompilation = new(CreateInvalidTestCompilation);
        _sparseTestCompilation = new(CreateSparseTestCompilation);
    }

    static CSharpCompilation CreateCompilation()
    {
        const int testCount = 500;
        var source = new StringBuilder("""
            namespace Xunit
            {
                public sealed class FactAttribute : System.Attribute { }
            }

            class Sample
            {
            """);

        for (var index = 0; index < testCount; index++)
        {
            var method = $$"""

                [Xunit.Fact]
            void ShouldPassGivenReadyWhenExecuted{{index.ToString(CultureInfo.InvariantCulture)}}(
                    int first,
                    int second
                )
                {
                    var value = first + second;

                    if (value > 0)
                    {
                        value++;
                    }

                    // Arrange
                    var expected = value;
                    // Act
                    value++;
                    // Assert
                    Xunit.Assert.Equal(expected, value - 1);
                }
            """;
            source.AppendLine(method);
        }

        source.AppendLine("}");
        var tree = CSharpSyntaxTree.ParseText(source.ToString());
        var assertionStub = CSharpSyntaxTree.ParseText("""
            namespace Xunit
            {
                public static class Assert
                {
                    public static void Equal(int expected, int actual) { }
                }
            }
            """);
        return CSharpCompilation.Create(
            "Benchmark",
            [tree, assertionStub],
            RuntimeReferences,
            new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary));
    }

    static CSharpCompilation CreateDenseControlFlowCompilation()
    {
        const int controlFlowCount = 512;
        var denseSource = new StringBuilder("class DenseSample { void Run() { int value = 0;");

        for (var index = 0; index < controlFlowCount; index++)
        {
            denseSource.Append("if (value == ");
            denseSource.Append(index.ToString(CultureInfo.InvariantCulture));
            denseSource.AppendLine(") { value++; }");
            denseSource.AppendLine();
        }

        denseSource.AppendLine("} }");
        return CSharpCompilation.Create(
            "DenseControlFlowBenchmark",
            [CSharpSyntaxTree.ParseText(denseSource.ToString())],
            RuntimeReferences,
            new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary));
    }

    static CSharpCompilation CreateLambdaHeavyCompilation()
    {
        const int lambdaCount = 1024;
        var lambdaSource = new StringBuilder("class LambdaSample { void Run() {");

        for (var index = 0; index < lambdaCount; index++)
        {
            lambdaSource.Append("System.Func<int, int, int> f");
            lambdaSource.Append(index.ToString(CultureInfo.InvariantCulture));
            lambdaSource.AppendLine(" = (int first, int second) => first + second;");
        }

        lambdaSource.AppendLine("} }");
        return CSharpCompilation.Create(
            "LambdaParameterListBenchmark",
            [CSharpSyntaxTree.ParseText(lambdaSource.ToString())],
            RuntimeReferences,
            new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary));
    }

    static CSharpCompilation CreateInvalidTestCompilation()
    {
        const int testCount = 500;
        var source = new StringBuilder("namespace Xunit { public sealed class FactAttribute : System.Attribute { } }\nclass InvalidTests {\n");

        for (var index = 0; index < testCount; index++)
        {
            source.AppendLine("[Xunit.Fact]");
            source.Append("void AcceptsGivenInput");
            source.Append(index.ToString(CultureInfo.InvariantCulture));
            source.AppendLine("() { }");
        }

        source.AppendLine("}");
        return CSharpCompilation.Create(
            "InvalidTestNamingBenchmark",
            [CSharpSyntaxTree.ParseText(source.ToString())],
            RuntimeReferences,
            new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary));
    }

    static CSharpCompilation CreateDenseTestCompilation()
    {
        var denseTestSource = new StringBuilder();
        denseTestSource.AppendLine("namespace Xunit { public sealed class FactAttribute : System.Attribute { } }");
        denseTestSource.AppendLine("class DenseTest { [Xunit.Fact] void ShouldPassGivenReadyWhenExecuted() {");
        denseTestSource.AppendLine("// Arrange");
        denseTestSource.AppendLine("int value = 0;");

        for (var index = 0; index < 1024; index++)
        {
            denseTestSource.AppendLine("value++;");
        }

        denseTestSource.AppendLine("// Act");
        denseTestSource.AppendLine("value++;");
        denseTestSource.AppendLine("// Assert");
        denseTestSource.AppendLine("if (value == 0) { throw new System.Exception(); }");
        denseTestSource.AppendLine("} }");
        return CSharpCompilation.Create(
            "DenseTestStructureBenchmark",
            [CSharpSyntaxTree.ParseText(denseTestSource.ToString())],
            RuntimeReferences,
            new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary));
    }

    static CSharpCompilation CreatePartialTestCompilation()
    {
        const int testCount = 500;
        var source = new StringBuilder("namespace Xunit { public sealed class FactAttribute : System.Attribute { } }\nclass PartialTests {\n");

        for (var index = 0; index < testCount; index++)
        {
            source.AppendLine("[Xunit.Fact]");
            source.Append("void ShouldPassGivenReadyWhenExecuted");
            source.Append(index.ToString(CultureInfo.InvariantCulture));
            source.AppendLine("() {");
            source.AppendLine("// Arrange");
            source.AppendLine("int value = 0;");
            source.AppendLine("}");
        }

        source.AppendLine("}");
        return CSharpCompilation.Create(
            "PartialTestStructureBenchmark",
            [CSharpSyntaxTree.ParseText(source.ToString())],
            RuntimeReferences,
            new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary));
    }

    static CSharpCompilation CreateSoloControlFlowCompilation()
    {
        const int methodCount = 512;
        var source = new StringBuilder("class SoloControlFlow {");

        for (var index = 0; index < methodCount; index++)
        {
            source.Append("void Run");
            source.Append(index.ToString(CultureInfo.InvariantCulture));
            source.AppendLine("() { if (true) { } }");
        }

        source.AppendLine("}");
        return CSharpCompilation.Create(
            "SoloControlFlowBenchmark",
            [CSharpSyntaxTree.ParseText(source.ToString())],
            RuntimeReferences,
            new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary));
    }

    static CSharpCompilation CreateSparseTestCompilation()
    {
        const int sparseMethodCount = 500;
        var sparseSource = new StringBuilder("namespace Xunit { public sealed class FactAttribute : System.Attribute { } }\nclass SparseTests {\n");

        for (var index = 0; index < sparseMethodCount; index++)
        {
            if (index % 10 == 0)
            {
                sparseSource.AppendLine("[Xunit.Fact]");
                sparseSource.Append("void ShouldPassGivenReadyWhenExecuted");
                sparseSource.Append(index.ToString(CultureInfo.InvariantCulture));
                sparseSource.AppendLine("() {");
                sparseSource.AppendLine("// Arrange");
                sparseSource.AppendLine("// Act");
                sparseSource.AppendLine("// Assert");
                sparseSource.AppendLine("}");
            }
            else
            {
                sparseSource.Append("void Helper");
                sparseSource.Append(index.ToString(CultureInfo.InvariantCulture));
                sparseSource.AppendLine("() { }");
            }
        }

        sparseSource.AppendLine("}");
        return CSharpCompilation.Create(
            "SparseTestBenchmark",
            [CSharpSyntaxTree.ParseText(sparseSource.ToString())],
            RuntimeReferences,
            new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary));
    }

    [Benchmark]
    public Task<ImmutableArray<Diagnostic>> DeclarationWrapping() =>
        RunAsync(DeclarationWrappingAnalyzers, _compilation.Value);

    [Benchmark]
    public Task<ImmutableArray<Diagnostic>> DeclarationWrappingLambdaDense() =>
        RunAsync(DeclarationWrappingAnalyzers, _lambdaHeavyCompilation.Value);

    [Benchmark]
    public Task<ImmutableArray<Diagnostic>> ControlFlow() =>
        RunAsync(ControlFlowAnalyzers, _compilation.Value);

    [Benchmark]
    public Task<ImmutableArray<Diagnostic>> ControlFlowSolo() =>
        RunAsync(ControlFlowAnalyzers, _soloControlFlowCompilation.Value);

    [Benchmark]
    public Task<ImmutableArray<Diagnostic>> TestNaming() =>
        RunAsync(TestNamingAnalyzers, _compilation.Value);

    [Benchmark]
    public Task<ImmutableArray<Diagnostic>> TestStructure() =>
        RunAsync(TestStructureAnalyzers, _compilation.Value);

    [Benchmark]
    public Task<ImmutableArray<Diagnostic>> TestStructureDense() =>
        RunAsync(TestStructureAnalyzers, _denseTestCompilation.Value);

    [Benchmark]
    public Task<ImmutableArray<Diagnostic>> TestNamingSparse() =>
        RunAsync(TestNamingAnalyzers, _sparseTestCompilation.Value);

    [Benchmark]
    public Task<ImmutableArray<Diagnostic>> TestNamingInvalid() =>
        RunAsync(TestNamingAnalyzers, _invalidTestCompilation.Value);

    [Benchmark]
    public Task<ImmutableArray<Diagnostic>> TestStructureSparse() =>
        RunAsync(TestStructureAnalyzers, _sparseTestCompilation.Value);

    [Benchmark]
    public Task<ImmutableArray<Diagnostic>> TestStructurePartial() =>
        RunAsync(TestStructureAnalyzers, _partialTestCompilation.Value);

    [Benchmark]
    public Task<ImmutableArray<Diagnostic>> General() =>
        RunAsync(GeneralAnalyzers, _compilation.Value);

    [Benchmark]
    public Task<ImmutableArray<Diagnostic>> Testing() =>
        RunAsync(TestAnalyzers, _compilation.Value);

    [Benchmark]
    public Task<ImmutableArray<Diagnostic>> All() =>
        RunAsync(GeneralAnalyzers.AddRange(TestAnalyzers), _compilation.Value);

    [Benchmark]
    public Task<ImmutableArray<Diagnostic>> ControlFlowDense() =>
        RunAsync(ControlFlowAnalyzers, _denseControlFlowCompilation.Value);

    [Benchmark]
    public Task<ImmutableArray<Diagnostic>> NoAnalyzers() =>
        RunAsync(ImmutableArray<DiagnosticAnalyzer>.Empty, _compilation.Value);

    static async Task<ImmutableArray<Diagnostic>> RunAsync(
        ImmutableArray<DiagnosticAnalyzer> analyzers,
        Compilation compilation
    )
    {
        var result = await compilation
            .WithAnalyzers(analyzers)
            .GetAnalyzerDiagnosticsAsync();
        return result;
    }
}
