import * as fc from 'fast-check';
import '../../../NTComponents/wwwroot/NTComponents.lib.module.js';

const gridKeys = ['b-page', 'b-sort'];
// Values that include bad percent escapes, '+', and '=' inside the value.
const value = fc.array(fc.constantFrom('a', '1', '+', '%', '%E0', '%41', '%26', '=', ':', '-', '.'), { maxLength: 4 }).map(parts => parts.join(''));
// Keys that are not this grid's, several of them close to it or unreadable.
const foreignPart = fc.tuple(fc.constantFrom('a-page', 'tab', 'b-pageSize', 'b+page', 'xb-sort', 'b-page%20', 'bad%E0', '%', ''), value, fc.boolean())
    .map(([key, text, hasValue]) => hasValue || !key ? `${key}=${text}` : key);
// Spellings of this grid's keys.
const gridPart = fc.tuple(fc.constantFrom('b-page', 'B-Page', 'b%2Dpage', 'b-sort', 'B-SORT'), value).map(([key, text]) => `${key}=${text}`);
const part = fc.oneof(foreignPart.map(text => ({ text, grid: false })), gridPart.map(text => ({ text, grid: true })));
const addressParts = fc.array(part, { maxLength: 6 });
const newParts = fc.array(part, { maxLength: 4 });

describe('NTComponents.updateGridUri properties', () => {
    test('keeps foreign query parts unchanged and in order, takes the grid parts of the new URI, and changes nothing when repeated', async () => {
        await fc.assert(fc.property(addressParts, newParts, (current, next) => {
            // Arrange
            history.replaceState(null, '', `/orders?${current.map(item => item.text).join('&')}#details`);
            const newUri = `http://localhost/orders?${next.map(item => item.text).join('&')}`;
            const foreign = current.filter(item => !item.grid).map(item => item.text);
            const grid = next.filter(item => item.grid).map(item => item.text);

            // Act
            NTComponents.updateGridUri(newUri, gridKeys);
            const once = window.location.href;
            NTComponents.updateGridUri(newUri, gridKeys);

            // Assert
            const written = window.location.search.slice(1).split('&').filter(Boolean);
            const isGrid = text => /^(b(-|%2D)page|b-sort)=/i.test(text);
            expect(written.filter(text => !isGrid(text))).toEqual(foreign);
            expect(written.filter(isGrid)).toEqual(grid);
            expect(window.location.hash).toBe('#details');
            expect(window.location.href).toBe(once);
        }));
    });
});
