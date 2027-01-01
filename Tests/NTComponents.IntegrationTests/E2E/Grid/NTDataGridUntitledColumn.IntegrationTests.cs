using Microsoft.Playwright;

namespace NTComponents.IntegrationTests.Grid;

[Collection(PlaywrightE2ECollection.Name)]
public class NTDataGridUntitledColumn_IntegrationTests : IAsyncLifetime {
    private readonly PlaywrightFixture _fixture = new();

    public ValueTask InitializeAsync() => _fixture.InitializeAsync();
    public ValueTask DisposeAsync() => _fixture.DisposeAsync();

    [Fact]
    public async Task UntitledSortableColumn_NamesSortLinkWithoutShowingTheName() {
        // Arrange
        var page = _fixture.Page;

        // Act
        await page.GotoAsync($"{_fixture.ServerAddress}/static-paginated-grid?untitled=true");

        // Assert
        var sortLink = page.GetByRole(AriaRole.Link, new() { Name = "Column 8", Exact = true });
        var nameBox = await sortLink.GetByText("Column 8", new() { Exact = true }).BoundingBoxAsync();
        nameBox.Should().NotBeNull();
        nameBox!.Width.Should().BeLessThanOrEqualTo(1, "the heading looks blank");
        nameBox.Height.Should().BeLessThanOrEqualTo(1, "the heading looks blank");
    }
}
