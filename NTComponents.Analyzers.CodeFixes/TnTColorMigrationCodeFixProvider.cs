using System.Collections.Immutable;
using System.Composition;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CodeActions;
using Microsoft.CodeAnalysis.CodeFixes;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Formatting;
using Microsoft.CodeAnalysis.Simplification;
using Microsoft.CodeAnalysis.Text;

namespace NTComponents.Analyzers.CodeFixes;

/// <summary>Replaces legacy color types and CSS conversion helpers, with Fix All support.</summary>
[ExportCodeFixProvider(LanguageNames.CSharp, Name = nameof(TnTColorMigrationCodeFixProvider)), Shared]
public sealed class TnTColorMigrationCodeFixProvider : CodeFixProvider {
    private const string ColorTypeId = "NTC1077";

    /// <inheritdoc />
    public override ImmutableArray<string> FixableDiagnosticIds => [ColorTypeId, "NTC1079"];

    /// <inheritdoc />
    // Fixes a file in one step. Merging one edit per diagnostic drops some of them when each also adds the same import.
    public override FixAllProvider GetFixAllProvider() => FixAllProvider.Create(async (context, document, diagnostics) => {
        var root = await document.GetSyntaxRootAsync(context.CancellationToken).ConfigureAwait(false);
        var nodes = diagnostics.Select(diagnostic => (Node: FindIdentifier(root, diagnostic.Location.SourceSpan), IsColorType: diagnostic.Id == ColorTypeId)).Where(item => item.Node is not null).Select(item => (item.Node!, item.IsColorType));
        return await ReplaceAsync(document, nodes, context.CancellationToken).ConfigureAwait(false);
    });

    /// <inheritdoc />
    public override async Task RegisterCodeFixesAsync(CodeFixContext context) {
        var root = await context.Document.GetSyntaxRootAsync(context.CancellationToken).ConfigureAwait(false);
        var node = FindIdentifier(root, context.Span);
        if (node is null) {
            return;
        }

        foreach (var diagnostic in context.Diagnostics) {
            if (!FixableDiagnosticIds.Contains(diagnostic.Id)) {
                continue;
            }
            var isColorType = diagnostic.Id == ColorTypeId;
            context.RegisterCodeFix(CodeAction.Create(isColorType ? "Use NTColor" : "Use NT theme variables",
                cancellation => ReplaceAsync(context.Document, [(node, isColorType)], cancellation),
                equivalenceKey: diagnostic.Id), diagnostic);
        }
    }

    private static IdentifierNameSyntax? FindIdentifier(SyntaxNode? root, TextSpan span) => root?.FindNode(span, getInnermostNodeForTie: true).FirstAncestorOrSelf<IdentifierNameSyntax>();

    private static async Task<Document> ReplaceAsync(Document document, IEnumerable<(IdentifierNameSyntax Node, bool IsColorType)> nodes, CancellationToken cancellation) {
        var root = await document.GetSyntaxRootAsync(cancellation).ConfigureAwait(false);
        var model = await document.GetSemanticModelAsync(cancellation).ConfigureAwait(false);
        if (root is null || model is null) {
            return document;
        }

        var needsImport = false;
        var replacements = new Dictionary<SyntaxNode, SyntaxNode>();
        foreach (var (node, isColorType) in nodes) {
            SyntaxNode target = node;
            SyntaxNode replacement;
            if (isColorType) {
                // Qualify the replacement so aliases, missing imports, and local NTColor types remain safe.
                if (node.Parent is QualifiedNameSyntax or AliasQualifiedNameSyntax
                    || node.Parent is MemberAccessExpressionSyntax access && access.Name == node) {
                    target = node.Parent;
                }
                const string newType = "global::NTComponents.NTColor";
                // Before a member and inside nameof(...) the name is an expression; anywhere else it is a type.
                var isExpression = target is MemberAccessExpressionSyntax || target.Parent is MemberAccessExpressionSyntax or ArgumentSyntax;
                replacement = (isExpression ? SyntaxFactory.ParseExpression(newType) : SyntaxFactory.ParseName(newType)).WithAdditionalAnnotations(Simplifier.Annotation);
            }
            else if (node.Parent is MemberAccessExpressionSyntax helperAccess
                && model.GetSymbolInfo(helperAccess.Expression, cancellation).Symbol is INamedTypeSymbol helperType
                && helperType.ToDisplayString() == "NTComponents.TnTColorEnumExt") {
                target = helperAccess;
                replacement = SyntaxFactory.ParseExpression("global::NTComponents.NTColorEnumExt.ToCssNTColorVariable").WithAdditionalAnnotations(Simplifier.Annotation);
            }
            else {
                replacement = SyntaxFactory.IdentifierName("ToCssNTColorVariable");
                // A file can import the old extension with "using static" alone, which does not bring in the new one.
                needsImport |= model.Compilation.GetTypeByMetadataName("NTComponents.NTColor") is { } colorType
                    && model.LookupSymbols(node.SpanStart, colorType, "ToCssNTColorVariable", includeReducedExtensionMethods: true).IsEmpty;
            }

            replacements[target] = replacement.WithTriviaFrom(target);
        }

        root = root.ReplaceNodes(replacements.Keys, (original, _) => replacements[original]);
        if (needsImport && root is CompilationUnitSyntax unit) {
            root = unit.AddUsings(SyntaxFactory.UsingDirective(SyntaxFactory.Token(SyntaxKind.StaticKeyword), null, SyntaxFactory.ParseName("NTComponents.NTColorEnumExt")).WithAdditionalAnnotations(Formatter.Annotation));
        }

        return document.WithSyntaxRoot(root);
    }
}
