using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Forms;
using Microsoft.AspNetCore.Components.Web;
using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using System.Text.RegularExpressions;

using NTComponents.CodeDocumentation;
namespace NTComponents;

/// <summary>
///     A Material 3 aligned native date/time input.
/// </summary>
/// <typeparam name="DateTimeType">The date/time value type.</typeparam>
[NTDocumentation(
    RenderCompatibility = NTComponentRenderCompatibility.SsrCompatible,
    CompatibilitySummary = "Renders native date and time input markup and adds the custom picker with its script.",
    CompatibilityDetails = "Static SSR emits a named native input with date/time attributes that posts with the form. With the custom picker and a custom Format, a named hidden field posts the date in ISO form instead. The custom picker popover comes from the component's page script, which runs without an interactive render mode.")]
public partial class NTInputDateTime<DateTimeType> {

    private const string JsModulePath = "./_content/NTComponents/Form/NTInputDateTime.razor.js";
    private static readonly CultureInfo _dayFirstCulture = CreateDayFirstCulture();
    private static readonly Type _underlyingDateTimeType = Nullable.GetUnderlyingType(typeof(DateTimeType)) ?? typeof(DateTimeType);

    private IReadOnlyDictionary<string, object?>? _additionalInputAttributes;
    private string? _additionalInputAttributesFormat;
    private string? _additionalInputAttributesPickerId;
    private string? _additionalInputAttributesPickerMode;
    private bool _additionalInputAttributesCustomPicker;
    private DateTimeInputMetadata _metadata = default!;
    private bool _metadataMonthOnly;
    private bool _metadataResolved;
    private string _effectiveFormat = string.Empty;
    private NTIcon? _filledPickerIcon;
    private string? _filledPickerIconName;
    private NTColor? _filledPickerIconColor;
    private IconSize _filledPickerIconSize;
    private RenderFragment? _filledPickerIconTooltip;
    private NTIcon _resolvedPickerTriggerIcon = MaterialIcon.CalendarMonth;
    private string _pickerClass = string.Empty;
    private string _pickerHeadlineId = string.Empty;
    private string _pickerId = string.Empty;
    private bool _preserveNativeEditingBuffer;
    private bool _nativeInputFocused;
    private string? _nativeEditingText;
    private string _rootClass = "nt-input-date-time nt-input-date-time-standard";

    private string RootClass => AppendFieldCssClass(_rootClass);

    /// <summary>
    ///     Gets or sets a value indicating whether the Material 3 aligned custom picker should be rendered.
    /// </summary>
    /// <remarks>
    ///     When enabled, the native input still binds the value while the custom picker provides the docked or modal visual
    ///     interaction. The input posts the value too, unless <see cref="Format" /> is a custom one: then a hidden field posts the
    ///     date in ISO form. On small screens and down, the picker is presented as a centered modal dialog.
    ///     Selections write to the field immediately: date and month pickers close after a pick, date-time and time
    ///     pickers stay open for further edits, and Cancel restores the value the field had when the picker opened.
    /// </remarks>
    [Parameter]
    public bool EnableCustomPicker { get; set; }

    /// <summary>
    ///     Gets or sets the format string used to display the date/time value.
    /// </summary>
    [Parameter]
    public string? Format { get; set; }

    /// <summary>
    ///     Gets or sets a value indicating whether <see cref="DateOnly" /> should render as a month input.
    /// </summary>
    [Parameter]
    public bool MonthOnly { get; set; }

    /// <summary>
    ///     Gets or sets the icon used by the custom picker trigger.
    /// </summary>
    [Parameter]
    public NTIcon? PickerTriggerIcon { get; set; }

    /// <summary>
    ///     Gets the resolved legacy input type.
    /// </summary>
    public InputType Type => _metadata.Type;

    /// <inheritdoc />
    protected override InputType InputTypeAttribute => EnableCustomPicker && !UsesNativeInputFormat() ? InputType.Text : _metadata.Type;

    /// <inheritdoc />
    private protected override string BadInputMessage => $"The {DisplayName ?? FieldIdentifier.FieldName} field must be a valid {_metadata.PickerHeadline.ToLowerInvariant()}.";

    /// <inheritdoc />
    /// <remarks>
    ///     The server reads a posted date as invariant text, so text in a custom format, such as 05/03/2026 for 5 March, posts
    ///     through a hidden value that the picker script keeps in sync.
    /// </remarks>
    protected override bool UsesSeparateFormPostValue => InputTypeAttribute == InputType.Text;

    /// <inheritdoc />
    protected override string? FormatFormPostValue() => FormatValue(CurrentValue, _underlyingDateTimeType == typeof(DateTimeOffset) ? $"{_metadata.DefaultFormat}zzz" : _metadata.DefaultFormat);

    /// <inheritdoc />
    protected override string? FallbackPlaceholder => EnableCustomPicker ? _effectiveFormat : null;

    /// <inheritdoc />
    protected override IReadOnlyDictionary<string, object?>? BuildAdditionalInputAttributes() {
        var pickerId = BuildPickerId();
        if (_additionalInputAttributes is not null
            && _additionalInputAttributesCustomPicker == EnableCustomPicker
            && _additionalInputAttributesFormat == _effectiveFormat
            && _additionalInputAttributesPickerId == pickerId
            && _additionalInputAttributesPickerMode == _metadata.PickerMode) {
            return _additionalInputAttributes;
        }

        var attributes = new Dictionary<string, object?>(StringComparer.OrdinalIgnoreCase) {
            ["format"] = _effectiveFormat
        };
        if (EnableCustomPicker) {
            attributes["data-nt-dtp-input"] = "true";
            attributes["data-nt-dtp-target"] = pickerId;
            attributes["data-nt-dtp-mode"] = _metadata.PickerMode;
            attributes["data-nt-dtp-open-on-focus"] = "true";
        }
        else {
            attributes["data-nt-dtp-native-input"] = "true";
            attributes["onfocus"] = EventCallback.Factory.Create<FocusEventArgs>(this, OnNativeInputFocusAsync);
        }

        _additionalInputAttributes = attributes;
        _additionalInputAttributesCustomPicker = EnableCustomPicker;
        _additionalInputAttributesFormat = _effectiveFormat;
        _additionalInputAttributesPickerId = pickerId;
        _additionalInputAttributesPickerMode = _metadata.PickerMode;
        return _additionalInputAttributes;
    }

    /// <inheritdoc />
    protected override string? FormatValueAsString(DateTimeType? value) => _nativeEditingText ?? FormatValue(value, ValueFormat);

    private static string FormatValue(DateTimeType? value, string format) => value is IFormattable formattable ? formattable.ToString(format, CultureInfo.InvariantCulture) : string.Empty;

    /// <inheritdoc />
    protected override void OnParametersSet() {
        ResolveMetadata();
        _effectiveFormat = string.IsNullOrWhiteSpace(Format) ? _metadata.DefaultFormat : Format;
        base.OnParametersSet();
        CachePickerState();
    }

    /// <inheritdoc />
    protected override async Task OnInputAsync(string? newValue) {
        // A half-typed segment makes the native control report an empty value. Render the reported text until blur so a
        // render with an outdated parent value cannot write to the focused control and discard that segment.
        _nativeEditingText = _nativeInputFocused ? newValue ?? string.Empty : null;

        if (InputTypeAttribute == InputType.Text || string.IsNullOrEmpty(newValue) || !TryConvertValue(newValue, out var parsedValue)) {
            // The empty text rendered here already matches the control, and an error on submit must show while it has focus.
            _preserveNativeEditingBuffer = false;
            await base.OnInputAsync(newValue);
            return;
        }

        // Native date/time controls can emit a valid intermediate value while the user is still editing a segment.
        // Keep the model current, but do not let form or validation renders write into the focused native control and
        // discard the browser's editing buffer. The blur event releases one final render with the settled value.
        _preserveNativeEditingBuffer = _nativeInputFocused;
        Value = parsedValue;

        // Clear any earlier parse failure before awaiting the parent. Callbacks for quick edits overlap and can resume in
        // any order, so writing this value after the await could send an older value back to the parent.
        CurrentValueAsString = newValue;
        await ValueChanged.InvokeAsync(parsedValue);
        EditContext?.NotifyFieldChanged(FieldIdentifier);
        await BindAfterInputAsync();
    }

    /// <inheritdoc />
    protected override async Task OnBlurAsync(FocusEventArgs args) {
        _nativeInputFocused = false;
        _preserveNativeEditingBuffer = false;
        _nativeEditingText = null;
        if (CurrentValue is not null) {
            // The parent kept a date, so this render writes it over the half-typed one.
            ClearBadInput();
        }

        await base.OnBlurAsync(args);
    }

    /// <inheritdoc />
    protected override bool ShouldRender() => !_preserveNativeEditingBuffer && base.ShouldRender();

    /// <inheritdoc />
    protected override bool TryParseValueFromString(string? value, [MaybeNullWhen(false)] out DateTimeType result, [NotNullWhen(false)] out string? validationErrorMessage) {
        if (TryConvertValue(value, out result)) {
            validationErrorMessage = null;
            return true;
        }

        validationErrorMessage = $"Enter a value in the format {_effectiveFormat}.";
        return false;
    }

    private bool TryConvertValue(string? value, out DateTimeType result) {
        if (TryConvertExactValue(value, out result)) {
            return true;
        }

        // Text that only resembles the format, such as 5/3/2026 for dd/MM/yyyy, still has its day and month in that order.
        // Weekday names and quoted or escaped text can also hold a d before the month.
        var dateParts = Regex.Replace(ValueFormat, """d{3,}|'[^']*'|"[^"]*"|\\.""", string.Empty);
        var dayIndex = dateParts.IndexOf('d', StringComparison.Ordinal);
        var culture = dayIndex >= 0 && dayIndex < dateParts.IndexOf('M', StringComparison.Ordinal) ? _dayFirstCulture : CultureInfo.InvariantCulture;
        object? parsedValue;
        bool converted;
        if (typeof(DateTimeType) == typeof(DateTime)) {
            converted = BindConverter.TryConvertTo(value, culture, out DateTime parsed);
            parsedValue = parsed;
        }
        else if (typeof(DateTimeType) == typeof(DateTime?)) {
            converted = BindConverter.TryConvertTo(value, culture, out DateTime? parsed);
            parsedValue = parsed;
        }
        else if (typeof(DateTimeType) == typeof(DateTimeOffset)) {
            converted = BindConverter.TryConvertTo(value, culture, out DateTimeOffset parsed);
            parsedValue = parsed;
        }
        else if (typeof(DateTimeType) == typeof(DateTimeOffset?)) {
            converted = BindConverter.TryConvertTo(value, culture, out DateTimeOffset? parsed);
            parsedValue = parsed;
        }
        else if (typeof(DateTimeType) == typeof(DateOnly)) {
            converted = BindConverter.TryConvertTo(value, culture, out DateOnly parsed);
            parsedValue = parsed;
        }
        else if (typeof(DateTimeType) == typeof(DateOnly?)) {
            converted = BindConverter.TryConvertTo(value, culture, out DateOnly? parsed);
            parsedValue = parsed;
        }
        else if (typeof(DateTimeType) == typeof(TimeOnly)) {
            converted = BindConverter.TryConvertTo(value, culture, out TimeOnly parsed);
            parsedValue = parsed;
        }
        else if (typeof(DateTimeType) == typeof(TimeOnly?)) {
            converted = BindConverter.TryConvertTo(value, culture, out TimeOnly? parsed);
            parsedValue = parsed;
        }
        else {
            result = default!;
            return false;
        }

        result = converted ? (DateTimeType)parsedValue! : default!;
        return converted;
    }

    private bool TryConvertExactValue(string? value, out DateTimeType result) {
        var type = _underlyingDateTimeType;
        var culture = CultureInfo.InvariantCulture;
        object? parsedValue = type == typeof(DateTime) && DateTime.TryParseExact(value, ValueFormat, culture, DateTimeStyles.None, out var dateTime) ? dateTime
            : type == typeof(DateTimeOffset) && DateTimeOffset.TryParseExact(value, ValueFormat, culture, DateTimeStyles.None, out var dateTimeOffset) ? dateTimeOffset
            : type == typeof(DateOnly) && DateOnly.TryParseExact(value, ValueFormat, culture, DateTimeStyles.None, out var date) ? date
            : type == typeof(TimeOnly) && TimeOnly.TryParseExact(value, ValueFormat, culture, DateTimeStyles.None, out var time) ? time
            : null;

        result = parsedValue is null ? default! : (DateTimeType)parsedValue;
        return parsedValue is not null;
    }

    private static CultureInfo CreateDayFirstCulture() {
        var culture = (CultureInfo)CultureInfo.InvariantCulture.Clone();
        culture.DateTimeFormat.ShortDatePattern = "dd/MM/yyyy";
        return CultureInfo.ReadOnly(culture);
    }

    private bool IsPickerTriggerDisabled => Disabled ?? Form?.Disabled ?? false;

    private Task OnNativeInputFocusAsync(FocusEventArgs _) {
        _nativeInputFocused = true;
        return Task.CompletedTask;
    }

    private string ValueFormat => EnableCustomPicker || UsesNativeInputFormat() ? _effectiveFormat : _metadata.DefaultFormat;

    private string BuildPickerId() => $"{EffectiveInputId}-picker";

    private bool UsesNativeInputFormat() => _metadata.Type switch {
        InputType.Date => _effectiveFormat == "yyyy-MM-dd",
        InputType.DateTime => _effectiveFormat is "yyyy-MM-ddTHH:mm" or "yyyy-MM-ddTHH:mm:ss",
        InputType.Month => _effectiveFormat == "yyyy-MM",
        InputType.Time => _effectiveFormat is "HH:mm" or "HH:mm:ss",
        _ => false
    };

    private void CachePickerState() {
        _pickerId = BuildPickerId();
        _pickerHeadlineId = $"{_pickerId}-headline";
        _pickerClass = $"nt-dtp-overlay nt-dtp-mode-{_metadata.PickerMode}";
        _rootClass = BuildRootClass(Density ?? Form?.Density ?? NTFormDensity.Standard);
        _resolvedPickerTriggerIcon = ResolvePickerTriggerIcon();
    }

    private string BuildRootClass(NTFormDensity density) {
        var densityClass = density switch {
            NTFormDensity.Comfortable => "nt-input-date-time-comfortable",
            NTFormDensity.Dense => "nt-input-date-time-dense",
            _ => "nt-input-date-time-standard"
        };

        var pickerClass = EnableCustomPicker ? "nt-input-date-time-custom-picker" : "nt-input-date-time-native-picker";
        return $"nt-input-date-time {pickerClass} {densityClass}";
    }

    private void ResolveMetadata() {
        var monthOnly = _underlyingDateTimeType == typeof(DateOnly) && MonthOnly;
        if (_metadataResolved && _metadataMonthOnly == monthOnly) {
            return;
        }

        _metadata = CreateMetadata(monthOnly);
        _metadataMonthOnly = monthOnly;
        _metadataResolved = true;
    }

    private static DateTimeInputMetadata CreateMetadata(bool monthOnly) {
        if (_underlyingDateTimeType == typeof(DateTime) || _underlyingDateTimeType == typeof(DateTimeOffset)) {
            return new DateTimeInputMetadata(InputType.DateTime, "yyyy-MM-ddTHH:mm:ss", "datetime", "Date and time", "Select date and time", "Open date and time picker", MaterialIcon.CalendarMonth);
        }

        if (_underlyingDateTimeType == typeof(TimeOnly)) {
            return new DateTimeInputMetadata(InputType.Time, "HH:mm:ss", "time", "Time", "Select time", "Open time picker", MaterialIcon.Schedule);
        }

        if (_underlyingDateTimeType == typeof(DateOnly)) {
            return monthOnly
                ? new DateTimeInputMetadata(InputType.Month, "yyyy-MM", "month", "Month", "Select month", "Open month picker", MaterialIcon.CalendarMonth)
                : new DateTimeInputMetadata(InputType.Date, "yyyy-MM-dd", "date", "Date", "Select date", "Open date picker", MaterialIcon.CalendarMonth);
        }

        throw new InvalidOperationException($"The type '{typeof(DateTimeType)}' is not a supported DateTime type.");
    }

    private NTIcon ResolvePickerTriggerIcon() {
        var pickerIcon = PickerTriggerIcon ?? _metadata.DefaultPickerIcon;
        if (pickerIcon is not MaterialIcon materialIcon) {
            return pickerIcon;
        }

        if (_filledPickerIcon is not null
            && string.Equals(_filledPickerIconName, materialIcon.Icon, StringComparison.Ordinal)
            && _filledPickerIconColor == materialIcon.Color
            && _filledPickerIconSize == materialIcon.Size
            && ReferenceEquals(_filledPickerIconTooltip, materialIcon.Tooltip)) {
            return _filledPickerIcon;
        }

        _filledPickerIcon = new MaterialIcon(materialIcon.Icon) {
            Appearance = IconAppearance.Filled,
            Color = materialIcon.Color,
            Size = materialIcon.Size,
            Tooltip = materialIcon.Tooltip
        };
        _filledPickerIconName = materialIcon.Icon;
        _filledPickerIconColor = materialIcon.Color;
        _filledPickerIconSize = materialIcon.Size;
        _filledPickerIconTooltip = materialIcon.Tooltip;
        return _filledPickerIcon;
    }

    private sealed record DateTimeInputMetadata(InputType Type, string DefaultFormat, string PickerMode, string PickerHeadline, string PickerSupportingLabel, string PickerTriggerAriaLabel, NTIcon DefaultPickerIcon);

}
