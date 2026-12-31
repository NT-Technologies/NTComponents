/**
 * @jest-environment jsdom
 */
import * as fc from 'fast-check';
import { __testHooks, onDispose, onLoad } from '../NTRichTextEditor.razor.js';

const { markdownToHtml, normalizeSafeUrl, sanitizeEditorHtml } = __testHooks;

const allowedTags = ['A', 'B', 'BLOCKQUOTE', 'BR', 'CAPTION', 'CODE', 'DEL', 'DIV', 'EM', 'H1', 'H2', 'H3', 'H4', 'H5', 'H6', 'I', 'IFRAME', 'IMG', 'LI', 'OL', 'P', 'PRE', 'S', 'SPAN', 'STRIKE', 'STRONG', 'TABLE', 'TBODY', 'TD', 'TFOOT', 'TH', 'THEAD', 'TR', 'U', 'UL'];
const sandbox = 'allow-scripts allow-same-origin allow-popups allow-presentation';

const url = fc.array(fc.oneof(
    fc.constantFrom('javascript:', 'JaVaScRiPt:', 'java\tscript:', 'java\nscript:', '\u0001javascript:', 'javascript&colon;', 'data:text/html,', 'vbscript:', 'file:', 'blob:', 'http:', 'https:', 'mailto:', 'tel:', '//', '/', '\\\\', '#', '?', '../', 'example.com', 'localhost', ':80', ' ', '\u00a0', '\u007f', 'alert(1)'),
    fc.string({ maxLength: 5 })
), { minLength: 1, maxLength: 4 }).map(parts => parts.join(''));

const hostileElement = fc.oneof(
    url.map(value => `<a href="${value.replaceAll('"', '&quot;')}" onclick="x()">a</a>`),
    url.map(value => `<iframe src="${value.replaceAll('"', '&quot;')}" srcdoc="<p>" sandbox="allow-top-navigation"></iframe>`),
    fc.constantFrom('<iframe src="https://example.com/e"></iframe>', '<img src="x.png" onerror="x()">')
);

const tagSoup = fc.array(fc.oneof(
    { weight: 8, arbitrary: fc.constantFrom('<p>', '</p>', '<div>', '</div>', '<ul>', '<li>', '</ul>', '<h1>', '<h2>', '<span>', '</span>', '<img src="javascript:x()">', '</a>', '<svg>', '<math>', '<mi>', '<mglyph>', '<foreignObject>', '<annotation-xml encoding="text/html">', '<noscript>', '<table>', '<caption>', '<tr>', '<td>', '</table>', '<button>', '</button>', '<template>', '</template>', '<object>', '<form>', '<select>', '<option>', '<textarea>', '</textarea>', '<xmp>', '<plaintext>', '<style>', '</style>', '<script>', '</script>', '<pre>', '</pre>', '<frameset>', '<body onload=x>', '<!--', '-->', '&lt;', '&amp;', '&#x3c;script&gt;', ' onclick="x()"', '"', '\'', '=', '<', '>', '/', ' ', '\n', 'x') },
    { weight: 3, arbitrary: hostileElement },
    { weight: 1, arbitrary: fc.string({ maxLength: 6 }) }
), { maxLength: 16, size: 'max' }).map(parts => parts.join(''));

// Well-formed markup: blocks that hold inline content, so no parser has to move anything.
const inline = fc.oneof(
    fc.constantFrom('a', ' ', '&lt;p&gt;', '&amp;', 'é', '<br>', '<!-- c -->', '<script>x()</script>', '<style>p{}</style>', '<template><p>t</p></template>', '<img src="javascript:x()">', '<span style="color: red" data-x="1">s</span>', '<span>bare</span>', '<font size="3">f</font>', '<x-y onclick="x()">c</x-y>', '<strong onfocus="x()">b</strong>', '<label><em>e</em></label>'),
    hostileElement
);
const inlineRun = fc.array(inline, { maxLength: 4 }).map(parts => parts.join(''));
const wellFormedHtml = fc.array(fc.tuple(fc.constantFrom(['<p align="center">', '</p>'], ['<h2 class="x">', '</h2>'], ['<ul><li>', '</li></ul>'], ['<div onclick="x()">', '</div>'], ['<table><tbody><tr><td>', '</td></tr></tbody></table>'], ['<blockquote><p>', '</p></blockquote>'], ['<center>', '</center>']), inlineRun).map(([[open, close], content]) => `${open}${content}${close}`), { maxLength: 4 }).map(blocks => blocks.join(''));

const markdown = fc.array(fc.oneof(
    { weight: 8, arbitrary: fc.constantFrom('# ', '## ', '> ', '- ', '1. ', '  ', '\t', '```', '~~~', '`', '**', '__', '*', '_', '~~', '[', ']', '(', ')', '![', '](', ' "', '"', '<', '>', '\\', '|', '---', ':', '\n', '\r\n', ' ', 'a', 'é', '&', '<img src=x onerror=x()>', '<https://y.com>', '<mailto:a@b.c>', '\uE000', '0\uE001') },
    { weight: 2, arbitrary: url },
    { weight: 1, arbitrary: fc.string({ unit: 'binary', maxLength: 6 }) }
), { maxLength: 30, size: 'max' }).map(parts => parts.join(''));

/** Lists everything in the parsed markup that the sanitizer is meant to remove. */
function unsafeParts(html) {
    const surface = document.implementation.createHTMLDocument('').createElement('div');
    surface.innerHTML = html;
    return Array.from(surface.querySelectorAll('*')).flatMap(element => {
        const found = allowedTags.includes(element.tagName) ? [] : [`tag ${element.tagName}`];
        found.push(...Array.from(element.attributes).filter(({ name }) => name.startsWith('on') || name === 'srcdoc').map(({ name }) => `attribute ${name}`));
        const target = element.tagName === 'A' ? element.getAttribute('href') : element.tagName === 'IFRAME' ? element.getAttribute('src') : null;
        if (target !== null && URL.canParse(target, document.baseURI) && ['javascript:', 'data:'].includes(new URL(target, document.baseURI).protocol)) {
            found.push(`url ${target}`);
        }

        if (element.tagName === 'IFRAME' && element.getAttribute('sandbox') !== sandbox) {
            found.push(`sandbox ${element.getAttribute('sandbox')}`);
        }

        return found;
    });
}

describe('sanitizeEditorHtml properties', () => {
    test('any tag soup keeps only allowed tags, no handlers or script URLs, and sandboxed iframes', async () => {
        await fc.assert(fc.property(fc.oneof(tagSoup, fc.string({ unit: 'binary' })), html => {
            // Arrange / Act
            const sanitized = sanitizeEditorHtml(html);

            // Assert
            expect(unsafeParts(sanitized)).toEqual([]);
        }), { numRuns: 200 });
    });

    test('well-formed markup is unchanged by a second sanitize', async () => {
        await fc.assert(fc.property(wellFormedHtml, html => {
            // Arrange
            const once = sanitizeEditorHtml(html);

            // Act
            const twice = sanitizeEditorHtml(once);

            // Assert
            expect(twice).toBe(once);
        }));
    });

    test('any tag soup is unchanged by a second sanitize', async () => {
        await fc.assert(fc.property(tagSoup, html => {
            // Arrange
            const once = sanitizeEditorHtml(html);

            // Act
            const twice = sanitizeEditorHtml(once);

            // Assert
            expect(twice).toBe(once);
        }), { numRuns: 5000 });
    });

    test('a paragraph inside a button inside a paragraph sanitizes to markup that reads back the same', () => {
        // Arrange
        const html = '<p><button><p>x</p></button></p>';

        // Act
        const once = sanitizeEditorHtml(html);

        // Assert
        expect(sanitizeEditorHtml(once)).toBe(once);
    });
});

describe('forms whose controls replace their methods', () => {
    // In a browser, <input name=replaceWith> makes form.replaceWith the input. jsdom has no such lookup, so the test adds it.
    const names = ['replaceWith', 'childNodes', 'querySelector', 'remove', 'style'];

    beforeEach(() => names.forEach(name => Object.defineProperty(HTMLFormElement.prototype, name, { configurable: true, get: () => document.createElement('input') })));

    afterEach(() => names.forEach(name => delete HTMLFormElement.prototype[name]));

    test('keep the text of the form', () => {
        // Act / Assert
        expect(sanitizeEditorHtml('<form style="color:red"><p>a <b>b</b></p><input name="replaceWith"></form>')).toBe('<p>a <b>b</b></p>');
    });
});

describe('normalizeSafeUrl properties', () => {
    const protocols = { link: ['http:', 'https:', 'mailto:', 'tel:'], iframe: ['http:', 'https:'], image: ['http:', 'https:', 'data:', 'blob:'] };

    test('the result is empty or never resolves outside the protocols of its kind, and normalizing it again keeps it', async () => {
        await fc.assert(fc.property(url, fc.constantFrom('link', 'iframe', 'image'), (value, kind) => {
            // Arrange / Act
            const result = normalizeSafeUrl(value, kind);

            // Assert
            if (result && URL.canParse(result, document.baseURI)) {
                expect(protocols[kind]).toContain(new URL(result, document.baseURI).protocol);
            }

            expect(normalizeSafeUrl(result, kind)).toBe(result);
        }), { numRuns: 500 });
    });
});

describe('markdownToHtml properties', () => {
    const codeSpan = fc.array(fc.constantFrom('a', '\\', 'é', ' ', '*', '_', '~', '[', ']', '(', ')', '!', '<', '>', '&', '"', '.', '|', '#'), { minLength: 1, maxLength: 12 }).map(parts => parts.join('')).map(text => `a${text}z`);
    // No line that closes the fence.
    const fencedLine = fc.array(fc.constantFrom('a', '\t', 'é', ' ', '  ', '\\', '*', '.', '`', '<', '&', '#', '> ', '- ', '|'), { maxLength: 6 }).map(parts => `x${parts.join('')}`);
    const fencedCode = fc.tuple(fc.oneof(fc.constant(''), fencedLine), fc.array(fc.oneof(fc.constant(''), fencedLine.map(line => ` ${line}`), fencedLine.map(line => `\t\t${line}`), fencedLine), { maxLength: 4 })).map(([first, rest]) => [first, ...rest].join('\n'));

    test('any Markdown-like text converts without throwing into markup that sanitizes safely', async () => {
        await fc.assert(fc.property(markdown, text => {
            // Arrange / Act
            const sanitized = sanitizeEditorHtml(markdownToHtml(text));

            // Assert
            expect(unsafeParts(sanitized)).toEqual([]);
        }), { numRuns: 200 });
    });

    test('a code span keeps its source text', async () => {
        await fc.assert(fc.property(codeSpan, code => {
            // Arrange
            const surface = document.createElement('div');

            // Act
            surface.innerHTML = markdownToHtml(`\`${code}\``);

            // Assert
            expect(surface.querySelector('code')?.textContent).toBe(code);
        }));
    });

    test.each([
        ['\\`a\\`', '<p>`a`</p>'],
        ['\\``a`', '<p>`<code>a</code></p>'],
        ['`a\\`b', '<p><code>a\\</code>b</p>'],
        ['\\\\``a`', '<p>\\``a`</p>'],
        ['``a`b``', '<p><code>a`b</code></p>'],
        ['``a`', '<p>``a`</p>'],
        ['- a\n\t- b', '<ul><li>a<ul><li>b</li></ul></li></ul>'],
        ['- a\n\n\t```\n\tb\n\t\tc\n\t```', '<ul><li>a<pre>  b\n  \tc</pre></li></ul>'],
        ['> ```\n> \ta\n> ```', '<blockquote><pre>\ta</pre></blockquote>'],
        ['\ta', '<p>a</p>'],
        ['\t- a', '<ul><li>a</li></ul>'],
        ['\\*a\\* `*b*`', '<p>*a* <code>*b*</code></p>'],
        ['`a\\.b`', '<p><code>a\\.b</code></p>'],
        ['```\n\ta\n```', '<pre>\ta</pre>']
    ])('reads %s as %s', (text, html) => {
        // Act / Assert
        expect(markdownToHtml(text)).toBe(html);
    });

    test('a fenced block keeps its source text', async () => {
        await fc.assert(fc.property(fencedCode, code => {
            // Arrange
            const surface = document.createElement('div');

            // Act
            surface.innerHTML = markdownToHtml(`\`\`\`\n${code}\n\`\`\``);

            // Assert
            expect(surface.querySelector('pre').textContent).toBe(code);
        }));
    });

    test('deeply nested quotes or lists convert to markup that keeps the text', async () => {
        await fc.assert(fc.property(fc.constantFrom('>', '- '), fc.integer({ min: 1, max: 24_000 }), (marker, depth) => {
            // Arrange
            const text = `${marker.repeat(depth)}x`;

            // Act
            const html = markdownToHtml(text);

            // Assert
            expect(html).toContain('x');
        }), { numRuns: 20, examples: [['>', 49_999], ['- ', 24_000]] });
    });

    // The next two time the call: the defect is the time taken, and the bound is far above what linear work needs.
    test('a line of spaces under a line with | converts quickly', () => {
        // Arrange
        const spaces = ' '.repeat(4000);
        const started = performance.now();

        // Act
        markdownToHtml(`a|b\n${spaces}-${spaces}x`);

        // Assert
        expect(performance.now() - started).toBeLessThan(1000);
    });

    test('a heading with a long run of spaces and a line separator converts quickly', () => {
        // Arrange
        const started = performance.now();

        // Act
        const html = markdownToHtml(`# a${' '.repeat(20_000)}\u2028x`);

        // Assert
        expect(html).toMatch(/^<h1>a.*x<\/h1>$/s);
        expect(performance.now() - started).toBeLessThan(1000);
    });

    test.each([['# a #', '<h1>a</h1>'], ['## a##', '<h2>a##</h2>'], ['# ###', '<h1>###</h1>'], ['###   a b  ##  ', '<h3>a b</h3>']])('reads the heading %s as %s', (text, html) => {
        // Act / Assert
        expect(markdownToHtml(text)).toBe(html);
    });

    test('many blank lines inside nested lists convert quickly', () => {
        // Arrange
        const text = `${'- '.repeat(50)}a${'\n'.repeat(8000)}${' '.repeat(120)}b`;
        const started = performance.now();

        // Act
        markdownToHtml(text);

        // Assert
        expect(performance.now() - started).toBeLessThan(1000);
    });

    test('a list item with more blank lines than a call can take arguments converts', () => {
        // Act / Assert
        expect(markdownToHtml(`- a${'\n'.repeat(200_000)}  b`)).toBe('<ul><li>a<p>b</p></li></ul>');
    });

    test.each(['|-|', '| --- | :-: |', '--|--', '  |:-:|  ', '\t| - | - |'])('reads %s as the line under a table heading', delimiter => {
        // Act / Assert
        expect(markdownToHtml(`a|b\n${delimiter}`)).toBe('<table><thead><tr><th>a</th><th>b</th></tr></thead></table>');
    });

    test('a long run of backticks converts quickly', async () => {
        await fc.assert(fc.property(fc.integer({ min: 100, max: 4000 }), length => {
            // Arrange
            const text = `a${'`'.repeat(length)}`;
            const started = performance.now();

            // Act
            markdownToHtml(text);

            // Assert
            expect(performance.now() - started).toBeLessThan(1000);
        }), { numRuns: 20 });
    }, 120_000);
});

describe('rich text editor source view properties', () => {
    let originalExecCommand;

    beforeEach(() => {
        originalExecCommand = document.execCommand;
        document.execCommand = () => true;
    });

    afterEach(() => {
        const element = document.querySelector('nt-rich-text-editor');
        if (element) {
            onDispose(element);
        }

        document.body.innerHTML = '';
        document.execCommand = originalExecCommand;
    });

    /** Loads the value into a new editor and returns its parts. */
    function loadEditor(value) {
        const previous = document.querySelector('nt-rich-text-editor');
        if (previous) {
            onDispose(previous);
        }

        document.body.innerHTML = `
            <nt-rich-text-editor data-editable="true">
              <input type="hidden" class="nt-rich-text-editor-hidden-input">
              <div class="nt-rich-text-editor-value" hidden></div>
              <div class="nt-rich-text-editor-toolbar"><button type="button" class="nt-rich-text-editor-toolbar-button" data-command="editHtml"></button></div>
              <div class="nt-rich-text-editor-surface" contenteditable="true"></div>
              <textarea data-role="html-source" hidden></textarea>
            </nt-rich-text-editor>`;
        const element = document.querySelector('nt-rich-text-editor');
        element.querySelector('.nt-rich-text-editor-value').textContent = value;
        onLoad(element, null);
        return { toggle: element.querySelector('[data-command="editHtml"]'), hidden: element.querySelector('input') };
    }

    const dataImage = `<img src="data:image/png;base64,${'A'.repeat(80)}" alt="">`;
    const word = fc.constantFrom('a', 'bb', 'é', '&amp;', '&lt;b&gt;', '[1]', '[image-data-1]', '[image-data-1, 1 KB]');
    const image = fc.constantFrom('<img src="a.png" alt="">', dataImage);
    const piece = fc.oneof(word, word.map(text => `<strong>${text}</strong>`), word.map(text => `<em>${text}</em>`), image, fc.constant('<br>'));
    const content = fc.tuple(fc.oneof(word, image), fc.array(fc.tuple(fc.constantFrom('', ' '), piece), { maxLength: 4 })).map(([first, rest]) => first + rest.map(([space, part]) => space + part).join(''));
    // The parser drops one line break right after <pre>, so the saved form has one extra.
    const code = fc.tuple(fc.array(fc.constantFrom('', 'x', '  y', '&#9;z'), { maxLength: 3 }), word).map(lines => lines.flat().join('&#10;')).map(text => `<pre>${text.startsWith('&#10;') ? '&#10;' : ''}${text}</pre>`);
    const block = fc.oneof(
        content.map(html => `<p>${html}</p>`),
        content.map(html => `<h2>${html}</h2>`),
        fc.tuple(content, content).map(([first, second]) => `<ul><li>${first}</li><li>${second}</li></ul>`),
        fc.tuple(content, content).map(([first, second]) => `<div><p>${first}</p><p>${second}</p></div>`),
        code
    );
    const savedValue = fc.array(block, { minLength: 1, maxLength: 4 }).map(blocks => blocks.join(''));

    test('a saved value loads as it is and survives opening and closing the source view twice', async () => {
        await fc.assert(fc.property(savedValue, value => {
            // Arrange
            const { toggle, hidden } = loadEditor(value);
            expect(hidden.value).toBe(value);

            // Act
            toggle.click();
            toggle.click();
            toggle.click();
            toggle.click();

            // Assert
            expect(hidden.value).toBe(value);
        }));
    });

    test('any tag soup loads as a value that loads unchanged again', async () => {
        await fc.assert(fc.property(tagSoup, html => {
            // Arrange
            const value = loadEditor(html).hidden.value;

            // Act
            const { hidden } = loadEditor(value);

            // Assert
            expect(hidden.value).toBe(value);
        }), { numRuns: 300 });
    });

    test('a code block starting with a blank line keeps it after loading and the source view', () => {
        // Arrange: the surface shows one blank line above x
        const { toggle, hidden } = loadEditor('<pre>&#10;&#10;x</pre>');

        // Act
        toggle.click();
        toggle.click();

        // Assert
        expect(hidden.value).toBe('<pre>&#10;&#10;x</pre>');
    });

    test('two images alone in a paragraph keep the space between them', () => {
        // Arrange
        const value = '<p><img src="a.png" alt=""> <img src="b.png" alt=""></p>';

        // Act
        const { hidden } = loadEditor(value);

        // Assert
        expect(hidden.value).toBe(value);
    });

    test('the typed text [image-data-1] beside an embedded image survives the source view', () => {
        // Arrange
        const value = `<p>[image-data-1] ${dataImage}</p>`;
        const { toggle, hidden } = loadEditor(value);

        // Act
        toggle.click();
        toggle.click();

        // Assert
        expect(hidden.value).toBe(value);
    });

    test('a code block that holds blocks survives the source view unchanged', () => {
        // Arrange
        const value = '<pre><div>a</div><div>b</div></pre>';
        const { toggle, hidden } = loadEditor(value);

        // Act
        toggle.click();
        toggle.click();

        // Assert
        expect(hidden.value).toBe(value);
    });

    test('a token for an image that is not in the value survives the source view as text', () => {
        // Arrange
        const value = '<p>data:image/png;base64,[image-data-9]</p>';
        const { toggle, hidden } = loadEditor(value);

        // Act
        toggle.click();
        toggle.click();

        // Assert
        expect(hidden.value).toBe(value);
    });
});
