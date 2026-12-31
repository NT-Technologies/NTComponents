using Microsoft.AspNetCore.Components;
using System.Diagnostics.CodeAnalysis;
using System.Text;

using NTComponents.CodeDocumentation;
namespace NTComponents;

/// <summary>
///     A Material 3 aligned text input.
/// </summary>
/// <remarks>
///     Use <see cref="NTInputText" /> for single-line text entry. Choose the most specific <see cref="InputType" /> value
///     so browsers can provide the right keyboard, autofill, validation hints, and built-in behavior for the requested data.
/// </remarks>
[NTDocumentation(
    RenderCompatibility = NTComponentRenderCompatibility.SsrCompatible,
    CompatibilitySummary = "Renders a native text input that posts with the form in static SSR.",
    CompatibilityDetails = "The control emits a named native text input, labels, supporting text, and a character counter updated by the library script. No interactive render mode is required.")]
public partial class NTInputText {

    /// <summary>
    ///     Gets or sets the native text input type.
    /// </summary>
    /// <remarks>
    ///     Use <see cref="TextInputType.Text" /> only for general free text. Prefer <see cref="TextInputType.Email" />,
    ///     <see cref="TextInputType.Tel" />, <see cref="TextInputType.Url" />, or <see cref="TextInputType.Search" /> when
    ///     the field has a more specific purpose.
    /// </remarks>
    [Parameter]
    public TextInputType InputType { get; set; } = TextInputType.Text;

    /// <summary>
    ///     Gets or sets the phone formatting mask used when <see cref="InputType" /> is <see cref="TextInputType.Tel" />.
    /// </summary>
    /// <remarks>
    ///     Use <c>#</c> for digit placeholders and literal characters for country or local formatting, for example
    ///     <c>(###) ###-####</c>, <c>+## #### ######</c>, or <c>+## ## ## ## ##</c>. The mask is ignored for non-tel text
    ///     input types.
    /// </remarks>
    [Parameter]
    public string PhoneMask { get; set; } = "(###) ###-####";

    /// <inheritdoc />
    protected override InputType InputTypeAttribute => InputType switch {
        TextInputType.Text => NTComponents.InputType.Text,
        TextInputType.Email => NTComponents.InputType.Email,
        TextInputType.Password => NTComponents.InputType.Password,
        TextInputType.Tel => NTComponents.InputType.Tel,
        TextInputType.Url => NTComponents.InputType.Url,
        TextInputType.Search => NTComponents.InputType.Search,
        _ => throw new InvalidOperationException($"{InputType} is not a valid value for {nameof(TextInputType)}")
    };

    /// <inheritdoc />
    protected override string? NativeOnInputHandler => ShouldApplyPhoneMask ? "window.NTComponents?.applyPhoneMaskInput?.(this)" : null;

    private bool ShouldApplyPhoneMask => InputType == TextInputType.Tel && !string.IsNullOrWhiteSpace(PhoneMask) && PhoneMask.Contains('#', StringComparison.Ordinal);

    /// <inheritdoc />
    protected override IReadOnlyDictionary<string, object?>? BuildAdditionalInputAttributes() {
        if (!ShouldApplyPhoneMask) {
            return null;
        }

        return new Dictionary<string, object?>(StringComparer.OrdinalIgnoreCase) {
            ["phoneMask"] = PhoneMask
        };
    }

    /// <inheritdoc />
    protected override string? FormatValueAsString(string? value) => ShouldApplyPhoneMask ? ApplyPhoneMask(value, PhoneMask) : value;

    /// <inheritdoc />
    protected override string? FormatFormPostValue() => ShouldApplyPhoneMask ? NormalizePhoneValue(CurrentValue, PhoneMask, isShownText: false) : base.FormatFormPostValue();

    /// <inheritdoc />
    protected override bool UsesSeparateFormPostValue => ShouldApplyPhoneMask;

    /// <inheritdoc />
    protected override bool TryParseValueFromString(string? value, [MaybeNullWhen(false)] out string? result, [NotNullWhen(false)] out string? validationErrorMessage) {
        result = ShouldApplyPhoneMask ? NormalizePhoneValue(value, PhoneMask, isShownText: true) : value;
        validationErrorMessage = null;
        return true;
    }

    private static string? ApplyPhoneMask(string? value, string mask) {
        if (!TryGetMaskDigits(value, mask, isShownText: false, out var digits)) {
            return value;
        }

        if (digits.Length == 0) {
            return string.Empty;
        }

        var builder = new StringBuilder(mask.Length);
        var digitIndex = 0;
        foreach (var character in mask) {
            if (character == '#') {
                if (digitIndex >= digits.Length) {
                    break;
                }

                builder.Append(digits[digitIndex]);
                digitIndex++;
                continue;
            }

            if (digitIndex >= digits.Length && builder.Length > 0) {
                break;
            }

            builder.Append(character);
        }

        return builder.ToString();
    }

    /// <summary>
    ///     Gets the digits of <paramref name="value" />, truncated to the number of digit slots in <paramref name="mask" />.
    /// </summary>
    /// <returns><see langword="false" /> when the value is empty or the mask has no digit slots.</returns>
    private static bool TryGetMaskDigits([NotNullWhen(true)] string? value, string mask, bool isShownText, out string digits) {
        if (string.IsNullOrEmpty(value) || string.IsNullOrWhiteSpace(mask) || !mask.Contains('#', StringComparison.Ordinal)) {
            digits = string.Empty;
            return false;
        }

        var maximumDigits = mask.AsSpan().Count('#');
        digits = GetTypedDigits(value, mask, maximumDigits, isShownText);
        if (digits.Length > maximumDigits) {
            digits = digits[..maximumDigits];
        }

        return true;
    }

    /// <summary>
    ///     Gets the digits of <paramref name="value" /> without those the mask writes itself, such as the 1 of <c>+1 (###) ###-####</c>.
    /// </summary>
    /// <remarks>
    ///     Text from the control already has the mask, while a stored number may not. Keep in step with
    ///     <c>getTypedPhoneDigits</c> in the library script, which only sees text from the control.
    /// </remarks>
    private static string GetTypedDigits(string value, string mask, int maximumDigits, bool isShownText) {
        var fixedParts = mask.Split('#');
        var removedCountryCode = false;
        var searchIndex = 0;
        for (var part = 0; part < fixedParts.Length; part++) {
            var fixedPart = fixedParts[part];
            // Digits alone look the same as typed ones, so they are only recognized at the start of text that has the mask.
            if (!fixedPart.Any(char.IsDigit) || (fixedPart.All(char.IsDigit) && (part > 0 || !isShownText))) {
                continue;
            }

            // One of the part's own characters can be missing. What is left counts while it holds a digit and two
            // other characters: less, such as the -5 of -5-, looks like a typed number.
            var isFirst = part == 0;
            var shortened = fixedPart.Select((_, index) => fixedPart.Remove(index, 1)).Where(text => text.Any(char.IsDigit) && text.Count(character => !char.IsDigit(character)) >= 2);
            var shown = shortened.Prepend(fixedPart).FirstOrDefault(text => isFirst ? value.StartsWith(text, StringComparison.Ordinal) : value.IndexOf(text, searchIndex, StringComparison.Ordinal) >= 0);
            if (shown is not null) {
                searchIndex = value.IndexOf(shown, searchIndex, StringComparison.Ordinal);
                value = value.Remove(searchIndex, shown.Length);
                removedCountryCode |= isFirst;
            }
        }

        var digits = string.Concat(value.Where(char.IsDigit));
        var countryCode = string.Concat(fixedParts[0].Where(char.IsDigit));
        // A pasted or autofilled number can have the country code without the rest of the mask, such as +15551234567.
        var hasCountryCode = !removedCountryCode && digits.StartsWith(countryCode, StringComparison.Ordinal) && (digits.Length > maximumDigits || (value.TrimStart().StartsWith('+') && fixedParts[0].Contains('+')));
        return hasCountryCode ? digits[countryCode.Length..] : digits;
    }

    private static int GetPhoneCountryCodeDigitCount(string mask) {
        var trimmedMask = mask.TrimStart();
        if (!trimmedMask.StartsWith('+')) {
            return 0;
        }

        var digitCount = 0;
        foreach (var character in trimmedMask[1..]) {
            if (character != '#') {
                break;
            }

            digitCount++;
        }

        return digitCount;
    }

    private static string? NormalizePhoneValue(string? value, string mask, bool isShownText) {
        if (!TryGetMaskDigits(value, mask, isShownText, out var digits)) {
            return value;
        }

        if (digits.Length == 0) {
            return string.Empty;
        }

        var countryCodeDigitCount = GetPhoneCountryCodeDigitCount(mask);
        return countryCodeDigitCount > 0 && digits.Length > countryCodeDigitCount
            ? $"{digits[..countryCodeDigitCount]} {digits[countryCodeDigitCount..]}"
            : digits;
    }
}
