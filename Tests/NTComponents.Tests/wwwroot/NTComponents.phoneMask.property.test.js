import * as fc from 'fast-check';
import { applyPhoneMaskInput, formatPhoneValue, normalizePhoneValue } from '../../../NTComponents/wwwroot/NTComponents.lib.module.js';

// Digit slots and the literals phone masks use, with at least one slot.
const literals = fc.array(fc.constantFrom('#', '#', '#', '(', ')', '-', ' ', '+', '.'), { maxLength: 14 }).map(parts => parts.join(''));
const mask = fc.tuple(literals, literals).map(([start, end]) => `${start}#${end}`);
const typedText = fc.array(fc.constantFrom('0', '1', '2', '3', '4', '5', '6', '7', '8', '9', '(', ')', '-', ' ', '+', '.', 'x'), { maxLength: 24 }).map(parts => parts.join(''));

describe('NTComponents phone mask properties', () => {
    test('formatting shown phone text again leaves it unchanged', async () => {
        await fc.assert(fc.property(typedText, mask, (typed, phoneMask) => {
            // Arrange
            const shown = formatPhoneValue(typed, phoneMask);

            // Act
            const again = formatPhoneValue(shown, phoneMask);

            // Assert
            expect(again).toBe(shown);
        }));
    });

    test('the stored value of shown phone text holds the first typed digits that fit the mask', async () => {
        await fc.assert(fc.property(typedText, mask, (typed, phoneMask) => {
            // Arrange
            const slots = phoneMask.split('#').length - 1;
            const digits = typed.replace(/[^0-9]/g, '').slice(0, slots);

            // Act
            const stored = normalizePhoneValue(formatPhoneValue(typed, phoneMask), phoneMask);

            // Assert: a country code is set apart by a space, and nothing else is added
            expect(stored.replace(' ', '')).toBe(digits);
        }));
    });

    test('a fixed digit in the mask is not part of the stored number', async () => {
        await fc.assert(fc.property(fc.array(fc.constantFrom('0', '2', '5', '9'), { minLength: 10, maxLength: 10 }).map(parts => parts.join('')), number => {
            // Arrange
            const phoneMask = '+1 (###) ###-####';

            // Act
            const stored = normalizePhoneValue(formatPhoneValue(number, phoneMask), phoneMask);

            // Assert
            expect(stored).toBe(number);
        }));
    });

    test('deleting any character the mask wrote keeps the number', async () => {
        const digits = fc.array(fc.constantFrom('0', '2', '5', '9'), { minLength: 10, maxLength: 10 }).map(parts => parts.join(''));
        await fc.assert(fc.property(digits, fc.constantFrom('+1 (###) ###-####', '(###) 555-####', '(###) 20 ###.####', '### (0) ### - ####'), fc.nat(), (typed, phoneMask, position) => {
            // Arrange
            const number = typed.slice(0, phoneMask.split('#').length - 1);
            const shown = formatPhoneValue(number, phoneMask);
            const written = [...phoneMask].flatMap((character, index) => character === '#' ? [] : [index]);
            const deleted = written[position % written.length];

            // Act
            const again = formatPhoneValue(shown.slice(0, deleted) + shown.slice(deleted + 1), phoneMask);

            // Assert
            expect(again).toBe(shown);
        }));
    });

    test('typing 55 in +1 (###) ###-#### shows +1 (55', () => {
        // Arrange
        const input = document.createElement('input');
        input.setAttribute('phoneMask', '+1 (###) ###-####');
        input.value = '5';
        applyPhoneMaskInput(input);

        // Act: the second key press lands after the shown text
        input.value += '5';
        applyPhoneMaskInput(input);

        // Assert
        expect(input.value).toBe('+1 (55');
    });

    test.each([
        ['+1 (###) ###-####', '+15551234567', '+1 (555) 123-4567', '5551234567'],
        ['+1 (###) ###-####', '15551234567', '+1 (555) 123-4567', '5551234567'],
        ['0## ### ####', '1', '01', '1'],
        ['0## ### ####', '012', '012', '12'],
        ['0## ### ####', '0123456789', '012 345 6789', '123456789'],
        ['###-5-###', '123-567', '123-5-567', '123567'],
        ['(###) 555-####', '(212) 555-1234', '(212) 555-1234', '2121234']
    ])('mask %s takes %s for %s', (phoneMask, typed, shown, stored) => {
        // Act
        const formatted = formatPhoneValue(typed, phoneMask);

        // Assert
        expect(formatted).toBe(shown);
        expect(normalizePhoneValue(formatted, phoneMask)).toBe(stored);
    });
});
