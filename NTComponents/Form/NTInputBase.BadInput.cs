using Microsoft.AspNetCore.Components.Forms;
using System.Globalization;

namespace NTComponents;

public abstract partial class NTInputBase<TValue> {
    private BadInputState? _badInput;

    /// <summary>
    ///     Gets the validation message shown when the control holds text the browser cannot read, such as <c>60-</c>.
    /// </summary>
    private protected virtual string BadInputMessage => string.Format(CultureInfo.InvariantCulture, "The {0} field must be a valid value.", DisplayName ?? FieldIdentifier.FieldName);

    /// <summary>
    ///     Gets a value indicating whether the unreadable text was already bound as an empty value. Rendering anything but an
    ///     empty value then would erase the text.
    /// </summary>
    private protected bool IsBadInputBound => _badInput?.IsBound == true;

    /// <inheritdoc />
    private protected override string? InputErrorText => _badInput?.ShownMessage;

    /// <summary>
    ///     Gets the <c>ntbadinput</c> handler, or null when the browser has no unreadable text to report. A type that cannot be
    ///     null needs none, because the empty value the browser reports instead already fails to parse.
    /// </summary>
    private Action? BadInputHandler => default(TValue) is null && InputTypeAttribute is InputType.Number or InputType.Date or InputType.DateTime or InputType.Month or InputType.Time or InputType.Week
        ? (_badInput ??= new BadInputState(this)).BadInputHandler
        : null;

    /// <summary>
    ///     Gets the <c>ntreadableinput</c> handler, raised once the text is readable or gone again.
    /// </summary>
    private Action? ReadableInputHandler => _badInput?.ReadableInputHandler;

    /// <summary>
    ///     Forgets unreadable text and its message, for when a render replaces the text in the control.
    /// </summary>
    private protected void ClearBadInput() => _badInput?.Clear();

    /// <inheritdoc />
    protected override void Dispose(bool disposing) {
        base.Dispose(disposing);
        if (disposing) {
            _badInput?.Detach();
        }
    }

    /// <summary>
    ///     Tracks text the browser reports as an empty value because it cannot read it, and shows a message for it on blur or
    ///     when the form validates, so half-typed text is not an error while typing.
    /// </summary>
    /// <remarks>
    ///     This is not the component, so handling its events does not render it. Such a render would write the bound value to the
    ///     control and erase the text.
    /// </remarks>
    private sealed class BadInputState {
        private readonly NTInputBase<TValue> _input;
        private bool _hasBadInput;
        private ValidationMessageStore? _messages;
        private TValue? _value;

        public BadInputState(NTInputBase<TValue> input) {
            _input = input;
            BadInputHandler = OnBadInput;
            ReadableInputHandler = Clear;
        }

        public Action BadInputHandler { get; }

        public bool IsBound { get; private set; }

        public Action ReadableInputHandler { get; }

        public string? ShownMessage { get; private set; }

        public void Clear() {
            _hasBadInput = false;
            IsBound = false;
            Hide();
        }

        public void Hide() {
            if (ShownMessage is not null) {
                ShownMessage = null;
                _messages!.Clear();
                _input.EditContext.NotifyValidationStateChanged();
            }
        }

        public void Detach() {
            if (_messages is not null) {
                _input.EditContext.OnValidationRequested -= OnValidationRequested;
                Hide();
            }
        }

        public void OnInput(string? newValue) => IsBound = _hasBadInput && string.IsNullOrEmpty(newValue);

        public void OnParametersSet() {
            // A parent can render its old value once more before it renders the empty value it was given, so only a value
            // that differs from the last one received means the parent replaced the text.
            if (!_hasBadInput || EqualityComparer<TValue>.Default.Equals(_input.Value, _value)) {
                return;
            }

            if (IsBound && _input.Value is null) {
                _value = default;
                return;
            }

            Clear();
        }

        public void Show() {
            if (!_hasBadInput || ShownMessage is not null || _messages is null || _input.FieldDisabled) {
                return;
            }

            ShownMessage = _input.BadInputMessage;
            _messages.Add(_input.FieldIdentifier, ShownMessage);
            _input.EditContext.NotifyValidationStateChanged();
        }

        private void OnValidationRequested(object? sender, ValidationRequestedEventArgs args) => Show();

        private void OnBadInput() {
            if (_hasBadInput) {
                return;
            }

            _hasBadInput = true;
            _value = _input.Value;
            if (_messages is null && _input.EditContext is not null) {
                _messages = new ValidationMessageStore(_input.EditContext);
                _input.EditContext.OnValidationRequested += OnValidationRequested;
            }
        }
    }
}
