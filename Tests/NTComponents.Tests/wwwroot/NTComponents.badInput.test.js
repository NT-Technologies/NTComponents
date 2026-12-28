import { jest } from '@jest/globals';
import '../../../NTComponents/wwwroot/NTComponents.lib.module.js';

function addInput(className = 'nt-input-control') {
    const input = document.createElement('input');
    input.className = className;
    let badInput = false;
    Object.defineProperty(input, 'validity', { get: () => ({ badInput }) });
    document.body.querySelector('form').append(input);
    return { input, setBadInput: value => { badInput = value; } };
}

describe('unreadable input reports', () => {
    const eventNames = ['ntbadinput', 'ntreadableinput'];
    let reports;
    const onReport = event => reports.push(event.type);

    beforeEach(() => {
        reports = [];
        document.body.innerHTML = '<form></form>';
        eventNames.forEach(name => document.addEventListener(name, onReport));
    });

    afterEach(() => eventNames.forEach(name => document.removeEventListener(name, onReport)));

    test.each(['input', 'blur'])('%s reports unreadable text before the page handles the event', eventName => {
        const { input, setBadInput } = addInput();
        input.addEventListener(eventName, () => reports.push(eventName));
        setBadInput(true);

        input.dispatchEvent(new Event(eventName, { bubbles: eventName === 'input' }));

        expect(reports).toEqual(['ntbadinput', eventName]);
    });

    test('submit reports every unreadable field in the form', () => {
        const first = addInput();
        const second = addInput();
        addInput();
        first.setBadInput(true);
        second.setBadInput(true);

        document.querySelector('form').dispatchEvent(new Event('submit', { bubbles: true, cancelable: true }));

        expect(reports).toEqual(['ntbadinput', 'ntbadinput']);
    });

    test('reports readable text only after unreadable text', () => {
        const { input, setBadInput } = addInput();
        const edit = badInput => {
            setBadInput(badInput);
            input.dispatchEvent(new Event('input', { bubbles: true }));
        };

        edit(false);
        edit(true);
        edit(false);
        edit(false);

        expect(reports).toEqual(['ntbadinput', 'ntreadableinput']);
    });

    describe('static form submit', () => {
        const submit = submitter => {
            const event = new SubmitEvent('submit', { bubbles: true, cancelable: true, submitter });
            document.querySelector('form').dispatchEvent(event);
            return event;
        };

        function addReportingInput() {
            const { input, setBadInput } = addInput();
            input.name = 'amount';
            input.setCustomValidity = message => reports.push(`custom:${message}`);
            input.reportValidity = () => reports.push('reportValidity');
            setBadInput(true);
            reports = [];
            return { input, setBadInput };
        }

        test('shows the browser message instead of posting unreadable text', () => {
            document.querySelector('form').append(document.createElement('blazor-client-validation-data'));
            const { setBadInput } = addReportingInput();

            expect(submit().defaultPrevented).toBe(true);
            expect(reports).toEqual(['ntbadinput', 'custom:', 'reportValidity']);

            setBadInput(false);
            expect(submit().defaultPrevented).toBe(false);
        });

        test('leaves forms alone that Blazor does not validate in the browser', () => {
            addReportingInput();

            expect(submit().defaultPrevented).toBe(false);
            expect(reports).toEqual(['ntbadinput']);
        });

        test.each(['unnamed', 'disabled'])('posts when the unreadable field is %s', state => {
            document.querySelector('form').append(document.createElement('blazor-client-validation-data'));
            const { input } = addReportingInput();
            input.name = state === 'unnamed' ? '' : 'amount';
            input.disabled = state === 'disabled';

            expect(submit().defaultPrevented).toBe(false);
        });

        test('ignores a submit event from an element that is not a form', () => {
            const onError = jest.fn();
            window.addEventListener('error', onError);

            document.body.dispatchEvent(new Event('submit', { bubbles: true }));

            window.removeEventListener('error', onError);
            expect(onError).not.toHaveBeenCalled();
        });

        test('lets a formnovalidate button submit', () => {
            document.querySelector('form').append(document.createElement('blazor-client-validation-data'));
            addReportingInput();
            const button = document.createElement('button');
            button.formNoValidate = true;
            document.querySelector('form').append(button);

            expect(submit(button).defaultPrevented).toBe(false);
        });
    });

    test('ignores inputs the library does not own and window blur', () => {
        const { input, setBadInput } = addInput('app-input');
        setBadInput(true);

        input.dispatchEvent(new Event('input', { bubbles: true }));
        window.dispatchEvent(new Event('blur'));

        expect(reports).toEqual([]);
    });
});
