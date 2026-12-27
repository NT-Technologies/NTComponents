namespace NTComponents.Site.Documentation;

/// <summary>
///     A route of the documentation site and the text search engines and link previews show for it.
/// </summary>
/// <param name="Path">The route, starting with a slash.</param>
/// <param name="Description">The plain-text page description.</param>
/// <param name="CanonicalPath">The route that owns the content. It differs from <paramref name="Path" /> when a dependent component's route shows its parent's page.</param>
public sealed record DocumentationPage(string Path, string Description, string CanonicalPath) {
    public DocumentationPage(string path, string description) : this(path, description, path) {
    }
}
