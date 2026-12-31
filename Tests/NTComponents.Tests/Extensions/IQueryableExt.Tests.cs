using NTComponents.Extensions;
using NTComponents.Virtualization;

namespace NTComponents.Tests.Extensions;

/// <summary>
///     Unit tests for <see cref="IQueryableExt" />.
/// </summary>
public class IQueryableExt_Tests {

    private readonly List<TestItem> _testItems = [
        new() { Id = 1, Name = "Alice", Age = 30, Score = 85.5m, CreatedDate = new DateTime(2023, 1, 15) },
        new() { Id = 2, Name = "Bob", Age = 25, Score = 92.0m, CreatedDate = new DateTime(2023, 2, 20) },
        new() { Id = 3, Name = "Charlie", Age = 35, Score = 78.5m, CreatedDate = new DateTime(2023, 3, 10) },
        new() { Id = 4, Name = "David", Age = 28, Score = 88.0m, CreatedDate = new DateTime(2023, 4, 5) },
        new() { Id = 5, Name = "Eve", Age = 32, Score = 95.5m, CreatedDate = new DateTime(2023, 5, 25) },
        new() { Id = 6, Name = "Frank", Age = 27, Score = 81.0m, CreatedDate = new DateTime(2023, 6, 30) },
        new() { Id = 7, Name = "Grace", Age = 29, Score = 89.5m, CreatedDate = new DateTime(2023, 7, 12) },
        new() { Id = 8, Name = "Henry", Age = 33, Score = 76.0m, CreatedDate = new DateTime(2023, 8, 18) },
        new() { Id = 9, Name = "Ivy", Age = 26, Score = 93.5m, CreatedDate = new DateTime(2023, 9, 22) },
        new() { Id = 10, Name = "Jack", Age = 31, Score = 87.0m, CreatedDate = new DateTime(2023, 10, 8) }
    ];

    [Fact]
    public void Apply_WithMultipleSorts_AppliesAllSortsInOrder() {
        // Arrange Add items with duplicate ages for secondary sort testing
        var items = new List<TestItem>(_testItems)
        {
            new() { Id = 11, Name = "Kate", Age = 30, Score = 90.0m, CreatedDate = new DateTime(2023, 11, 1) },
            new() { Id = 12, Name = "Leo", Age = 25, Score = 85.0m, CreatedDate = new DateTime(2023, 12, 1) }
        };
        var query = items.AsQueryable();
        var request = new NTItemsProviderRequest {
            StartIndex = 0,
            Count = 5,
            Sorts = [
                $"{nameof(TestItem.Age)},Ascending",
                $"{nameof(TestItem.Score)},Descending"
            ]
        };

        // Act
        var result = query.Apply(request).ToList();

        // Assert
        result.Should().HaveCount(5);
        // First by Age ascending, then by Score descending within same age
        result[0].Age.Should().Be(25); // Bob (92.0) or Leo (85.0)
        result[0].Name.Should().Be("Bob"); // Bob has higher score
        result[1].Age.Should().Be(25);
        result[1].Name.Should().Be("Leo");
        result[2].Age.Should().Be(26); // Ivy
        result[3].Age.Should().Be(27); // Frank
        result[4].Age.Should().Be(28); // David
    }

    [Fact]
    public void Apply_WithNullSortOnProperties_SkipsSorting() {
        // Arrange
        var query = _testItems.AsQueryable();
        var request = new NTItemsProviderRequest {
            StartIndex = 0,
            Count = 3,
            Sorts = null!
        };

        // Act
        var result = query.Apply(request).ToList();

        // Assert
        result.Should().HaveCount(3);
        // Should maintain original order
        result[0].Id.Should().Be(1);
        result[1].Id.Should().Be(2);
        result[2].Id.Should().Be(3);
    }

    [Fact]
    public void Apply_PreservesQueryableType_AllowingFurtherChaining() {
        // Arrange
        var query = _testItems.AsQueryable();
        var request = new NTItemsProviderRequest {
            StartIndex = 0,
            Count = 5
        };

        // Act
        var result = query.Apply(request);

        // Assert
        result.Should().BeAssignableTo<IQueryable<TestItem>>();
        // Further operations can be chained
        var furtherFiltered = result.Where(x => x.Age > 28).ToList();
        furtherFiltered.Should().HaveCount(3); // Alice(30), Eve(32), and Charlie(35)
    }

    /// <summary>
    ///     Test model for IQueryableExt tests.
    /// </summary>
    private class TestItem {
        public int Age { get; set; }
        public DateTime CreatedDate { get; set; }
        public int Id { get; set; }
        public string Name { get; set; } = string.Empty;
        public decimal Score { get; set; }
    }
}
