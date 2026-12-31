/**
 * @jest-environment jsdom
 */
import { jest } from '@jest/globals';
import * as fc from 'fast-check';
import { onDispose, onLoad } from '../NTInputDateTime.razor.js';

// Formats other than the native yyyy-MM-dd, written by the test itself.
const formats = ['MM/dd/yyyy', 'dd/MM/yyyy', 'M/d/yyyy', 'd.M.yyyy', 'yyyy/MM/dd', 'dd-MM-yyyy'];
const format = fc.constantFrom(...formats);

const two = number => String(number).padStart(2, '0');
const four = number => String(number).padStart(4, '0');
const write = (pattern, year, month, day) => pattern.replace('yyyy', four(year)).replace('MM', two(month)).replace('M', String(month)).replace('dd', two(day)).replace('d', String(day));

const year = fc.oneof(fc.integer({ min: 1, max: 9999 }), fc.constantFrom(1, 99, 100, 1900, 2000, 2024, 2026, 9999));
const existingDate = fc.record({ year, month: fc.integer({ min: 1, max: 12 }), day: fc.oneof(fc.integer({ min: 1, max: 28 }), fc.constantFrom(1, 28)) });
// 1900, 2023, 2026 and 2100 are not leap years.
const impossibleDate = fc.record({
    year: fc.constantFrom(1900, 2023, 2026, 2100),
    monthDay: fc.constantFrom([2, 29], [2, 30], [2, 31], [4, 31], [6, 31], [9, 31], [11, 31])
}).map(({ year: y, monthDay: [month, day] }) => ({ year: y, month, day }));

/** Renders a custom date picker input with this format and returns it, loaded. */
function loadDateInput(pattern, mode = 'date') {
    document.querySelectorAll('input').forEach(input => onDispose(input, null));
    document.body.innerHTML = `
        <div class="nt-input-date-time">
          <div class="nt-input"><span class="nt-input-control-container"><input type="hidden" name="Date" value="2000-01-01"><input type="date" data-nt-dtp-input="true" data-nt-dtp-target="picker" data-nt-dtp-mode="${mode}" data-nt-dtp-open-on-focus="false" format="${pattern}"></span></div>
          <div id="picker" tabindex="-1" data-nt-dtp-picker="true" data-nt-dtp-mode="${mode}"></div>
        </div>`;
    onLoad(document.querySelector('.nt-input-date-time'), null);
    return document.querySelector('[data-nt-dtp-input]');
}

/** Types the text and leaves the field, letting the deferred change event run. */
function commit(input, text) {
    input.value = text;
    input.dispatchEvent(new Event('change', { bubbles: true }));
    jest.runAllTimers();
}

describe('NTInputDateTime typed date properties', () => {
    beforeEach(() => {
        jest.useFakeTimers();
        jest.setSystemTime(new Date(2026, 2, 15, 14, 5, 9));
    });

    afterEach(() => {
        document.querySelectorAll('input').forEach(input => onDispose(input, null));
        document.body.innerHTML = '';
        jest.useRealTimers();
    });

    test('a date written in the format posts as ISO text', async () => {
        await fc.assert(fc.property(format, existingDate, (pattern, date) => {
            // Arrange
            const input = loadDateInput(pattern);

            // Act
            input.value = write(pattern, date.year, date.month, date.day);
            input.dispatchEvent(new Event('input', { bubbles: true }));

            // Assert
            expect(document.querySelector('[name=Date]').value).toBe(`${four(date.year)}-${two(date.month)}-${two(date.day)}`);
        }));
    });

    test.each([
        ['datetime', 'dd/MM/yyyy', '05/03/2026', '2026-03-05T00:00:00'],
        ['datetime', 'dd/MM/yyyy HH', '05/03/2026 10', '2026-03-05T10:00:00'],
        ['date', 'MM/yyyy', '03/2026', '2026-03-01']
    ])('a %s picker showing %s posts %s as %s, without parts of the current time', (mode, pattern, text, posted) => {
        // Arrange
        const input = loadDateInput(pattern, mode);
        input.type = 'text';

        // Act
        input.value = text;
        input.dispatchEvent(new Event('input', { bubbles: true }));

        // Assert
        expect(document.querySelector('[name=Date]').value).toBe(posted);
    });

    // The server would read 05-03-2026 month first, as 3 May, so it must not get text it can read another way.
    test.each(['soon', '05-03-2026', '5/3/26'])('the text %s, which the picker cannot read, posts so that no server can read it as a date', text => {
        // Arrange
        const input = loadDateInput('dd/MM/yyyy');
        input.type = 'text';

        // Act
        input.value = text;
        input.dispatchEvent(new Event('input', { bubbles: true }));

        // Assert
        expect(document.querySelector('[name=Date]').value).toBe(`?${text}`);
    });

    test('text typed before the script loads posts as ISO text', () => {
        // Arrange
        const input = loadDateInput('dd/MM/yyyy');
        onDispose(input, null);
        input.type = 'text';
        input.value = '05/03/2026';

        // Act
        onLoad(document.querySelector('.nt-input-date-time'), null);

        // Assert
        expect(document.querySelector('[name=Date]').value).toBe('2026-03-05');
    });

    test('a date written in the format is accepted and left as typed', async () => {
        await fc.assert(fc.property(format, existingDate, (pattern, date) => {
            // Arrange
            const input = loadDateInput(pattern);
            const text = write(pattern, date.year, date.month, date.day);

            // Act
            commit(input, text);

            // Assert
            expect(input.value).toBe(text);
            expect(input.validity.customError).toBe(false);
        }));
    });

    test('a date typed without padding is rewritten to the format, and a second commit changes nothing', async () => {
        await fc.assert(fc.property(format, existingDate, (pattern, date) => {
            // Arrange
            const input = loadDateInput(pattern);
            const loose = pattern.replace('yyyy', four(date.year)).replace(/M+/, String(date.month)).replace(/d+/, String(date.day));
            commit(input, loose);
            const first = input.value;

            // Act
            commit(input, first);

            // Assert
            expect(first).toBe(write(pattern, date.year, date.month, date.day));
            expect(input.value).toBe(first);
            expect(input.validity.customError).toBe(false);
        }));
    });

    test('an impossible date written in the format or as ISO text is rejected and left as typed', async () => {
        await fc.assert(fc.property(fc.constantFrom('yyyy-MM-dd', ...formats), fc.boolean(), impossibleDate, (pattern, asIso, date) => {
            // Arrange
            const input = loadDateInput(pattern);
            const text = write(asIso ? 'yyyy-MM-dd' : pattern, date.year, date.month, date.day);

            // Act
            commit(input, text);

            // Assert
            expect(input.value).toBe(text);
            expect(input.validity.customError).toBe(true);
        }));
    });

    test('2026-02-31 typed in a MM/dd/yyyy picker is an error, not 02/31/2026', () => {
        // Arrange
        const input = loadDateInput('MM/dd/yyyy');

        // Act
        commit(input, '2026-02-31');

        // Assert
        expect(input.value).toBe('2026-02-31');
        expect(input.validity.customError).toBe(true);
    });

    test.each([
        ['month', 'MM/yyyy', '2026-13'],
        ['time', 'hh:mm tt', '25:00'],
        ['time', 'hh:mm tt', '09:75'],
        ['time', 'hh:mm:ss tt', '09:15:75'],
        ['datetime', 'dd/MM/yyyy HH:mm', '2026-03-05T24:00'],
        ['date', 'dd/MM/yyyy', '0000-01-01']
    ])('a %s picker showing %s rejects %s', (mode, pattern, text) => {
        // Arrange
        const input = loadDateInput(pattern, mode);
        input.type = 'text';

        // Act
        commit(input, text);

        // Assert
        expect(input.value).toBe(text);
        expect(input.validity.customError).toBe(true);
    });

    test.each([
        ['month', 'MM/yyyy', '2026-12', '12/2026'],
        ['time', 'h:mm:ss tt', '10:20:30', '10:20:30 AM'],
        ['datetime', 'MM/dd/yyyy HH:mm:ss', '2024-01-31T10:20:30', '01/31/2024 10:20:30'],
        ['time', 'hh:mm tt', '14:05:59.123', '02:05 PM'],
        ['datetime', 'dd/MM/yyyy HH:mm', '2026-03-05T14:30', '05/03/2026 14:30']
    ])('a %s picker showing %s takes %s as %s', (mode, pattern, text, shown) => {
        // Arrange
        const input = loadDateInput(pattern, mode);
        input.type = 'text';

        // Act
        commit(input, text);

        // Assert
        expect(input.value).toBe(shown);
        expect(input.validity.customError).toBe(false);
    });
});
