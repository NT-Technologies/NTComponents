namespace NTComponents.PropertyTests.Form;

public class NTUploadProgressStream_PropertyTests {
    // Which read overload to use, and how many bytes to ask for. Some reads ask for none, and the last always asks for one or more.
    private static readonly Gen<(int Overload, int Count)[]> _reads = Gen.Select(Gen.Select(Gen.Int[0, 3], Gen.OneOf(Gen.Const(0), Gen.Int[1, 40])).Array[0, 9], Gen.Select(Gen.Int[0, 3], Gen.Int[1, 40]), (reads, last) => ((int, int)[])[.. reads, last]);

    [Fact]
    public void AnyReads_ReturnTheFileReportEveryByteAndCompleteOnceAtTheEnd() => Gen.Select(Gen.Byte.Array[0, 100], _reads).Sample((file, reads) => {
        // Arrange
        var reported = 0;
        var completions = 0;
        using var stream = new NTUploadProgressStream(new MemoryStream(file), count => {
            completions.Should().Be(0, "no byte may follow the completion");
            reported += count;
            return Task.CompletedTask;
        }, () => {
            completions++;
            reported.Should().Be(file.Length);
            return Task.CompletedTask;
        });
        var received = new List<byte>();

        // Act: repeat the reads until two of them find the end
        for (int index = 0, ends = 0; ends < 2; index++) {
            var (overload, count) = reads[index % reads.Length];
            var buffer = new byte[count];
            var read = overload switch {
                0 => stream.Read(buffer, 0, count),
                1 => stream.Read(buffer.AsSpan()),
                2 => stream.ReadAsync(buffer, 0, count, CancellationToken.None).GetAwaiter().GetResult(),
                _ => stream.ReadAsync(buffer.AsMemory(), CancellationToken.None).AsTask().GetAwaiter().GetResult()
            };
            received.AddRange(buffer.Take(read));
            if (read == 0 && count > 0) {
                ends++;
            }
        }

        // Assert
        received.Should().Equal(file);
        reported.Should().Be(file.Length);
        completions.Should().Be(1);
    });
}
