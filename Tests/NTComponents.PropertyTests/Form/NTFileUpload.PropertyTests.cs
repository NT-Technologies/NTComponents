using Microsoft.AspNetCore.Components.Forms;
using NTComponents.PropertyTests.Support;

namespace NTComponents.PropertyTests.Form;

public class NTFileUpload_PropertyTests {
    private const int MaximumFileCount = 3;
    private const int MaximumFileSize = 4;

    // Few names and sizes, so different folders can hold files that look the same
    private static readonly Gen<(string Name, int Size)[]> _files = Gen.Select(Gen.OneOf("a.txt", "b.txt"), Gen.Int[0, 5]).Array[1, 5];

    [Fact]
    public void AnyFiles_AreAllBoundOrAllRejected() => _files.Sample(files => {
        // Arrange
        var errors = 0;
        using var field = new BoundField<NTFileUpload, IReadOnlyList<IBrowserFile>?>(null, parameters => parameters
            .Add(upload => upload.MaximumFileCount, MaximumFileCount)
            .Add(upload => upload.MaximumFileSize, MaximumFileSize)
            .Add(upload => upload.OnFileError, _ => errors++));
        field.Cut.FindComponent<InputFile>().UploadFiles(InputFileContent.CreateFromText("x", "chosen before.txt"));

        // Act
        field.Cut.FindComponent<InputFile>().UploadFiles([.. files.Select(file => InputFileContent.CreateFromText(new string('x', file.Size), file.Name, DateTimeOffset.UnixEpoch))]);

        // Assert
        if (files.Length <= MaximumFileCount && files.All(file => file.Size <= MaximumFileSize)) {
            field.Value!.Select(file => (file.Name, (int)file.Size)).Should().Equal(files);
            field.Cut.FindAll(".nt-file-upload-name").Select(name => name.TextContent).Should().Equal(files.Select(file => file.Name));
            errors.Should().Be(0);
        }
        else {
            field.Value.Should().BeNull();
            errors.Should().Be(1);
        }
    });
}
