import * as fc from 'fast-check';
import { prefixCurrencyInput } from '../../../NTComponents/wwwroot/NTComponents.lib.module.js';

// Cultures whose minus sign is the ASCII hyphen and whose currency symbol holds no '.'.
const plainCultures = [['en-US', 'USD'], ['en-GB', 'GBP'], ['de-DE', 'EUR'], ['fr-FR', 'EUR'], ['de-CH', 'CHF'], ['ja-JP', 'JPY'], ['pl-PL', 'PLN'], ['pt-BR', 'BRL'], ['en-IN', 'INR'], ['he-IL', 'ILS']];
const prefixCultures = [['en-US', 'USD'], ['en-GB', 'GBP'], ['ja-JP', 'JPY'], ['pt-BR', 'BRL'], ['en-IN', 'INR']];
// The amount in the smallest unit the currency shows.
const units = fc.oneof(fc.integer({ min: 0, max: 1000 }), fc.integer({ min: 0, max: 100_000_000_000 }));
const signedUnits = fc.tuple(units, fc.boolean()).map(([value, negative]) => negative && value !== 0 ? -value : value);

/** Renders a currency input holding the text, with the attributes NTInputCurrency writes for this symbol and culture. */
function renderCurrencyInput(culture, currency, symbol, text) {
    const format = new Intl.NumberFormat(culture, { style: 'currency', currency });
    const parts = format.formatToParts(-1234567.89);
    document.body.innerHTML = '<span class="nt-input-control-container"><input class="nt-input-control"><input type="hidden" name="Amount"></span>';
    const [input, stored] = document.querySelectorAll('input');
    input.setAttribute('cultureCode', culture);
    input.setAttribute('currencyCode', currency);
    input.setAttribute('currencySymbol', symbol);
    input.setAttribute('currencyDecimalDigits', String(format.resolvedOptions().maximumFractionDigits));
    input.setAttribute('currencyDecimalSeparator', new Intl.NumberFormat(culture).formatToParts(1.5).find(part => part.type === 'decimal').value);
    input.setAttribute('currencyGroupSeparator', parts.find(part => part.type === 'group').value);
    input.value = text;
    return { input, stored };
}

/** The text and symbol the culture shows for an amount given in the currency's smallest unit. */
function formatUnits(culture, currency, value) {
    const format = new Intl.NumberFormat(culture, { style: 'currency', currency });
    const amount = value / 10 ** format.resolvedOptions().maximumFractionDigits;
    return { amount, symbol: format.formatToParts(0).find(part => part.type === 'currency').value, text: format.format(amount) };
}

describe('NTComponents.prefixCurrencyInput properties', () => {
    test('a displayed amount posts the same amount', async () => {
        await fc.assert(fc.property(fc.constantFrom(...plainCultures), signedUnits, ([culture, currency], value) => {
            // Arrange
            const { amount, symbol, text } = formatUnits(culture, currency, value);
            const { input, stored } = renderCurrencyInput(culture, currency, symbol, text);

            // Act
            prefixCurrencyInput(input);

            // Assert
            expect(stored.value).toMatch(/^-?\d+(\.\d+)?$/);
            expect(Number(stored.value)).toBe(amount);
        }));
    });

    test('a displayed amount that starts with its symbol, or a sign and then the symbol, is left as shown', async () => {
        await fc.assert(fc.property(fc.constantFrom(...prefixCultures), signedUnits, ([culture, currency], value) => {
            // Arrange
            const { symbol, text } = formatUnits(culture, currency, value);
            const { input } = renderCurrencyInput(culture, currency, symbol, text);

            // Act
            prefixCurrencyInput(input);

            // Assert
            expect(input.value).toBe(text);
        }));
    });

    test('any amount with a symbol that holds a \'.\', such as kr., is left as shown and posts the same amount', async () => {
        await fc.assert(fc.property(fc.constantFrom('kr.', 'Rs.'), units, (symbol, value) => {
            // Arrange
            const text = `${symbol}${new Intl.NumberFormat('en-US', { minimumFractionDigits: 2 }).format(value / 100)}`;
            const { input, stored } = renderCurrencyInput('en-US', 'DKK', symbol, text);

            // Act
            prefixCurrencyInput(input);

            // Assert
            expect(input.value).toBe(text);
            expect(Number(stored.value)).toBe(value / 100);
        }));
    });

    // Reading past what it does not know would store another amount than the one shown, such as 13 for 1e3.
    test('any text that is not one amount posts text the server rejects', async () => {
        const digits = fc.integer({ min: 0, max: 99_999 });
        const junk = fc.string({ minLength: 1, maxLength: 4, unit: fc.oneof(fc.constantFrom(...'eExX/*%:;#_+=$ \u20ac\u00a3\u2013'), fc.string({ minLength: 1, maxLength: 1 }).filter(text => /[^\d.,'()-]/.test(text))) });
        await fc.assert(fc.property(fc.constantFrom(...prefixCultures), digits, junk, digits, ([culture, currency], before, between, after) => {
            // Arrange: a symbol after digits moves to the front, so a digit typed before $5 gives $15
            const { symbol } = formatUnits(culture, currency, 0);
            fc.pre(!between.includes(symbol) && (between.trim() !== '' || String(after).length !== 3));
            const { input, stored } = renderCurrencyInput(culture, currency, symbol, `${before}${between}${after}`);

            // Act
            prefixCurrencyInput(input);

            // Assert
            expect(stored.value).not.toMatch(/^[-+]?\d+(\.\d*)?$/);
        }), { numRuns: 1000 });
    });

    test('a space or an apostrophe between groups of three digits is read as a thousands separator', async () => {
        await fc.assert(fc.property(fc.constantFrom(...plainCultures), fc.constantFrom(' ', '\u00a0', '\u202f', "'", '\u2019'), fc.integer({ min: 0, max: 999_999_999 }), ([culture, currency], separator, amount) => {
            // Arrange
            const { input, stored } = renderCurrencyInput(culture, currency, formatUnits(culture, currency, 0).symbol, String(amount).replace(/\B(?=(\d{3})+$)/g, separator));

            // Act
            prefixCurrencyInput(input);

            // Assert
            expect(stored.value).toBe(String(amount));
        }));
    });

    test('kr.1,234.56 is left as shown and posts 1234.56', () => {
        // Arrange
        const { input, stored } = renderCurrencyInput('en-US', 'DKK', 'kr.', 'kr.1,234.56');

        // Act
        prefixCurrencyInput(input);

        // Assert
        expect(input.value).toBe('kr.1,234.56');
        expect(stored.value).toBe('1234.56');
    });

    test('any negative amount shown with a U+2212 minus sign posts as negative', async () => {
        await fc.assert(fc.property(fc.constantFrom(['sv-SE', 'SEK'], ['nb-NO', 'NOK']), fc.integer({ min: 1, max: 100_000_000 }), ([culture, currency], value) => {
            // Arrange
            const { amount, symbol, text } = formatUnits(culture, currency, -value);
            const { input, stored } = renderCurrencyInput(culture, currency, symbol, text);

            // Act
            prefixCurrencyInput(input);

            // Assert
            expect(Number(stored.value)).toBe(amount);
        }));
    });

    test('the sv-SE amount \u22125,50 kr posts -5.50', () => {
        // Arrange: U+2212 is the minus sign sv-SE formats with
        const { input, stored } = renderCurrencyInput('sv-SE', 'SEK', 'kr', '\u22125,50 kr');

        // Act
        prefixCurrencyInput(input);

        // Assert
        expect(stored.value).toBe('-5.50');
    });

    test('-$5.00 is left as shown', () => {
        // Arrange
        const { input } = renderCurrencyInput('en-US', 'USD', '$', '-$5.00');

        // Act
        prefixCurrencyInput(input);

        // Assert
        expect(input.value).toBe('-$5.00');
    });

    test.each([
        ['vi-VN', 'VND', '\u20ab', '1.234 \u20ab', '\u20ab1.234', '1234'],
        ['de-DE', 'EUR', '\u20ac', '-5,00 \u20ac', '\u20ac-5,00', '-5.00'],
        ['en-US', 'USD', '$', '-5', '$-5', '-5'],
        ['en-US', 'USD', '$', '(5.00)', '$(5.00)', '-5.00'],
        ['en-US', 'USD', '$', '($5.009)', '($5.00)', '-5.00'],
        ['en-US', 'USD', '$', '5.00-', '$5.00-', '-5.00'],
        ['en-US', 'USD', '$', '(5.00', '$(5.00', '(5.00'],
        ['en-US', 'USD', '$', '5-3', '$5-3', '5-3'],
        ['en-US', 'USD', '$', '\u20135', '$\u20135', '\u20135'],
        ['en-US', 'USD', '$', '1e3', '$1e3', '1e3'],
        ['en-US', 'USD', '$', '1/2', '$1/2', '1/2'],
        ['en-US', 'USD', '$', '$5 $6', '$5 $6', '5$6'],
        ['en-US', 'USD', '$', '5 6', '$5 6', '5 6'],
        ['en-US', 'USD', '$', ' $ 5 ', ' $ 5 ', '5'],
        ['fr-FR', 'EUR', '\u20ac', '1 234,50', '\u20ac1 234,50', '1234.50'],
        ['de-CH', 'CHF', 'CHF', "1'234.50", "CHF1'234.50", '1234.50'],
        ['ja-JP', 'JPY', '\uffe5', '(500)', '\uffe5(500)', '-500']
    ])('in %s, %s with the symbol %s shown as %s becomes %s and posts %s', (culture, currency, symbol, text, edited, posted) => {
        // Arrange
        const { input, stored } = renderCurrencyInput(culture, currency, symbol, text);

        // Act
        prefixCurrencyInput(input);

        // Assert
        expect(input.value).toBe(edited);
        expect(stored.value).toBe(posted);
    });
});
