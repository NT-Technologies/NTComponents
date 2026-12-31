import { applyPhoneMaskInput, prefixCurrencyInput } from '../../../NTComponents/wwwroot/NTComponents.lib.module.js';

const settle = () => new Promise(resolve => setTimeout(resolve));

function mount(attributes, visible, hidden) {
    document.body.innerHTML = `
        <form>
            <input type="hidden" name="own" value="app">
            <div class="nt-input"><span class="nt-input-control-container">
                <input class="nt-input-control" ${attributes} value="${visible}">
                <input type="hidden" name="field" value="${hidden}" data-nt-default="${hidden}">
            </span></div>
        </form>`;
    return { form: document.querySelector('form'), input: document.querySelector('.nt-input-control'), stored: document.querySelector('[name=field]'), own: document.querySelector('[name=own]') };
}

function edit(input, text, script) {
    input.focus();
    input.value = text;
    script(input);
}

describe('resetting a form', () => {
    test.each([
        ['currency', 'currencySymbol="$"', '$5.00', '5.00', '7', prefixCurrencyInput],
        ['phone', 'phoneMask="(###) ###-####"', '(555) 123-4567', '5551234567', '222', applyPhoneMaskInput]
    ])('restores the posted value of a %s field', async (_name, attributes, visible, hidden, typed, script) => {
        // Arrange
        const { form, input, stored } = mount(attributes, visible, hidden);
        edit(input, typed, script);
        expect(stored.value).not.toBe(hidden);

        // Act
        form.reset();
        await settle();

        // Assert
        expect(input.value).toBe(visible);
        expect(stored.value).toBe(hidden);
    });

    test('keeps the edited value when the reset is cancelled, and never touches the app\'s own hidden inputs', async () => {
        // Arrange
        const { form, input, stored, own } = mount('currencySymbol="$"', '$5.00', '5.00');
        edit(input, '7', prefixCurrencyInput);
        own.value = 'changed';
        form.addEventListener('reset', event => event.preventDefault(), { once: true });

        // Act
        form.reset();
        await settle();

        // Assert
        expect(stored.value).toBe('7');

        // Act
        form.reset();
        await settle();

        // Assert
        expect(stored.value).toBe('5.00');
        expect(own.value).toBe('changed');
    });

    test('restores the hidden values of a date range', async () => {
        // Arrange
        document.body.innerHTML = '<form><div class="nt-input-date-range"><input class="shown"><input type="hidden" name="Start" value="2026-03-05" data-nt-default="2026-03-05"></div></form>';
        const stored = document.querySelector('[name=Start]');
        stored.value = '2026-04-07';

        // Act
        document.querySelector('form').reset();
        await settle();

        // Assert
        expect(stored.value).toBe('2026-03-05');
    });

    test('restores a field outside the form element that belongs to it', async () => {
        // Arrange
        const { form, stored } = mount('currencySymbol="$"', '$5.00', '5.00');
        form.id = 'order';
        document.body.append(stored);
        stored.setAttribute('form', 'order');
        stored.value = '7';

        // Act
        form.reset();
        await settle();

        // Assert
        expect(stored.value).toBe('5.00');
    });
});
