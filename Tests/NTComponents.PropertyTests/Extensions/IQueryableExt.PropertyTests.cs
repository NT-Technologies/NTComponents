using NTComponents.Extensions;
using NTComponents.Virtualization;
using System.Linq.Expressions;

namespace NTComponents.PropertyTests.Extensions;

public class IQueryableExt_PropertyTests {
    private static readonly Dictionary<string, Comparison<Row>> _comparisons = new() {
        ["Rank"] = (left, right) => left.Rank.CompareTo(right.Rank),
        ["Size"] = (left, right) => left.Size.CompareTo(right.Size),
        ["Detail.Code"] = (left, right) => left.Detail.Code.CompareTo(right.Detail.Code)
    };

    // Few distinct values make ties likely, so the later sorts and the source order decide the result.
    private static readonly Gen<Row[]> _rows = Gen.Select(Gen.Int[0, 2], Gen.Int[0, 2], Gen.Int[0, 2]).Array[0, 20].Select(values => values.Select((value, id) => new Row(id, value.Item1, value.Item2, new Detail(value.Item3))).ToArray());

    private static readonly Gen<KeyValuePair<string, SortDirection>[]> _sorts = Gen.Select(Gen.OneOf([.. _comparisons.Keys]), Gen.Enum<SortDirection>(), KeyValuePair.Create).Array[0, 4];

    [Fact]
    public void AnyRequest_ReturnsThePageOfAStableSortByEverySort() {
        Gen.Select(_rows, _sorts, Gen.Int[0, 25], Gen.Int[0, 25].Nullable()).Sample((rows, sorts, startIndex, count) => {
            // Arrange: one comparison that takes the first sort that tells two rows apart
            var comparer = Comparer<Row>.Create((left, right) => sorts.Select(sort => sort.Value == SortDirection.Descending ? _comparisons[sort.Key](right, left) : _comparisons[sort.Key](left, right)).FirstOrDefault(result => result != 0));
            var expected = rows.OrderBy(row => row, comparer).Skip(startIndex).Take(count ?? rows.Length).ToArray();
            var request = new NTItemsProviderRequest { StartIndex = startIndex, Count = count, Sorts = [.. sorts.Select(sort => $"{sort.Key},{sort.Value}")] };

            // Act
            var page = rows.AsQueryable().Apply(request).ToArray();

            // Assert
            page.Should().Equal(expected);
        });
    }

    [Fact]
    public void AnyRequestWithLimits_ReturnsWhatTheAllowedPartOfItAsksFor() {
        Gen.Select(_rows, _sorts, Gen.Int[0, 25].Nullable(), Gen.Int[1, 25], Gen.OneOf([.. _comparisons.Keys]).Array[0, 3]).Sample((rows, sorts, count, maxCount, sortable) => {
            // Arrange: "Secret" is no property, so sorting on it would throw
            string[] asked = ["Secret,Descending", .. sorts.Select(sort => $"{sort.Key.ToLowerInvariant()},{sort.Value}")];
            var allowed = sorts.Where(sort => sortable.Contains(sort.Key)).Select(sort => $"{sort.Key},{sort.Value}").ToArray();
            var expected = rows.AsQueryable().Apply(new NTItemsProviderRequest { Count = Math.Min(count ?? int.MaxValue, maxCount), Sorts = allowed }).ToArray();

            // Act
            var page = rows.AsQueryable().Apply(new NTItemsProviderRequest { Count = count, Sorts = asked }, maxCount, sortable).ToArray();

            // Assert
            page.Should().Equal(expected);
        });
    }

    // Lists ignore a negative count, but SQLite reads it as no limit and other databases refuse it, so this checks the query itself.
    [Fact]
    public void AnyCountWithLimits_AsksTheDatabaseForNoMoreThanTheLimit() {
        Gen.Select(Gen.Int, Gen.Int, Gen.Int[1, 1000]).Sample((startIndex, count, maxCount) => {
            // Act
            var query = Array.Empty<Row>().AsQueryable().Apply(new NTItemsProviderRequest { StartIndex = startIndex, Count = count }, maxCount);

            // Assert
            var take = (MethodCallExpression)query.Expression;
            take.Method.Name.Should().Be(nameof(Queryable.Take));
            ((ConstantExpression)take.Arguments[1]).Value.As<int>().Should().BeInRange(0, maxCount);
            if (take.Arguments[0] is MethodCallExpression skip) {
                ((ConstantExpression)skip.Arguments[1]).Value.As<int>().Should().BePositive();
            }
        });
    }

    private sealed record Detail(int Code);

    private sealed record Row(int Id, int Rank, int Size, Detail Detail);
}
