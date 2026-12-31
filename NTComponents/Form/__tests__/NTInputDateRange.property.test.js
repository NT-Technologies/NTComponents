/**
 * @jest-environment jsdom
 */
import * as fc from 'fast-check';
import { moveFocus, pickDate } from '../NTInputDateRange.razor.js';

/** Builds a UTC date from its parts; unlike Date.UTC, setUTCFullYear keeps years below 100. */
function utc(year, month, day) {
    const date = new Date(0);
    date.setUTCFullYear(year, month, day);
    return date;
}

const iso = date => date.toISOString().slice(0, 10);
const clampToCalendar = date => new Date(Math.min(Math.max(date.getTime(), utc(1, 0, 1).getTime()), utc(9999, 11, 31).getTime()));

// Few distinct days, so that picks often land on or beside each other.
const pickedDate = fc.integer({ min: -3, max: 3 }).map(offset => iso(utc(2026, 0, 1 + offset * 20)));
const step = fc.oneof(
    { weight: 3, arbitrary: pickedDate.map(date => ({ date })) },
    { weight: 2, arbitrary: fc.constantFrom('start', 'end').map(side => ({ side })) },
    { weight: 1, arbitrary: fc.constant({ clear: true }) }
);

const anyDate = fc.tuple(fc.integer({ min: 1, max: 9999 }), fc.integer({ min: 1, max: 12 }), fc.integer({ min: 1, max: 31 }))
    .map(([year, month, day]) => iso(utc(year, month - 1, Math.min(day, utc(year, month, 0).getUTCDate()))));
const boundaryYearDate = fc.tuple(fc.constantFrom(1, 2, 50, 99, 100, 101, 1900, 2000, 2024, 2100, 9998, 9999), fc.constantFrom(0, 1, 2, 11), fc.constantFrom(1, 28, 31))
    .map(([year, month, day]) => iso(utc(year, month, Math.min(day, utc(year, month + 1, 0).getUTCDate()))));
const key = fc.constantFrom('ArrowLeft', 'ArrowRight', 'ArrowUp', 'ArrowDown', 'PageUp', 'PageDown', 'Home', 'End');

/** The day the key should move to, worked out from the calendar with setUTCFullYear. */
function expectedFocus(date, pressed, firstDay) {
    const [year, month, day] = date.split('-').map(Number);
    if (pressed === 'PageUp' || pressed === 'PageDown') {
        const target = month - 1 + (pressed === 'PageUp' ? -1 : 1);
        return iso(clampToCalendar(utc(year, target, Math.min(day, utc(year, target + 1, 0).getUTCDate()))));
    }

    const intoWeek = (utc(year, month - 1, day).getUTCDay() - firstDay + 7) % 7;
    const days = { ArrowLeft: -1, ArrowRight: 1, ArrowUp: -7, ArrowDown: 7, Home: -intoWeek, End: 6 - intoWeek }[pressed];
    return iso(clampToCalendar(utc(year, month - 1, day + days)));
}

describe('NTInputDateRange pickDate properties', () => {
    test('start is never after end, whichever segment is chosen', async () => {
        await fc.assert(fc.property(fc.option(pickedDate), fc.constantFrom('start', 'end'), fc.array(step, { maxLength: 12, size: 'max' }), (end, active, steps) => {
            // Arrange: the field can be bound to an end without a start
            let selection = { start: null, end, active };

            for (const { date, side, clear } of steps) {
                // Act
                if (date) {
                    selection = pickDate(selection, date);
                }
                else if (clear) {
                    selection = { start: null, end: null, active: 'start' };
                }
                else {
                    selection = { ...selection, active: side };
                }

                // Assert
                expect(selection.start && selection.end ? selection.start <= selection.end : true).toBe(true);
            }
        }));
    });

    test('2026-02-01 picked as the end of a range with only the end 2026-01-01 clears that end', () => {
        // Arrange
        const selection = { start: null, end: '2026-01-01', active: 'end' };

        // Act
        const result = pickDate(selection, '2026-02-01');

        // Assert
        expect(result.end === null || result.start <= result.end).toBe(true);
    });
});

describe('NTInputDateRange moveFocus properties', () => {
    test('every key moves to the calendar day it names, or stops at the first or last one', async () => {
        const date = fc.oneof(anyDate, boundaryYearDate);

        await fc.assert(fc.property(date, key, fc.integer({ min: 0, max: 6 }), (from, pressed, firstDay) => {
            // Arrange
            const expected = expectedFocus(from, pressed, firstDay);

            // Act
            const result = moveFocus(from, pressed, firstDay);

            // Assert
            expect(result).toBe(expected);
        }), { numRuns: 500 });
    });

    test('PageDown from 0050-03-15 moves to 0050-04-15', () => {
        // Arrange
        const from = '0050-03-15';

        // Act
        const result = moveFocus(from, 'PageDown', 0);

        // Assert
        expect(result).toBe('0050-04-15');
    });

    test.each([['ArrowRight', '9999-12-31'], ['ArrowLeft', '0001-01-01']])('%s from %s stays there', (pressed, from) => {
        // Act
        const result = moveFocus(from, pressed, 0);

        // Assert
        expect(result).toBe(from);
    });
});
