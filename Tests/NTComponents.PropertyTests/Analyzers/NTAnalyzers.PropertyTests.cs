using Microsoft.AspNetCore.Components;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.Diagnostics;
using NTComponents.Analyzers;
using System.Collections.Concurrent;
using System.Collections.Immutable;

namespace NTComponents.PropertyTests.Analyzers;

/// <summary>No analyzer of the package raises an exception on any C#, including code that does not compile.</summary>
public class NTAnalyzers_PropertyTests {
    // TnTColor no longer exists in NTComponents, so the migration analyzer needs a stand-in.
    private const string LegacyColor = "namespace NTComponents { public enum TnTColor { Primary = 1, None = 66 } public static class TnTColorEnumExt { public static string ToCssTnTColorVariable(this TnTColor color) => \"\"; } }";

    private static readonly Lazy<ImmutableArray<MetadataReference>> _references = new(() => [
        .. ((string)AppContext.GetData("TRUSTED_PLATFORM_ASSEMBLIES")!).Split(Path.PathSeparator)
            .Where(path => path.EndsWith(".dll", StringComparison.OrdinalIgnoreCase))
            .Select(path => MetadataReference.CreateFromFile(path))
    ]);

    private static readonly (string Component, string[] Parameters)[] _components = [
        .. typeof(NTButton).Assembly.ExportedTypes
            .Where(type => !type.IsAbstract && type.Name.StartsWith("NT", StringComparison.Ordinal) && typeof(IComponent).IsAssignableFrom(type) && !type.IsNested)
            .Select(type => (
                Component: type.IsGenericType ? $"global::{type.Namespace}.{type.Name.Split('`')[0]}<{string.Join(',', type.GetGenericArguments().Select(_ => "int"))}>" : $"global::{type.FullName}",
                Parameters: type.GetProperties().Where(property => property.IsDefined(typeof(ParameterAttribute), true)).Select(property => property.Name).Distinct().Append("class").ToArray()))
            .OrderBy(component => component.Component, StringComparer.Ordinal)
    ];

    // Constants and expressions the rules may try to read as a string, bool, number, enum, fragment or type.
    private static readonly string[] _values = [
        "null", "default", "true", "false", "\"\"", "\" \"", "\"text\"", "\"/a?b#c\"", "0", "-1", "((1))", "int.MaxValue", "long.MinValue", "ulong.MaxValue", "double.NaN", "float.NegativeInfinity", "decimal.MaxValue", "'c'",
        "(NTColor)99", "(NTColor)(-1)", "(NTColor?)null", "(NTColor)ulong.MaxValue", "(object)(NTColor)3", "NTColor.Transparent", "NTColor.Primary", "TnTColor.None", "NTButtonVariant.Filled", "(NTButtonVariant)int.MaxValue", "(NTSize)200", "MaterialIcon.Add",
        "(RenderFragment)(b => { })", "(RenderFragment<int>)(x => b => { })", "(RenderFragment)null", "new[] { 1, 2 }", "new string[0]", "new object()", "value", "value.ToString()", "$\"x{value}\"", "typeof(NTTab)", "nameof(NTTab)", "missing", "Missing.Member", "TimeSpan.Zero",
        "EventCallback.Factory.Create(this, () => { })", "new System.Collections.Generic.Dictionary<string, object> { [\"class\"] = null }", "flag ? 1 : 2", "value switch { 0 => NTColor.Primary, _ => (NTColor)99 }"
    ];

    // Tokens put in place of others to break the code.
    private static readonly string[] _tokens = ["", "null", "default", "0", "int.MaxValue", "\"\"", "(", ")", "{", "}", "<", ">", ",", ";", ".", "=>", "?", "=", "new", "typeof", "builder", "NTColor", "OpenComponent", "CloseComponent", "AddAttribute", "if", "return"];

    // Parameters of one component, given as indexes so every component gets its own names.
    private static readonly Gen<(int Component, (int Parameter, int Value, int Form)[] Parameters, int Wrapper)> _frame =
        Gen.Select(Gen.Int[0, _components.Length - 1], Gen.Select(Gen.Int[0, 100], Gen.Int[0, _values.Length - 1], Gen.Int[0, 9]).Array[0, 6], Gen.Int[0, 7]);

    private static readonly Gen<string> _source =
        Gen.Select(_frame.Array[1, 4], Gen.Int[0, 4], Gen.Select(Gen.Int[0, 3], Gen.Int[0, 100_000], Gen.Int[0, _tokens.Length - 1]).Array[0, 4]).Select((frames, member, mutations) => Mutate(Source(frames, member), mutations));

    [Fact]
    public void AnyCSharp_RaisesNoAnalyzerException() {
        // Compiling is slow, so each case compiles many sources at once and there are few cases.
        _source.Array[30].Sample(sources => {
            // Arrange
            var options = new CSharpParseOptions(LanguageVersion.Preview);
            var compilation = CSharpCompilation.Create("Fuzzed", sources.Append(LegacyColor).Select((source, i) => CSharpSyntaxTree.ParseText(source, options, $"Source{i}.cs")), _references.Value,
                new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary, nullableContextOptions: NullableContextOptions.Enable));
            var exceptions = new ConcurrentBag<string>();
            var analysis = new CompilationWithAnalyzersOptions(new AnalyzerOptions([]), (exception, analyzer, diagnostic) => exceptions.Add($"{analyzer.GetType().Name}: {diagnostic.GetMessage()}"), concurrentAnalysis: false, logAnalyzerExecutionTime: false);

            // Act
            compilation.WithAnalyzers([new NTComponentUsageAnalyzer(), new TnTColorMigrationAnalyzer()], analysis).GetAnalyzerDiagnosticsAsync(Xunit.TestContext.Current.CancellationToken).GetAwaiter().GetResult();

            // Assert
            exceptions.Should().BeEmpty();
        }, iter: 20);
    }

    private static string Source((int Component, (int Parameter, int Value, int Form)[] Parameters, int Wrapper)[] frames, int member) {
        // Frames nest: each one holds the next as child content, between its calls, or beside it.
        var body = "";
        foreach (var (component, parameters, wrapper) in frames.Reverse()) {
            var (name, names) = _components[component];
            var attributes = string.Concat(parameters.Select(parameter => {
                var attribute = names[parameter.Parameter % names.Length];
                var value = _values[parameter.Value];
                return parameter.Form switch {
                    0 => $"builder.AddMultipleAttributes(1, {value});\n",
                    1 => $"builder.AddAttribute(1, value.ToString(), {value});\n",
                    2 => $"builder.AddAttribute(1, \"{attribute}\", {value});\n",
                    3 => $"builder.AddContent(1, {value});\n",
                    4 => $"builder.AddAttribute(1, \"{attribute}\");\n",
                    _ => $"builder.AddComponentParameter(1, \"{attribute}\", {value});\n"
                };
            }));
            var open = wrapper == 7 ? $"builder.OpenComponent(0, typeof({name}));\n" : $"builder.OpenComponent<{name}>(0);\n";
            body = wrapper switch {
                0 => $"{open}{attributes}builder.AddComponentParameter(2, \"ChildContent\", (RenderFragment)(builder => {{\n{body}}}));\nbuilder.CloseComponent();\n",
                1 => $"{open}{attributes}{body}builder.CloseComponent();\n",
                2 => $"if (flag) {{\n{open}{attributes}builder.CloseComponent();\n}}\n{body}",
                3 => $"foreach (var item in new[] {{ 1 }}) {{\n{open}{attributes}{body}builder.CloseComponent();\n}}\n",
                4 => $"builder.OpenElement(0, \"div\");\n{open}{attributes}builder.CloseComponent();\nbuilder.CloseElement();\n{body}",
                5 => $"{open}{attributes}Helper(builder);\nbuilder.CloseComponent();\n{body}",
                _ => $"{open}{attributes}builder.CloseComponent();\n{body}"
            };
        }

        var declaration = member switch {
            0 => $"protected override void BuildRenderTree(RenderTreeBuilder builder) {{\n{body}}}",
            1 => $"public Fixture(RenderTreeBuilder builder) {{\n{body}}}",
            2 => $"public RenderFragment Property => builder => {{\n{body}}};",
            3 => $"private RenderFragment _field = builder => {{\n{body}}};",
            _ => $"public void Build(RenderTreeBuilder builder) {{\n{body}}}"
        };

        return $"""
            using System;
            using Microsoft.AspNetCore.Components;
            using Microsoft.AspNetCore.Components.Rendering;
            using NTComponents;

            [Route("/")]
            public class Fixture : ComponentBase {"{"}
                private int value;
                private bool flag;
                private void Helper(RenderTreeBuilder builder) {"{ }"}
                {declaration}
            {"}"}
            """;
    }

    // Deletes, swaps, repeats or replaces tokens.
    private static string Mutate(string source, (int Kind, int Position, int Token)[] mutations) {
        var tokens = SyntaxFactory.ParseTokens(source).Where(token => !token.IsKind(SyntaxKind.EndOfFileToken)).Select(token => token.Text).ToList();
        foreach (var (kind, position, replacement) in mutations) {
            var at = position % tokens.Count;
            switch (kind) {
                case 0:
                    tokens[at] = "";
                    break;
                case 1:
                    var other = (at + 1 + replacement) % tokens.Count;
                    (tokens[at], tokens[other]) = (tokens[other], tokens[at]);
                    break;
                case 2:
                    tokens.Insert(at, tokens[at]);
                    break;
                default:
                    tokens[at] = _tokens[replacement];
                    break;
            }
        }

        return string.Join(' ', tokens);
    }
}
