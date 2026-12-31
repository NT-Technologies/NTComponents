using NTComponents.PropertyTests.Support;

namespace NTComponents.PropertyTests.Toast;

public class NTToast_PropertyTests {
    [Fact]
    public void AnyQueuedText_ReachesTheScriptUnchangedAndCannotEndIt() {
        Gen.Select(ScriptText.Any, ScriptText.Any).Sample((title, message) => {
            // Arrange
            using var context = new BunitContext();

            // Act
            var script = context.Render(NTToast.RenderQueueScript(new NTToastQueueScriptOptions { Title = title, Message = message })).Markup;

            // Assert
            var body = script["<script>".Length..^"</script>".Length];
            body.Should().NotContain("<");
            ScriptText.Property(body, "title").Should().Be(title);
            if (message.Length > 0) {
                ScriptText.Property(body, "message").Should().Be(message);
            }
        });
    }
}
