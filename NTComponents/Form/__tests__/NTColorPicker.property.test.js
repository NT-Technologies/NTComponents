/**
 * @jest-environment jsdom
 */
import * as fc from 'fast-check';
import { formatColor, hslToRgb, hsvToRgb, normalizeColor, parseColor, rgbToHsl, rgbToHsv } from '../NTColorPicker.razor.js';

const hexDigit = fc.constantFrom(...'0123456789abcdefABCDEF');
const digits = length => fc.array(hexDigit, { minLength: length, maxLength: length }).map(parts => parts.join(''));
// Accepted spellings beside near misses and unrelated text.
const colorText = fc.oneof(
    fc.tuple(fc.constantFrom('', '#', ' #', '\u00a0', '##'), fc.oneof(digits(3), digits(6), digits(8), digits(4), digits(7)), fc.constantFrom('', ' ', '\n', 'g')).map(parts => parts.join('')),
    fc.string({ unit: 'binary', maxLength: 12 })
);
const channel = fc.oneof(fc.constantFrom(0, 1, 127, 128, 254, 255), fc.integer({ min: 0, max: 255 }));

describe('NTColorPicker color properties', () => {
    test('normalizeColor gives null or lowercase hex that it keeps as it is', async () => {
        await fc.assert(fc.property(colorText, fc.boolean(), (text, showAlpha) => {
            // Arrange / Act
            const result = normalizeColor(text, showAlpha);

            // Assert
            if (result !== null) {
                expect(result).toMatch(showAlpha ? /^#[0-9a-f]{6}([0-9a-f]{2})?$/ : /^#[0-9a-f]{6}$/);
                expect(normalizeColor(result, showAlpha)).toBe(result);
            }
        }), { numRuns: 500 });
    });

    test('a hex color with alpha survives conversion through HSV and through HSL', async () => {
        await fc.assert(fc.property(channel, channel, channel, fc.integer({ min: 0, max: 254 }), (r, g, b, a) => {
            // Arrange
            const hex = `#${[r, g, b, a].map(value => value.toString(16).padStart(2, '0')).join('')}`;
            const color = parseColor(hex);
            const hsv = rgbToHsv(color.r, color.g, color.b);
            const hsl = rgbToHsl(color.r, color.g, color.b);

            // Act
            const throughHsv = formatColor({ ...hsvToRgb(hsv.h, hsv.s, hsv.v), a: color.a }, true);
            const throughHsl = formatColor({ ...hslToRgb(hsl.h, hsl.s, hsl.l), a: color.a }, true);

            // Assert
            expect(throughHsv).toBe(hex);
            expect(throughHsl).toBe(hex);
        }), { numRuns: 1000 });
    });
});
