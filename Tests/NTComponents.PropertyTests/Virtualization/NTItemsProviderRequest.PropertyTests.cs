using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Primitives;
using NTComponents.Virtualization;

namespace NTComponents.PropertyTests.Virtualization;

public class NTItemsProviderRequest_PropertyTests {
    // Property paths: letters outside ASCII and dots need no escaping in a sort value, unlike the commas and brackets that delimit it.
    private static readonly Gen<string> _propertyName = Gen.String[Gen.Char["abcXYZ019_.éß漢"], 1, 12];

    private static readonly Gen<KeyValuePair<string, SortDirection>[]> _sorts = Gen.Select(_propertyName, Gen.Enum<SortDirection>(), KeyValuePair.Create).Array[0, 5];

    [Fact]
    public void DocumentedQuery_BindsEveryValueItWasBuiltFrom() {
        Gen.Select(Gen.Int, Gen.Int, _sorts).Sample((startIndex, count, sorts) => {
            // Arrange
            var context = CreateContext(new() {
                ["StartIndex"] = startIndex.ToString(),
                ["Count"] = count.ToString(),
                ["Sorts"] = sorts.Select(sort => $"{sort.Key},{sort.Value}").ToArray()
            });

            // Act
            var request = NTItemsProviderRequest.BindAsync(context).Result;

            // Assert
            request!.StartIndex.Should().Be(startIndex);
            request.Count.Should().Be(count);
            request.SortOnProperties.Should().Equal(sorts);
        });
    }

    [Fact]
    public void LegacySortOnProperties_BindsTheSameSorts() {
        // The sorts joined in one value, with or without brackets around each
        Gen.Select(_sorts, Gen.Bool).Sample((sorts, brackets) => {
            // Arrange
            var context = CreateContext(new() {
                ["StartIndex"] = "0",
                ["SortOnProperties"] = string.Join(',', sorts.Select(sort => brackets ? $"[{sort.Key},{sort.Value}]" : $"{sort.Key},{sort.Value}"))
            });

            // Act
            var request = NTItemsProviderRequest.BindAsync(context).Result;

            // Assert
            request!.SortOnProperties.Should().Equal(sorts);
        });
    }

    // Sends the values through a real query string, so escaping is part of what is tested.
    private static DefaultHttpContext CreateContext(Dictionary<string, StringValues> query) => new() { Request = { QueryString = QueryString.Create(query) } };
}
