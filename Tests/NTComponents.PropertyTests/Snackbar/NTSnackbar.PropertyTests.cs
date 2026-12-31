using NTComponents.PropertyTests.Support;

namespace NTComponents.PropertyTests.Snackbar;

public class NTSnackbar_PropertyTests {
    [Fact]
    public void AnyQueuedText_ReachesTheScriptUnchangedAndCannotEndIt() {
        Gen.Select(ScriptText.Any, ScriptText.Any).Sample((message, actionLabel) => {
            // Arrange
            using var context = new BunitContext();

            // Act
            var script = context.Render(NTSnackbar.RenderQueueScript(new NTSnackbarQueueScriptOptions { Message = message, ActionLabel = actionLabel })).Markup;

            // Assert
            var body = script["<script>".Length..^"</script>".Length];
            body.Should().NotContain("<");
            ScriptText.Property(body, "message").Should().Be(message);
            if (actionLabel.Length > 0) {
                ScriptText.Property(body, "actionLabel").Should().Be(actionLabel);
            }
        });
    }
}
