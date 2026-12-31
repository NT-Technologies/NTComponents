using Microsoft.JSInterop;
using NTComponents.Storage;

namespace NTComponents.PropertyTests.Storage;

public class StorageService_PropertyTests {
    // Text that is also JSON, text that starts like JSON, and any other text
    private static readonly Gen<string> _text = Gen.OneOf(Gen.OneOf("", " ", "null", "123", "true", "[1]", "{}", "\"quoted\"", "{\"a\":", "'", "é"), Gen.String);

    [Fact]
    public void AnyStoredValue_ReadsBackUnchanged() {
        Gen.Select(_text, Gen.Char, Gen.Long, Gen.ULong, Gen.Decimal, Gen.Double[-1e300, 1e300], Gen.Single[-1e30f, 1e30f]).Sample((text, character, signed, unsigned, amount, number, single) => {
            ReadsBack(text);
            ReadsBack(character);
            ReadsBack(signed);
            ReadsBack(unsigned);
            ReadsBack(amount);
            ReadsBack(number);
            ReadsBack(single);
        });
    }

    // Other scripts write to browser storage too, so its text can be anything.
    [Fact]
    public void AnyTextInTheBrowser_ReadsAsTextOrNothing() {
        _text.Sample(text => {
            // Arrange
            var storage = new LocalStorageService(new BrowserStorage { ["key"] = text });

            // Act
            var read = () => storage.GetItemAsStringAsync("key").AsTask().GetAwaiter().GetResult();

            // Assert
            read.Should().NotThrow();
        });
    }

    [Fact]
    public void AnyStoredText_ReadsBackUnchanged() {
        _text.Sample(text => {
            // Arrange
            var storage = new LocalStorageService(new BrowserStorage());

            // Act
            storage.SetItemAsStringAsync("key", text).AsTask().GetAwaiter().GetResult();

            // Assert
            storage.GetItemAsStringAsync("key").AsTask().GetAwaiter().GetResult().Should().Be(text);
        });
    }

    private static void ReadsBack<T>(T value) {
        // Arrange
        var storage = new LocalStorageService(new BrowserStorage());

        // Act
        storage.SetItemAsync("key", value).AsTask().GetAwaiter().GetResult();

        // Assert
        storage.GetItemAsync<T>("key").AsTask().GetAwaiter().GetResult().Should().Be(value);
    }

    /// <summary>The browser's localStorage: it holds text by key.</summary>
    private sealed class BrowserStorage : Dictionary<string, string>, IJSRuntime {
        public ValueTask<TValue> InvokeAsync<TValue>(string identifier, object?[]? args) => InvokeAsync<TValue>(identifier, CancellationToken.None, args);

        public ValueTask<TValue> InvokeAsync<TValue>(string identifier, CancellationToken cancellationToken, object?[]? args) {
            object? result = null;
            switch (identifier) {
                case "localStorage.getItem":
                    result = this.GetValueOrDefault((string)args![0]!);
                    break;
                case "localStorage.setItem":
                    this[(string)args![0]!] = (string)args[1]!;
                    break;
                default:
                    throw new InvalidOperationException($"Unexpected call to {identifier}.");
            }

            return ValueTask.FromResult((TValue)result!);
        }
    }
}
