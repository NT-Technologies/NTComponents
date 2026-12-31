namespace LiveTest.Client.Internal;

/// <summary>
///     Backs the static SSR form whose fields show text the server would read as another value.
/// </summary>
public class SsrFormattedValuesFormModel {

    public DateOnly? Date { get; set; }

    public TimeOnly? Time { get; set; }
}
