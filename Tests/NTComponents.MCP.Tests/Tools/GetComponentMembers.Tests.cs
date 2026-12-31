using NTComponents.MCP.Catalog;
using NTComponents.MCP.Tools;

namespace NTComponents.MCP.Tests.Tools;

public class GetComponentMembers_Tests {
    [Fact]
    public void OverriddenParameter_IsListedOnce() {
        // Arrange
        var tools = new NTComponentsTools(new NTComponentsCatalog());

        // Act
        var members = tools.GetComponentMembers("NTFabButton", query: "ButtonSize", includeInherited: true).Value!;

        // Assert
        members.Items.Where(member => member.Name == "ButtonSize").Should().ContainSingle().Which.IsInherited.Should().BeNull("the component overrides it");
    }
}
