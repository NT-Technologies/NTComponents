import '../../../NTComponents/wwwroot/NTComponents.lib.module.js';

function addFocusedInput(type, className = 'nt-input-control') {
    const input = document.createElement('input');
    input.type = type;
    input.className = className;
    document.body.replaceChildren(input);
    input.focus();
    return input;
}

function turnWheelOver(element, delta = { deltaY: 100 }) {
    const event = new WheelEvent('wheel', { bubbles: true, cancelable: true, ...delta });
    element.dispatchEvent(event);
    return event;
}

describe('mouse wheel over a number input', () => {
    test('takes focus off the input and lets the page scroll', () => {
        const input = addFocusedInput('number');

        const event = turnWheelOver(input);

        expect(document.activeElement).not.toBe(input);
        expect(event.defaultPrevented).toBe(false);
    });

    test('takes focus off before a handler on the input runs', () => {
        const input = addFocusedInput('number');
        let focused;
        input.addEventListener('wheel', () => { focused = document.activeElement === input; });

        turnWheelOver(input);

        expect(focused).toBe(false);
    });

    test.each([
        ['a text input', 'text', 'nt-input-control'],
        ['a number input the library does not own', 'number', 'app-input']
    ])('leaves focus on %s', (_, type, className) => {
        const input = addFocusedInput(type, className);

        turnWheelOver(input);

        expect(document.activeElement).toBe(input);
    });

    test('leaves focus on the input when the wheel turns only sideways', () => {
        const input = addFocusedInput('number');

        turnWheelOver(input, { deltaX: 100 });

        expect(document.activeElement).toBe(input);
    });

    test('leaves focus on the input when the wheel turns elsewhere', () => {
        const input = addFocusedInput('number');

        turnWheelOver(document.body);

        expect(document.activeElement).toBe(input);
    });
});
