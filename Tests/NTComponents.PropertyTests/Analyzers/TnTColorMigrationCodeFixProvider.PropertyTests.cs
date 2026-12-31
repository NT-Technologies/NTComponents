using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CodeActions;
using Microsoft.CodeAnalysis.CodeFixes;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.Diagnostics;
using Microsoft.CodeAnalysis.Text;
using NTComponents.Analyzers;
using NTComponents.Analyzers.CodeFixes;
using NTComponents.Analyzers.Tests;

namespace NTComponents.PropertyTests.Analyzers;

public class TnTColorMigrationCodeFixProvider_PropertyTests {
    private const string ColorTypes = """
        namespace NTComponents {
            public enum TnTColor { Primary = 1, OnPrimary = 3 }
            public enum NTColor { Primary = 1, OnPrimary = 3 }
            public static class TnTColorEnumExt {
                public static string ToCssTnTColorVariable(this TnTColor color) => "legacy";
            }
            public static class NTColorEnumExt {
                public static string ToCssNTColorVariable(this NTColor color) => "modern";
            }
        }
        """;

    // NTComponents itself is left out, so ColorTypes stands for a consumer's old and new package.
    private static readonly Lazy<MetadataReference[]> _references = new(() => [
        .. ((string)AppContext.GetData("TRUSTED_PLATFORM_ASSEMBLIES")!).Split(Path.PathSeparator)
            .Where(path => !Path.GetFileName(path).StartsWith("NTComponents", StringComparison.Ordinal))
            .Select(path => MetadataReference.CreateFromFile(path))
    ]);

    // A consumer file: which imports it has, and its members, each a template and the spellings it picks.
    private static readonly Gen<Consumer> _consumer = Gen.Select(Gen.Bool, Gen.Bool, Gen.Bool, Gen.Bool, Gen.Bool, Gen.Bool, Gen.Select(Gen.Int[0, 13], Gen.Int[0, 100], Gen.Int[0, 100], Gen.Int[0, 1]).Array[1, 5])
        .Select((importNamespace, aliasColor, staticColor, aliasHelper, shadow, importHelper, members) => new Consumer(importNamespace, aliasColor, staticColor, aliasHelper, shadow, importHelper, members));

    [Fact]
    public void AnyConsumer_FixAllLeavesCompilableCodeAndNothingToFix() {
        // Compiling is slow, so each case is one project of several consumer files and there are few cases.
        Gen.Select(_consumer.Array[6], Gen.Bool).Sample((files, colorFirst) => {
            // Arrange
            using var workspace = new AdhocWorkspace();
            var project = workspace.AddProject("Consumer", LanguageNames.CSharp)
                .WithCompilationOptions(new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary, nullableContextOptions: NullableContextOptions.Enable))
                .WithParseOptions(new CSharpParseOptions(LanguageVersion.Preview))
                .AddMetadataReferences(_references.Value)
                .AddDocument("ColorTypes.cs", SourceText.From(ColorTypes)).Project;
            for (var i = 0; i < files.Length; i++) {
                project = project.AddDocument($"Consumer{i}.cs", SourceText.From(Source(files[i], i))).Project;
            }

            Errors(project).Should().BeEmpty("the consumer compiles before it is migrated");
            string[] ids = colorFirst ? [TnTColorMigrationAnalyzer.DiagnosticId, TnTColorMigrationAnalyzer.CssHelperDiagnosticId] : [TnTColorMigrationAnalyzer.CssHelperDiagnosticId, TnTColorMigrationAnalyzer.DiagnosticId];

            // Act
            foreach (var id in ids) {
                project = FixAll(project, id);
            }

            // Assert
            Errors(project).Should().BeEmpty();
            // With no diagnostic left, a second pass has nothing to change.
            Diagnostics(project).Should().BeEmpty();
            // No use of the old enum is left, including one the analyzer might fail to report.
            project.Documents.Where(document => document.Name != "ColorTypes.cs").SelectMany(document => document.GetSyntaxRootAsync(Xunit.TestContext.Current.CancellationToken).GetAwaiter().GetResult()!.DescendantTokens())
                .Should().NotContain(token => token.ValueText == "TnTColor");
        }, iter: 10);
    }

    private static string Source(Consumer file, int index) {
        List<string> types = ["global::NTComponents.TnTColor", "NTComponents.TnTColor"];
        if (file.ImportNamespace) {
            types.Add("TnTColor");
        }

        if (file.AliasColor) {
            types.Add("Legacy");
        }

        List<string> helpers = ["global::NTComponents.TnTColorEnumExt", "NTComponents.TnTColorEnumExt"];
        if (file.ImportNamespace) {
            helpers.Add("TnTColorEnumExt");
        }

        if (file.AliasHelper) {
            helpers.Add("Helper");
        }

        // Extension syntax needs the namespace or the static class imported.
        var extensions = file.ImportNamespace || file.ImportHelper;
        var members = file.Members.Select((member, i) => {
            var (template, typeChoice, helperChoice, style) = member;
            var type = types[typeChoice % types.Count];
            var value = file.StaticColor && style == 1 ? "Primary" : $"{type}.Primary";
            var helper = helpers[helperChoice % helpers.Count];
            var call = $"{helper}.ToCssTnTColorVariable";
            return template switch {
                0 => $"{type} F{i} = {value};",
                1 => $"{type}? F{i} = null;",
                2 => $"{type}[] F{i} = [{value}, {type}.OnPrimary];",
                3 => $"System.Collections.Generic.Dictionary<{type}, {types[helperChoice % types.Count]}?> F{i} = new();",
                4 => $"string F{i} = nameof({type}) + nameof({value});",
                5 => $"int M{i}({type} color) => color switch {{ {value} => 1, {type}.OnPrimary => 2, _ => 0 }};",
                6 => $"void M{i}({type} color) {{ switch (color) {{ case {value}: break; }} }}",
                7 => $"System.Type F{i} = typeof({type});",
                8 => $"string F{i} = {call}({value});",
                9 => extensions ? $"string M{i}({type} color) => color.ToCssTnTColorVariable();" : $"string M{i}({type} color) => {call}(color);",
                10 => extensions ? $"string? M{i}({type}? color) => color?.ToCssTnTColorVariable();" : $"string M{i}({type}? color) => {call}(color ?? {value});",
                11 => $"System.Func<{type}, string> F{i} = {call};",
                12 => $"string F{i} = nameof({call});",
                _ => $"{type} M{i}({type} color = {type}.Primary) => ({type})(int)color;"
            };
        });

        string?[] imports = [
            file.ImportNamespace ? "using NTComponents;" : null,
            file.AliasColor ? "using Legacy = NTComponents.TnTColor;" : null,
            file.StaticColor ? "using static NTComponents.TnTColor;" : null,
            file.AliasHelper ? "using Helper = NTComponents.TnTColorEnumExt;" : null,
            file.ImportHelper ? "using static NTComponents.TnTColorEnumExt;" : null
        ];

        // A consumer's own NTColor must not capture the replacement.
        var shadow = file.Shadow ? "class NTColor { }" : "";
        return $"{string.Join('\n', imports.OfType<string>())}\nnamespace Consumers{index};\n{shadow}\nclass Consumer {{\n    {string.Join("\n    ", members)}\n}}";
    }

    private static string[] Errors(Project project) => [.. project.GetCompilationAsync(Xunit.TestContext.Current.CancellationToken).GetAwaiter().GetResult()!.GetDiagnostics(Xunit.TestContext.Current.CancellationToken)
        .Where(diagnostic => diagnostic.Severity == DiagnosticSeverity.Error)
        .Select(diagnostic => $"{diagnostic.Id} {diagnostic.GetMessage()}: {diagnostic.Location.SourceTree?.GetText().Lines[diagnostic.Location.GetLineSpan().StartLinePosition.Line]}")];

    private static Diagnostic[] Diagnostics(Project project) => [.. project.GetCompilationAsync(Xunit.TestContext.Current.CancellationToken).GetAwaiter().GetResult()!
        .WithAnalyzers([new TnTColorMigrationAnalyzer()]).GetAnalyzerDiagnosticsAsync(Xunit.TestContext.Current.CancellationToken).GetAwaiter().GetResult()];

    private static Project FixAll(Project project, string diagnosticId) {
        var provider = new TnTColorMigrationCodeFixProvider();
        var context = new FixAllContext(project.Documents.First(), provider, FixAllScope.Project, diagnosticId, [diagnosticId], new ColorMigrationDiagnosticProvider(), Xunit.TestContext.Current.CancellationToken);
        var action = provider.GetFixAllProvider()!.GetFixAsync(context).GetAwaiter().GetResult();
        if (action is null) {
            return project;
        }

        var operations = action.GetOperationsAsync(Xunit.TestContext.Current.CancellationToken).GetAwaiter().GetResult();
        return operations.OfType<ApplyChangesOperation>().Single().ChangedSolution.GetProject(project.Id)!;
    }

    private sealed record Consumer(bool ImportNamespace, bool AliasColor, bool StaticColor, bool AliasHelper, bool Shadow, bool ImportHelper, (int Template, int Type, int Helper, int Style)[] Members);
}
