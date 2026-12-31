import * as fc from 'fast-check';
import { packMasonry } from '../NTGridView.razor.js';

// Few distinct heights make ties and near ties likely; fractions stand for subpixel layout.
const height = fc.oneof(fc.constantFrom(0, 40, 40.25, 40.5, 41, 80), fc.integer({ min: 0, max: 600 }), fc.integer({ min: 0, max: 2400 }).map(quarters => quarters / 4));
const heights = fc.array(height, { maxLength: 40, size: 'max' });
const columns = fc.integer({ min: 1, max: 6 });
const gap = fc.oneof(fc.constant(0), fc.integer({ min: 0, max: 32 }));

describe('NTGridView packMasonry properties', () => {
    test('stacks each card without overlap in a column within half a pixel of the shortest, and ends at the lowest edge', async () => {
        await fc.assert(fc.property(heights, columns, gap, (cards, count, spacing) => {
            // Arrange
            const nextTop = new Array(count).fill(0);
            let lowestEdge = 0;

            // Act
            const { placements, height: total } = packMasonry(cards, count, spacing);

            // Assert
            expect(placements).toHaveLength(cards.length);
            placements.forEach(({ column, top }, index) => {
                expect(Number.isInteger(column) && column >= 0 && column < count).toBe(true);
                expect(top).toBe(nextTop[column]);
                expect(top).toBeLessThanOrEqual(Math.min(...nextTop) + 0.5);
                nextTop[column] = top + cards[index] + spacing;
                lowestEdge = Math.max(lowestEdge, top + cards[index]);
            });
            expect(total).toBe(lowestEdge);
        }));
    });
});
