using NTComponents.GeneratedDocumentation;
using NTComponents.Site.Documentation;
using System.Text.RegularExpressions;
using System.Xml.Linq;

namespace NTComponents.Tests.Site;

public class DocumentationCatalogCrefs_Tests {
    private static readonly DocumentationCatalog _catalog = new();

    [Fact]
    public void CrefToDocumentedTypeOrMember_LinksToASitePageWithAReadableLabel() {
        // Arrange
        var crefs = DocumentedCrefs();
        var paths = _catalog.Pages.Select(page => page.Path).ToHashSet(StringComparer.Ordinal);

        // Act
        var links = crefs.Select(cref => (Cref: cref, Link: _catalog.GetDocumentationLink(cref))).ToArray();

        // Assert
        crefs.Should().HaveCountGreaterThan(100, "the documentation links to its types and members throughout");
        links.Where(result => !IsGoodLink(result.Link, paths)).Select(result => $"{result.Cref} -> {result.Link}").Should().BeEmpty();
    }

    [Fact]
    public void CrefToGenericType_LinksToItsPage() {
        // Arrange
        const string cref = "T:NTComponents.NTButtonGroupItem`1";

        // Act
        var link = _catalog.GetDocumentationLink(cref);

        // Assert
        link.Should().Be(new DocumentationLink("/components/ntbuttongroup#ntbuttongroupitem", "NTButtonGroupItem"));
    }

    [Fact]
    public void CrefToMemberOfGenericType_LinksToItsMemberAnchor() {
        // Arrange
        const string cref = "P:NTComponents.NTButtonGroup`1.SelectionMode";

        // Act
        var link = _catalog.GetDocumentationLink(cref);

        // Assert
        link.Should().Be(new DocumentationLink("/components/ntbuttongroup#selectionmode", "SelectionMode"));
    }

    private static bool IsGoodLink(DocumentationLink? link, HashSet<string> paths) =>
        link is not null
        && paths.Contains(link.Href.Split('#')[0])
        && !link.Label.Contains('`')
        && link.Label.Count(character => character == '(') == link.Label.Count(character => character == ')');

    // Every cref written in the documentation that names a type with a page on the site, or a public member of one.
    private static string[] DocumentedCrefs() {
        var types = GeneratedCodeDocumentation.Model.Types.Concat(NTComponents.Charts.GeneratedDocumentation.GeneratedCodeDocumentation.Model.Types).ToArray();
        var withPages = _catalog.Components.SelectMany(page => page.DependentComponents.Prepend(page)).Select(component => component.Type)
            .Concat(_catalog.ReferenceGroups.SelectMany(group => group).Select(reference => reference.Type));

        // The IDs the compiler writes for those types and members: generic arity as `n, and no method parameter list.
        var documented = new HashSet<string>(StringComparer.Ordinal);
        foreach (var type in withPages) {
            var id = Regex.Replace(type.FullName, "<[^<>]*>", match => $"`{match.Value.Count(character => character == ',') + 1}");
            documented.Add($"T:{id}");
            documented.UnionWith(type.Properties.Where(member => DocumentationCatalog.IsPublicOrProtected(member.Accessibility)).Select(member => $"P:{id}.{member.Name}"));
            documented.UnionWith(type.Fields.Where(member => DocumentationCatalog.IsPublicOrProtected(member.Accessibility)).Select(member => $"F:{id}.{member.Name}"));
            documented.UnionWith(type.Methods.Where(member => DocumentationCatalog.IsPublicOrProtected(member.Accessibility)).Select(member => $"M:{id}.{member.Name}"));
        }

        return [.. types
            .SelectMany(type => type.Methods.Select(member => member.XmlDocumentation)
                .Concat(type.Properties.Select(member => member.XmlDocumentation))
                .Concat(type.Fields.Select(member => member.XmlDocumentation))
                .Append(type.XmlDocumentation))
            .Where(xml => !string.IsNullOrWhiteSpace(xml))
            .SelectMany(xml => XDocument.Parse($"<root>{xml}</root>").Descendants().Select(element => element.Attribute("cref")?.Value))
            .OfType<string>()
            .Where(cref => documented.Contains(Regex.Replace(cref.Split('(')[0], "``[0-9]+$", "")))
            .Distinct(StringComparer.Ordinal)
            .Order(StringComparer.Ordinal)];
    }
}
