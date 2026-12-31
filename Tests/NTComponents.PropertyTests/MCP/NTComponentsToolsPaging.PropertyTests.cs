using NTComponents.MCP.Catalog;
using NTComponents.MCP.Tools;

namespace NTComponents.PropertyTests.MCP;

public class NTComponentsToolsPaging_PropertyTests {
    private static readonly NTComponentsCatalog _catalog = new();
    private static readonly NTComponentsTools _tools = new(_catalog);
    private static readonly string[] _componentNames = [.. _catalog.ListComponentPage(limit: 200).Items.Select(component => component.FullName)];
    private static readonly string[] _referenceNames = [.. _catalog.ListReferencePage(kind: "Enum", limit: 200).Items.Select(reference => reference.FullName)];

    [Fact]
    public void ComponentMemberPages_TogetherReturnTheUnpagedListInOrder() {
        Gen.Select(Gen.OneOf(_componentNames), Gen.OneOf<string?>(null, "on", "color", "Items"), Gen.OneOf<string?>(null, "Parameter", "method"), Gen.Bool, Gen.Int[1, 50]).Sample((name, query, kind, includeInherited, limit) => {
            // Arrange
            List<string> expected = [];
            int? offset = 0;
            while (offset is { } next) {
                var page = _tools.GetComponentMembers(name, query, kind, includeInherited, 50, next).Value!;
                expected.AddRange(page.Items.Select(member => $"{member.Kind} {member.Name} {member.Declaration}"));
                offset = page.NextOffset;
            }

            // Act
            List<string> paged = [];
            offset = 0;
            while (offset is { } next) {
                var page = _tools.GetComponentMembers(name, query, kind, includeInherited, limit, next).Value!;
                page.Items.Count.Should().BeLessThanOrEqualTo(limit);
                paged.AddRange(page.Items.Select(member => $"{member.Kind} {member.Name} {member.Declaration}"));
                offset = page.NextOffset;
            }

            // Assert
            paged.Should().Equal(expected);
        });
    }

    [Fact]
    public void EveryComponentsMemberPages_ReturnEveryMemberOnce() {
        // Arrange: every component rather than random ones, so each that repeats a member is named
        List<string> repeated = [];

        // Act
        foreach (var name in _componentNames) {
            List<string> members = [];
            int? offset = 0;
            while (offset is { } next) {
                var page = _tools.GetComponentMembers(name, includeInherited: true, limit: 50, offset: next).Value!;
                members.AddRange(page.Items.Select(member => $"{name}: {member.Kind} {member.Name} {member.Declaration}"));
                offset = page.NextOffset;
            }

            repeated.AddRange(members.GroupBy(member => member).Where(group => group.Count() > 1).Select(group => group.Key));
        }

        // Assert
        string.Join(Environment.NewLine, repeated).Should().BeEmpty();
    }

    [Fact]
    public void ReferenceMemberPages_TogetherReturnEveryMemberOnceInOrder() {
        Gen.Select(Gen.OneOf(_referenceNames), Gen.OneOf<string?>(null, "on", "color", "a"), Gen.Int[1, 50]).Sample((name, query, limit) => {
            // Arrange
            List<string> expected = [];
            int? offset = 0;
            while (offset is { } next) {
                var members = _tools.GetReferenceType(name, query, 50, next).Value!.Members;
                expected.AddRange(members.Items.Select(member => $"{member.Kind} {member.Name} {member.Declaration}"));
                offset = members.NextOffset;
            }

            // Act
            List<string> paged = [];
            offset = 0;
            while (offset is { } next) {
                var members = _tools.GetReferenceType(name, query, limit, next).Value!.Members;
                members.Items.Count.Should().BeLessThanOrEqualTo(limit);
                paged.AddRange(members.Items.Select(member => $"{member.Kind} {member.Name} {member.Declaration}"));
                offset = members.NextOffset;
            }

            // Assert
            paged.Should().Equal(expected).And.OnlyHaveUniqueItems();
        });
    }
}
