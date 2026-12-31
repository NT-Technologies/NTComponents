using System.Globalization;

namespace NTComponents;

/// <summary>
///     Formats values for a form post, which the server reads as invariant text whatever the user's culture.
/// </summary>
internal static class FormPostValue {

    /// <summary>
    ///     Formats <paramref name="value" /> so the server, or the component that wrote it, can read it back unchanged.
    /// </summary>
    public static string Format<T>(T value) => value switch {
        null => string.Empty,
        // The default format of a time drops its seconds.
        TimeOnly time => time.ToString("HH:mm:ss.FFFFFFF", CultureInfo.InvariantCulture),
        IFormattable formattable => formattable.ToString(null, CultureInfo.InvariantCulture),
        _ => value.ToString() ?? string.Empty
    };
}
