using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Routing;
using Microsoft.Extensions.DependencyInjection;

namespace NTComponents.PropertyTests.Anchor;

public class NTNavLink_PropertyTests {
    // Segments that start with each other, so a match must compare whole ones
    private static readonly Gen<string[]> _segments = Gen.OneOf("a", "ab", "A", "b").Array[1, 3];

    private static readonly Gen<string> _suffix = Gen.OneOf("", "/", "?a=b", "#a", "/?x=/a");

    [Fact]
    public void AnyPage_ActivatesTheLinksToItAndToItsParents() {
        Gen.Select(_segments, _suffix, _segments, _suffix, Gen.Enum<NavLinkMatch>()).Sample((page, pageSuffix, target, targetSuffix, match) => {
            // Arrange
            using var context = new BunitContext();
            context.JSInterop.Mode = JSRuntimeMode.Loose;
            context.Services.GetRequiredService<NavigationManager>().NavigateTo(string.Join('/', page) + pageSuffix);

            // Act
            var cut = context.Render<NTNavLink>(parameters => parameters
                .AddUnmatched("href", "/" + string.Join('/', target) + targetSuffix)
                .Add(link => link.Match, match)
                .Add(link => link.Label, "Link"));

            // Assert
            var expected = (match == NavLinkMatch.All ? page : page.Take(target.Length)).SequenceEqual(target, StringComparer.OrdinalIgnoreCase);
            (cut.Find("a").GetAttribute("aria-current") == "page").Should().Be(expected);
        });
    }
}
