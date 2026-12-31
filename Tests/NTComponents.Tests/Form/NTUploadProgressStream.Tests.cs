namespace NTComponents.Tests.Form;

public class NTUploadProgressStream_Tests {
    [Fact]
    public async Task ReadIntoAnEmptyBuffer_DoesNotCompleteTheUpload() {
        // Arrange
        var completions = 0;
        await using var stream = new NTUploadProgressStream(new MemoryStream([1, 2, 3]), _ => Task.CompletedTask, () => {
            completions++;
            return Task.CompletedTask;
        });

        // Act
        _ = await stream.ReadAsync(Memory<byte>.Empty, Xunit.TestContext.Current.CancellationToken);

        // Assert
        completions.Should().Be(0);
    }
}
