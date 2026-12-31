using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CodeActions;
using Microsoft.CodeAnalysis.CodeFixes;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.Text;
using NTComponents.Analyzers.CodeFixes;

namespace NTComponents.Analyzers.Tests;

public sealed class TnTColorMigrationStaticImport_Tests {
    [Fact]
    public async Task ExtensionImportedOnlyByUsingStatic_FixAllProducesCompilableSource() {
        // Arrange
        const string colorTypes = """
            namespace NTComponents {
                public enum TnTColor { Primary = 1 }
                public enum NTColor { Primary = 1 }
                public static class TnTColorEnumExt { public static string ToCssTnTColorVariable(this TnTColor color) => "legacy"; }
                public static class NTColorEnumExt { public static string ToCssNTColorVariable(this NTColor color) => "modern"; }
            }
            """;
        const string consumer = """
            using static NTComponents.TnTColorEnumExt;

            class Consumer {
                string Css(NTComponents.TnTColor color) => color.ToCssTnTColorVariable();
                string? Css(NTComponents.TnTColor? color) => color?.ToCssTnTColorVariable();
                string? Text(NTComponents.TnTColor? color) => color?.ToCssTnTColorVariable();
                string? Border(NTComponents.TnTColor? color) => color?.ToCssTnTColorVariable();
            }
            """;
        using var workspace = new AdhocWorkspace();
        var references = ((string)AppContext.GetData("TRUSTED_PLATFORM_ASSEMBLIES")!).Split(Path.PathSeparator).Where(path => !Path.GetFileName(path).StartsWith("NTComponents", StringComparison.Ordinal)).Select(path => MetadataReference.CreateFromFile(path));
        var project = workspace.AddProject("Consumer", LanguageNames.CSharp)
            .WithCompilationOptions(new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary, nullableContextOptions: NullableContextOptions.Enable))
            .AddMetadataReferences(references)
            .AddDocument("ColorTypes.cs", SourceText.From(colorTypes)).Project
            .AddDocument("Consumer.cs", SourceText.From(consumer)).Project;
        var provider = new TnTColorMigrationCodeFixProvider();

        // Act
        foreach (var diagnosticId in new[] { TnTColorMigrationAnalyzer.DiagnosticId, TnTColorMigrationAnalyzer.CssHelperDiagnosticId }) {
            var context = new FixAllContext(project.Documents.Last(), provider, FixAllScope.Project, diagnosticId, [diagnosticId], new ColorMigrationDiagnosticProvider(), TestContext.Current.CancellationToken);
            var action = await provider.GetFixAllProvider().GetFixAsync(context);
            var operations = await action!.GetOperationsAsync(TestContext.Current.CancellationToken);
            project = operations.OfType<ApplyChangesOperation>().Single().ChangedSolution.GetProject(project.Id)!;
        }

        // Assert
        var compilation = await project.GetCompilationAsync(TestContext.Current.CancellationToken);
        Assert.Empty(compilation!.GetDiagnostics(TestContext.Current.CancellationToken).Where(diagnostic => diagnostic.Severity == DiagnosticSeverity.Error));

        var text = await project.Documents.Last().GetTextAsync(TestContext.Current.CancellationToken);
        Assert.DoesNotContain("ToCssTnTColorVariable", text.ToString(), StringComparison.Ordinal);

        // One import serves all calls, and the old one stays for any call that is not fixed.
        var usings = text.Lines.Select(line => line.ToString()).Where(line => line.StartsWith("using", StringComparison.Ordinal));
        Assert.Equal(["using static NTComponents.TnTColorEnumExt;", "using static NTComponents.NTColorEnumExt;"], usings);
    }
}
