import { jest } from '@jest/globals';
import { onDispose, onLoad } from '../../../NTComponents/Scheduler/NTScheduler.razor.js';

class TestPointerEvent extends MouseEvent {
   constructor(type, options = {}) {
      super(type, options);
      Object.defineProperty(this, 'pointerId', { value: options.pointerId ?? 1 });
      Object.defineProperty(this, 'pointerType', { value: options.pointerType ?? 'mouse' });
      Object.defineProperty(this, 'isPrimary', { value: options.isPrimary ?? true });
   }
}

function setRect(element, rect) {
   element.getBoundingClientRect = () => ({
      bottom: rect.top + rect.height,
      height: rect.height,
      left: rect.left,
      right: rect.left + rect.width,
      top: rect.top,
      width: rect.width,
      x: rect.left,
      y: rect.top,
      toJSON: () => rect
   });
}

describe('NTScheduler pointer drag', () => {
   beforeEach(() => {
      global.PointerEvent = TestPointerEvent;
      HTMLElement.prototype.setPointerCapture = jest.fn();
      document.body.innerHTML = `
         <section data-nt-scheduler="true" data-nt-scheduler-drag-enabled="true" data-nt-scheduler-snap-minutes="15">
            <div class="timed-day" data-nt-scheduler-drop-date="2024-06-12" data-nt-scheduler-drop-time="true">
               <button class="time-slot" data-nt-scheduler-drop-slot="0"></button>
               <button class="time-slot" data-nt-scheduler-drop-slot="60"></button>
               <button class="time-slot" data-nt-scheduler-drop-slot="720"></button>
               <article class="event event-timed event-draggable" style="--event-start-minute:0;--event-end-minute:60;--event-lane:1;--event-lane-count:1;" data-nt-scheduler-event-id="42"><span class="resize-handle resize-handle-start" data-nt-scheduler-resize-edge="start"></span><span class="event-title">Design review</span><span class="resize-handle resize-handle-end" data-nt-scheduler-resize-edge="end"></span></article>
               <article class="event event-timed" style="--event-start-minute:60;--event-end-minute:120;--event-lane:1;--event-lane-count:1;" data-nt-scheduler-event-id="99">Customer call</article>
            </div>
         </section>`;
   });

   afterEach(() => {
      onDispose(document.querySelector('[data-nt-scheduler="true"]'));
      jest.restoreAllMocks();
      document.body.innerHTML = '';
   });

   test('creates a preview and drops with snapped minutes using pointer events', () => {
      const scheduler = document.querySelector('[data-nt-scheduler="true"]');
      const eventElement = document.querySelector('[data-nt-scheduler-event-id="42"]');
      const existingEvent = document.querySelector('[data-nt-scheduler-event-id="99"]');
      const dropTarget = document.querySelector('[data-nt-scheduler-drop-date]');
      const activeSlot = document.querySelector('[data-nt-scheduler-drop-slot="60"]');
      const dotNetRef = { invokeMethodAsync: jest.fn().mockResolvedValue(undefined) };
      setRect(eventElement, { left: 20, top: 30, width: 140, height: 48 });
      setRect(dropTarget, { left: 0, top: 100, width: 200, height: 1440 });
      document.elementFromPoint = jest.fn(() => activeSlot);

      onLoad(scheduler, dotNetRef);
      eventElement.dispatchEvent(new PointerEvent('pointerdown', { bubbles: true, button: 0, clientX: 40, clientY: 50 }));
      eventElement.dispatchEvent(new PointerEvent('pointermove', { bubbles: true, button: 0, clientX: 80, clientY: 190 }));

      const preview = document.body.querySelector('.drag-preview');
      const dropIndicator = dropTarget.querySelector('.drop-indicator');
      expect(preview).not.toBeNull();
      expect(preview.parentElement).toBe(document.body);
      expect(preview.style.pointerEvents).toBe('none');
      expect(preview.querySelector('.event-title').style.pointerEvents).toBe('none');
      expect(preview.style.getPropertyValue('--event-start-minute')).toBe('60');
      expect(preview.style.getPropertyValue('--nt-scheduler-preview-x')).toBe('60px');
      expect(preview.style.getPropertyValue('--nt-scheduler-preview-y')).toBe('170px');
      expect(dropIndicator).not.toBeNull();
      expect(dropIndicator.classList.contains('drop-target-active')).toBe(true);
      expect(dropIndicator.style.getPropertyValue('--drop-start-minute')).toBe('60');
      expect(dropIndicator.style.getPropertyValue('--drop-duration-minutes')).toBe('60');
      expect(eventElement.classList.contains('event-dragging')).toBe(true);
      expect(activeSlot.classList.contains('drop-target-active')).toBe(false);
      expect(dropTarget.classList.contains('drop-target-active')).toBe(false);
      expect(existingEvent.style.getPropertyValue('--event-lane-count')).toBe('2');

      eventElement.dispatchEvent(new PointerEvent('pointerup', { bubbles: true, button: 0, clientX: 80, clientY: 190 }));

      expect(dotNetRef.invokeMethodAsync.mock.calls).toEqual([
         ['NotifyEventDroppedAsync', '42', '2024-06-12', 60]
      ]);
      expect(document.body.querySelector('.drag-preview')).toBeNull();
      expect(dropTarget.querySelector('.drop-indicator')).toBeNull();
      expect(eventElement.classList.contains('event-dragging')).toBe(false);
      expect(existingEvent.style.getPropertyValue('--event-lane-count')).toBe('1');
   });

   test('drops using the dragged event start instead of the pointer position', () => {
      const scheduler = document.querySelector('[data-nt-scheduler="true"]');
      const eventElement = document.querySelector('[data-nt-scheduler-event-id="42"]');
      const dropTarget = document.querySelector('[data-nt-scheduler-drop-date]');
      const noonSlot = document.querySelector('[data-nt-scheduler-drop-slot="720"]');
      const dotNetRef = { invokeMethodAsync: jest.fn().mockResolvedValue(undefined) };
      setRect(eventElement, { left: 20, top: 30, width: 140, height: 60 });
      setRect(dropTarget, { left: 0, top: 100, width: 200, height: 1440 });
      document.elementFromPoint = jest.fn(() => noonSlot);

      onLoad(scheduler, dotNetRef);
      eventElement.dispatchEvent(new PointerEvent('pointerdown', { bubbles: true, button: 0, clientX: 40, clientY: 85 }));
      eventElement.dispatchEvent(new PointerEvent('pointermove', { bubbles: true, button: 0, clientX: 80, clientY: 879 }));
      eventElement.dispatchEvent(new PointerEvent('pointerup', { bubbles: true, button: 0, clientX: 80, clientY: 879 }));

      expect(dotNetRef.invokeMethodAsync.mock.calls).toEqual([
         ['NotifyEventDroppedAsync', '42', '2024-06-12', 720]
      ]);
   });

   test('does not start pointer dragging when scheduler dragging is disabled', () => {
      const scheduler = document.querySelector('[data-nt-scheduler="true"]');
      const eventElement = document.querySelector('[data-nt-scheduler-event-id="42"]');
      scheduler.dataset.ntSchedulerDragEnabled = 'false';
      setRect(eventElement, { left: 20, top: 30, width: 140, height: 48 });
      onLoad(scheduler, { invokeMethodAsync: jest.fn().mockResolvedValue(undefined) });

      eventElement.dispatchEvent(new PointerEvent('pointerdown', { bubbles: true, button: 0, clientX: 40, clientY: 50 }));
      eventElement.dispatchEvent(new PointerEvent('pointermove', { bubbles: true, button: 0, clientX: 80, clientY: 190 }));

      expect(document.body.querySelector('.drag-preview')).toBeNull();
      expect(eventElement.classList.contains('event-dragging')).toBe(false);
   });

   test('resizes the bottom edge in day view with snapped minutes', () => {
      const scheduler = document.querySelector('[data-nt-scheduler="true"]');
      const eventElement = document.querySelector('[data-nt-scheduler-event-id="42"]');
      const resizeHandle = eventElement.querySelector('[data-nt-scheduler-resize-edge="end"]');
      const dropTarget = document.querySelector('[data-nt-scheduler-drop-date]');
      const dotNetRef = { invokeMethodAsync: jest.fn().mockResolvedValue(undefined) };
      scheduler.classList.add('nt-scheduler-view-day');
      setRect(eventElement, { left: 20, top: 100, width: 140, height: 60 });
      setRect(dropTarget, { left: 0, top: 100, width: 200, height: 1440 });
      document.elementFromPoint = jest.fn(() => resizeHandle);

      onLoad(scheduler, dotNetRef);
      resizeHandle.dispatchEvent(new PointerEvent('pointerdown', { bubbles: true, button: 0, clientX: 40, clientY: 158 }));
      resizeHandle.dispatchEvent(new PointerEvent('pointermove', { bubbles: true, button: 0, clientX: 40, clientY: 250 }));

      const dropIndicator = dropTarget.querySelector('.drop-indicator');
      expect(document.body.querySelector('.drag-preview')).toBeNull();
      expect(eventElement.classList.contains('event-resizing')).toBe(true);
      expect(eventElement.style.getPropertyValue('--event-end-minute')).toBe('150');
      expect(dropIndicator.style.getPropertyValue('--drop-start-minute')).toBe('0');
      expect(dropIndicator.style.getPropertyValue('--drop-duration-minutes')).toBe('150');

      resizeHandle.dispatchEvent(new PointerEvent('pointerup', { bubbles: true, button: 0, clientX: 40, clientY: 250 }));

      expect(dotNetRef.invokeMethodAsync.mock.calls).toEqual([
         ['NotifyEventResizedAsync', '42', null, 150]
      ]);
      expect(dropTarget.querySelector('.drop-indicator')).toBeNull();
      expect(eventElement.classList.contains('event-resizing')).toBe(false);
   });

   test('resizes from an explicit handle in week view', () => {
      const scheduler = document.querySelector('[data-nt-scheduler="true"]');
      const eventElement = document.querySelector('[data-nt-scheduler-event-id="42"]');
      const resizeHandle = eventElement.querySelector('[data-nt-scheduler-resize-edge="end"]');
      const dropTarget = document.querySelector('[data-nt-scheduler-drop-date]');
      const dotNetRef = { invokeMethodAsync: jest.fn().mockResolvedValue(undefined) };
      setRect(eventElement, { left: 20, top: 100, width: 140, height: 60 });
      setRect(dropTarget, { left: 0, top: 100, width: 200, height: 1440 });
      document.elementFromPoint = jest.fn(() => resizeHandle);

      onLoad(scheduler, dotNetRef);
      resizeHandle.dispatchEvent(new PointerEvent('pointerdown', { bubbles: true, button: 0, clientX: 40, clientY: 158 }));
      resizeHandle.dispatchEvent(new PointerEvent('pointermove', { bubbles: true, button: 0, clientX: 40, clientY: 250 }));
      resizeHandle.dispatchEvent(new PointerEvent('pointerup', { bubbles: true, button: 0, clientX: 40, clientY: 250 }));

      expect(dotNetRef.invokeMethodAsync.mock.calls).toEqual([
         ['NotifyEventResizedAsync', '42', null, 150]
      ]);
   });

   test('drags across an empty timed day to select an event range', () => {
      const scheduler = document.querySelector('[data-nt-scheduler="true"]');
      const dropTarget = document.querySelector('[data-nt-scheduler-drop-date]');
      const startSlot = document.querySelector('[data-nt-scheduler-drop-slot="720"]');
      const dotNetRef = { invokeMethodAsync: jest.fn().mockResolvedValue(undefined) };
      scheduler.dataset.ntSchedulerRangeSelectEnabled = 'true';
      setRect(dropTarget, { left: 0, top: 100, width: 200, height: 1440 });
      document.elementFromPoint = jest.fn(() => startSlot);

      onLoad(scheduler, dotNetRef);
      startSlot.dispatchEvent(new PointerEvent('pointerdown', { bubbles: true, button: 0, clientX: 40, clientY: 820 }));
      startSlot.dispatchEvent(new PointerEvent('pointermove', { bubbles: true, button: 0, clientX: 40, clientY: 910 }));

      const selection = dropTarget.querySelector('.time-range-selection');
      expect(dropTarget.setPointerCapture).toHaveBeenCalledWith(1);
      expect(selection).not.toBeNull();
      expect(selection.style.getPropertyValue('--selection-start-minute')).toBe('720');
      expect(selection.style.getPropertyValue('--selection-end-minute')).toBe('810');

      startSlot.dispatchEvent(new PointerEvent('pointerup', { bubbles: true, button: 0, clientX: 40, clientY: 910 }));

      expect(dotNetRef.invokeMethodAsync.mock.calls).toEqual([
         ['NotifySlotSelectedAsync', '2024-06-12', 720, 810]
      ]);
      expect(dropTarget.querySelector('.time-range-selection')).toBeNull();
   });

   test('leaves an empty slot click targeted at the slot until range dragging starts', () => {
      const scheduler = document.querySelector('[data-nt-scheduler="true"]');
      const dropTarget = document.querySelector('[data-nt-scheduler-drop-date]');
      const startSlot = document.querySelector('[data-nt-scheduler-drop-slot="720"]');
      const dotNetRef = { invokeMethodAsync: jest.fn().mockResolvedValue(undefined) };
      scheduler.dataset.ntSchedulerRangeSelectEnabled = 'true';
      setRect(dropTarget, { left: 0, top: 100, width: 200, height: 1440 });

      onLoad(scheduler, dotNetRef);
      startSlot.dispatchEvent(new PointerEvent('pointerdown', { bubbles: true, button: 0, clientX: 40, clientY: 820 }));

      expect(dropTarget.setPointerCapture).not.toHaveBeenCalled();

      startSlot.dispatchEvent(new PointerEvent('pointerup', { bubbles: true, button: 0, clientX: 40, clientY: 820 }));
      expect(dotNetRef.invokeMethodAsync).not.toHaveBeenCalled();
   });

   test('resizes the top edge in day view without going below fifteen minutes', () => {
      const scheduler = document.querySelector('[data-nt-scheduler="true"]');
      const eventElement = document.querySelector('[data-nt-scheduler-event-id="42"]');
      const resizeHandle = eventElement.querySelector('[data-nt-scheduler-resize-edge="start"]');
      const dropTarget = document.querySelector('[data-nt-scheduler-drop-date]');
      const dotNetRef = { invokeMethodAsync: jest.fn().mockResolvedValue(undefined) };
      scheduler.classList.add('nt-scheduler-view-day');
      eventElement.style.setProperty('--event-start-minute', '60');
      eventElement.style.setProperty('--event-end-minute', '120');
      setRect(eventElement, { left: 20, top: 160, width: 140, height: 60 });
      setRect(dropTarget, { left: 0, top: 100, width: 200, height: 1440 });
      document.elementFromPoint = jest.fn(() => resizeHandle);

      onLoad(scheduler, dotNetRef);
      resizeHandle.dispatchEvent(new PointerEvent('pointerdown', { bubbles: true, button: 0, clientX: 40, clientY: 162 }));
      resizeHandle.dispatchEvent(new PointerEvent('pointermove', { bubbles: true, button: 0, clientX: 40, clientY: 216 }));

      const dropIndicator = dropTarget.querySelector('.drop-indicator');
      expect(eventElement.style.getPropertyValue('--event-start-minute')).toBe('105');
      expect(dropIndicator.style.getPropertyValue('--drop-start-minute')).toBe('105');
      expect(dropIndicator.style.getPropertyValue('--drop-duration-minutes')).toBe('15');

      resizeHandle.dispatchEvent(new PointerEvent('pointerup', { bubbles: true, button: 0, clientX: 40, clientY: 216 }));

      expect(dotNetRef.invokeMethodAsync.mock.calls).toEqual([
         ['NotifyEventResizedAsync', '42', 105, null]
      ]);
   });
});

describe('NTScheduler keyboard', () => {
   let scheduler;
   let dotNetRef;

   const timeSlot = (day, hour) => scheduler.querySelectorAll('.timed-day')[day].querySelectorAll('.time-slot')[hour];
   const monthDay = index => scheduler.querySelectorAll('.month-day')[index];
   const selectedHours = () => Array.from(scheduler.querySelectorAll('[aria-selected="true"]'), slot => Number(slot.dataset.ntSchedulerDropSlot) / 60);
   const press = (key, options = {}) => {
      const event = new KeyboardEvent('keydown', { bubbles: true, cancelable: true, key, ...options });
      document.activeElement.dispatchEvent(event);
      return event;
   };

   beforeEach(() => {
      const days = Array.from({ length: 7 }, (_, day) => `
         <div class="timed-day" data-nt-scheduler-drop-date="2024-06-1${day}" data-nt-scheduler-drop-time="true">
            <div role="listbox">${Array.from({ length: 24 }, (_, hour) => `<div class="time-slot" role="option" tabindex="${day === 0 && hour === 8 ? 0 : -1}" data-nt-scheduler-drop-slot="${hour * 60}"></div>`).join('')}</div>
            <div class="event" role="button" tabindex="0" data-nt-scheduler-event-id="${day}"><button class="inner">Join</button></div>
         </div>`).join('');
      const month = Array.from({ length: 42 }, (_, index) => `<div class="month-day" role="button" tabindex="${index === 0 ? 0 : -1}"></div>`).join('');
      document.body.innerHTML = `
         <section data-nt-scheduler="true" data-nt-scheduler-range-select-enabled="true" data-nt-scheduler-slot-click-enabled="true">
            <div class="all-day-grid">${Array.from({ length: 7 }, (_, index) => `<div class="all-day-drop-zone" role="button" tabindex="${index === 0 ? 0 : -1}"></div>`).join('')}</div>
            <div class="timed-days">${days}</div>
            <div class="month-view">${month}</div>
         </section>`;
      scheduler = document.querySelector('[data-nt-scheduler="true"]');
      dotNetRef = { invokeMethodAsync: jest.fn().mockResolvedValue(undefined) };
      onLoad(scheduler, dotNetRef);
   });

   afterEach(() => {
      onDispose(scheduler);
      document.body.innerHTML = '';
   });

   test('arrow keys move one hour or one day and stop at the edges', () => {
      timeSlot(0, 8).focus();
      expect(press('ArrowDown').defaultPrevented).toBe(true);
      expect(document.activeElement).toBe(timeSlot(0, 9));
      press('ArrowRight');
      expect(document.activeElement).toBe(timeSlot(1, 9));
      press('ArrowUp');
      press('ArrowLeft');
      expect(document.activeElement).toBe(timeSlot(0, 8));

      press('ArrowLeft');
      expect(document.activeElement).toBe(timeSlot(0, 8));
      timeSlot(0, 23).focus();
      press('ArrowDown');
      expect(document.activeElement).toBe(timeSlot(0, 23));
      timeSlot(6, 5).focus();
      press('ArrowRight');
      expect(document.activeElement).toBe(timeSlot(6, 5));
   });

   test.each(['ArrowLeft', 'Home'])('%s scrolls the newly focused slot into view', key => {
      timeSlot(1, 8).focus();
      const target = key === 'Home' ? timeSlot(1, 0) : timeSlot(0, 8);
      target.scrollIntoView = jest.fn();
      press(key);

      expect(target.scrollIntoView).toHaveBeenCalledWith({ block: 'nearest', inline: 'nearest' });
   });

   test('left and right follow the reading direction', () => {
      // jsdom does not inherit direction, so it is set on the slot itself.
      timeSlot(0, 8).style.direction = 'rtl';
      timeSlot(0, 8).focus();
      press('ArrowLeft');
      expect(document.activeElement).toBe(timeSlot(1, 8));
   });

   test('month days move by day and by week', () => {
      monthDay(6).focus();
      press('ArrowRight');
      expect(document.activeElement).toBe(monthDay(7));
      press('ArrowDown');
      expect(document.activeElement).toBe(monthDay(14));
      press('ArrowUp');
      press('ArrowUp');
      press('ArrowUp');
      expect(document.activeElement).toBe(monthDay(0));
   });

   test('all-day zones move by day and ignore up and down', () => {
      const zones = scheduler.querySelectorAll('.all-day-drop-zone');
      zones[0].focus();
      press('ArrowRight');
      expect(document.activeElement).toBe(zones[1]);
      press('ArrowDown');
      press('ArrowUp');
      expect(document.activeElement).toBe(zones[1]);
   });

   test('Home and End move to the first and last hour of the same day', () => {
      timeSlot(2, 9).focus();
      expect(press('End').defaultPrevented).toBe(true);
      expect(document.activeElement).toBe(timeSlot(2, 23));
      press('End');
      expect(document.activeElement).toBe(timeSlot(2, 23));
      expect(press('Home').defaultPrevented).toBe(true);
      expect(document.activeElement).toBe(timeSlot(2, 0));
      press('Home');
      expect(document.activeElement).toBe(timeSlot(2, 0));
   });

   test('Home and End move to the first and last day of the same week', () => {
      monthDay(16).focus();
      press('End');
      expect(document.activeElement).toBe(monthDay(20));
      press('Home');
      expect(document.activeElement).toBe(monthDay(14));

      const zones = scheduler.querySelectorAll('.all-day-drop-zone');
      zones[3].focus();
      press('End');
      expect(document.activeElement).toBe(zones[6]);
      press('Home');
      expect(document.activeElement).toBe(zones[0]);
   });

   test('Home and End stay on the only all-day zone in day view', () => {
      const zones = scheduler.querySelectorAll('.all-day-drop-zone');
      zones.forEach((zone, index) => index > 0 && zone.remove());
      zones[0].focus();
      press('End');
      expect(document.activeElement).toBe(zones[0]);
      press('Home');
      expect(document.activeElement).toBe(zones[0]);
   });

   test('Home and End with Ctrl are left to the browser', () => {
      timeSlot(2, 9).focus();
      expect(press('Home', { ctrlKey: true }).defaultPrevented).toBe(false);
      expect(press('End', { ctrlKey: true }).defaultPrevented).toBe(false);
      expect(document.activeElement).toBe(timeSlot(2, 9));
   });

   test('focus keeps one tab stop per group and leaves events in the tab order', () => {
      timeSlot(3, 10).focus();

      expect(Array.from(scheduler.querySelectorAll('.time-slot[tabindex="0"]'))).toEqual([timeSlot(3, 10)]);
      expect(scheduler.querySelectorAll('.event[tabindex="0"]')).toHaveLength(7);
      expect(monthDay(0).tabIndex).toBe(0);
   });

   test.each(['Enter', ' '])('%p clicks the focused slot at its start', key => {
      const clicks = [];
      const slot = timeSlot(2, 9);
      setRect(slot, { left: 30, top: 200, width: 100, height: 56 });
      slot.addEventListener('click', event => clicks.push([event.clientX, event.clientY]));
      slot.focus();

      expect(press(key).defaultPrevented).toBe(true);
      press(key, { repeat: true });

      expect(clicks).toEqual([[30, 200]]);
      expect(dotNetRef.invokeMethodAsync).not.toHaveBeenCalled();
   });

   test('Enter selects one hour when only range selection is enabled', () => {
      scheduler.dataset.ntSchedulerSlotClickEnabled = 'false';
      timeSlot(2, 23).focus();
      press('Enter');

      expect(dotNetRef.invokeMethodAsync.mock.calls).toEqual([['NotifySlotSelectedAsync', '2024-06-12', 1380, 1440]]);
   });

   test('Shift with Up or Down extends a range from its anchor and Enter selects it', () => {
      timeSlot(2, 9).focus();
      press('ArrowDown', { shiftKey: true });
      press('ArrowDown', { shiftKey: true });
      expect(selectedHours()).toEqual([9, 10, 11]);
      press('ArrowUp', { shiftKey: true });
      press('ArrowUp', { shiftKey: true });
      press('ArrowUp', { shiftKey: true });
      expect(selectedHours()).toEqual([8, 9]);

      press('Enter');
      expect(dotNetRef.invokeMethodAsync.mock.calls).toEqual([['NotifySlotSelectedAsync', '2024-06-12', 480, 600]]);
      expect(selectedHours()).toEqual([]);
   });

   test('Shift with Home or End extends a range to the edge of the day', () => {
      timeSlot(2, 21).focus();
      press('End', { shiftKey: true });
      expect(selectedHours()).toEqual([21, 22, 23]);
      press('Enter');
      expect(dotNetRef.invokeMethodAsync.mock.calls).toEqual([['NotifySlotSelectedAsync', '2024-06-12', 1260, 1440]]);

      timeSlot(2, 2).focus();
      press('Home', { shiftKey: true });
      expect(selectedHours()).toEqual([0, 1, 2]);
   });

   test.each([
      ['Escape', () => press('Escape')],
      ['a plain move', () => press('ArrowDown')],
      ['moving to another day', () => press('ArrowRight', { shiftKey: true })],
      ['leaving the scheduler', () => document.activeElement.blur()]
   ])('%s cancels an extended range', (_, cancel) => {
      timeSlot(2, 9).focus();
      press('ArrowDown', { shiftKey: true });
      cancel();

      expect(selectedHours()).toEqual([]);
   });

   test('Shift does not extend a range when range selection is off', () => {
      scheduler.dataset.ntSchedulerRangeSelectEnabled = 'false';
      timeSlot(2, 9).focus();
      press('ArrowDown', { shiftKey: true });

      expect(document.activeElement).toBe(timeSlot(2, 10));
      expect(selectedHours()).toEqual([]);
   });

   test('Enter and Space click a focused event but not one whose inner control has focus', () => {
      const eventElement = scheduler.querySelector('.event');
      const onClick = jest.fn();
      eventElement.addEventListener('click', onClick);

      eventElement.focus();
      press('Enter');
      press(' ');
      expect(onClick).toHaveBeenCalledTimes(2);

      eventElement.querySelector('.inner').focus();
      expect(press('Enter').defaultPrevented).toBe(false);
      expect(onClick).toHaveBeenCalledTimes(2);
   });

   test('leaves slots that are not focusable alone', () => {
      const slot = timeSlot(0, 8);
      slot.removeAttribute('tabindex');
      const event = new KeyboardEvent('keydown', { bubbles: true, cancelable: true, key: 'ArrowDown' });
      slot.dispatchEvent(event);

      expect(event.defaultPrevented).toBe(false);
   });
});
