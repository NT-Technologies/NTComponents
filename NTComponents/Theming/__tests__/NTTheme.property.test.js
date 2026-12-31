/**
 * @jest-environment jsdom
 */
import { jest } from '@jest/globals';
import * as fc from 'fast-check';

const runtimeUrl = new URL('../.generated/NTTheme.runtime.js', import.meta.url);

// Pieces that could point a URL elsewhere. Whole host names follow each '//' or '\\', so that the URL can be read.
const fragments = ['//evil.example/', '\\\\evil.example/', 'https://evil.example/', 'https:', 'javascript:', 'data:', '/', '../', '\t', '\n', ' ', '?', '#', '@', '..', 'themes', 'light', '.css', 'é'];
const configText = fc.array(fc.constantFrom(...fragments), { maxLength: 5 }).map(parts => parts.join(''));

// Values that no URL can be read from, or that no file can be found under.
const unreadableText = fc.constantFrom('\\\\', '\\\\[', '\\\\?', '//', '//[', 'blob:http://localhost/themes');
const anyText = fc.oneof({ weight: 4, arbitrary: configText }, { weight: 1, arbitrary: unreadableText });

describe('NTTheme runtime properties', () => {
    let runtime;

    beforeAll(async () => {
        delete window.NTComponents?.NTThemeRuntime;
        window.NTComponents = {};
        jest.resetModules();
        await import(runtimeUrl.href);
        runtime = window.NTComponents.NTThemeRuntime;
    });

    afterEach(() => {
        delete window.NTComponentsThemeConfig;
        document.head.innerHTML = '';
        window.localStorage.clear();
    });

    test('any themes root and file name apply a stylesheet from the page origin', async () => {
        await fc.assert(fc.asyncProperty(anyText, anyText, fc.constantFrom('LIGHT', 'DARK'), fc.constantFrom('DEFAULT', 'MEDIUM', 'HIGH'), async (themesRoot, file, theme, contrast) => {
            // Arrange
            document.head.innerHTML = '';
            window.NTComponentsThemeConfig = { themesRoot, lightDefaultCss: file, lightMediumCss: file, lightHighCss: file, darkDefaultCss: file, darkMediumCss: file, darkHighCss: file };

            // Act
            await runtime.apply({ theme, contrast, waitForLoad: false });

            // Assert
            const links = Array.from(document.head.querySelectorAll('link[href]'));
            expect(links.length).toBeGreaterThan(0);
            expect(links.map(link => new URL(link.href).origin)).toEqual(links.map(() => window.location.origin));
        }), { numRuns: 200 });
    });

    test('a themes root on another origin applies /Themes/light.css', async () => {
        // Arrange
        window.NTComponentsThemeConfig = { themesRoot: '//cdn.example.com/themes' };

        // Act
        const result = await runtime.apply({ theme: 'LIGHT', waitForLoad: false });

        // Assert
        expect(result.href).toBe(new URL('/Themes/light.css', window.location.href).href);
    });

    test('a file name that is no URL applies light.css', async () => {
        // Arrange
        window.NTComponentsThemeConfig = { lightDefaultCss: '\\\\' };

        // Act
        const result = await runtime.apply({ theme: 'LIGHT', waitForLoad: false });

        // Assert
        expect(result.href).toBe(new URL('/Themes/light.css', window.location.href).href);
    });

    test('an unusable dark file name applies the default dark file from the configured root', async () => {
        // Arrange
        window.NTComponentsThemeConfig = { themesRoot: '/css', darkHighCss: 'https://evil.example/dark.css', darkDefaultCss: '\\\\' };

        // Act
        const result = await runtime.apply({ theme: 'DARK', waitForLoad: false });

        // Assert
        expect(result.href).toBe(new URL('/css/dark.css', window.location.href).href);
    });
});
