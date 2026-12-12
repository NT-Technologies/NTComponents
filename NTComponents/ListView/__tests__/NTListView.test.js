import { NTListViewElement, onLoad, onDispose } from '../NTListView.razor.js';
import { jest } from '@jest/globals';

const itemHeight = 50;

describe('NTListView', () => {
  beforeAll(() => {
    if (!customElements.get('nt-list-view')) {
      customElements.define('nt-list-view', NTListViewElement);
    }
  });

  beforeEach(() => {
    document.body.innerHTML = '';
  });

  /**
   * Builds the markup NTListView.razor renders. `tabStops` mirrors the .NET tab-stop choice (tabindex 0 on one item, -1 on the rest);
   * `disabled` lists item positions rendered with aria-disabled and no tabindex.
   */
  function createList({ count = 4, reorder = true, disabled = [], tabStops = true, names = ['A', 'B', 'C', 'D', 'E'] } = {}) {
    const list = document.createElement('nt-list-view');
    if (reorder) {
      list.dataset.reorder = 'true';
      list.dataset.announcement = 'Moved to position {0} of {1}.';
    }
    list.dataset.count = String(count);
    const scroll = document.createElement('div');
    scroll.className = 'nt-list-view-scroll';
    const ul = document.createElement('ul');
    ul.className = 'nt-list-view-items';
    const items = [];
    for (let i = 0; i < count; i++) {
      const li = document.createElement('li');
      li.className = 'nt-list-item';
      li.dataset.ntViewIndex = String(i);
      li.textContent = names[i];
      if (disabled.includes(i)) {
        li.setAttribute('aria-disabled', 'true');
      }
      else if (tabStops) {
        li.setAttribute('tabindex', i === 0 ? '0' : '-1');
      }
      if (i === 0) li.classList.add('nt-list-item-first');
      if (i === count - 1) li.classList.add('nt-list-item-last');
      const handle = document.createElement('span');
      handle.dataset.ntViewDragHandle = '';
      li.append(handle);
      Object.defineProperty(li, 'offsetTop', { configurable: true, get: () => ul.children.length && Array.from(ul.children).indexOf(li) * itemHeight });
      Object.defineProperty(li, 'offsetHeight', { configurable: true, value: itemHeight });
      ul.append(li);
      items.push(li);
    }
    scroll.append(ul);
    list.append(scroll);
    const live = document.createElement('div');
    live.className = 'nt-list-view-live';
    list.append(live);
    ul.getBoundingClientRect = () => ({ top: 0, bottom: count * itemHeight, left: 0, right: 100, width: 100, height: count * itemHeight });
    document.body.append(list);
    return { list, ul, items, live, handles: items.map(li => li.querySelector('[data-nt-view-drag-handle]')) };
  }

  const order = ul => Array.from(ul.children).map(li => li.firstChild.textContent);
  const indices = ul => Array.from(ul.children).map(li => li.dataset.ntViewIndex);
  const key = (target, key, init = {}) => {
    const event = new KeyboardEvent('keydown', { key, bubbles: true, cancelable: true, ...init });
    target.dispatchEvent(event);
    return event;
  };
  const pointer = (target, type, clientY, pointerId = 1) => target.dispatchEvent(new PointerEvent(type, { bubbles: true, cancelable: true, clientY, pointerId, pointerType: 'mouse', button: 0 }));
  const flush = () => new Promise(resolve => setTimeout(resolve, 0));
  const fakeRef = (impl = async () => undefined) => ({ invokeMethodAsync: jest.fn(impl) });

  describe('roving focus', () => {
    it('moves focus and the single tab stop with the arrow keys', () => {
      const { items } = createList();
      items[0].focus();

      key(items[0], 'ArrowDown');
      expect(document.activeElement).toBe(items[1]);
      expect(items.map(li => li.tabIndex)).toEqual([-1, 0, -1, -1]);

      key(items[1], 'ArrowRight');
      expect(document.activeElement).toBe(items[2]);
      key(items[2], 'ArrowUp');
      key(items[1], 'ArrowLeft');
      expect(document.activeElement).toBe(items[0]);
      expect(items.map(li => li.tabIndex)).toEqual([0, -1, -1, -1]);
    });

    it('wraps from the last item to the first and from the first to the last', () => {
      const { items } = createList();
      items[3].focus();

      key(items[3], 'ArrowDown');
      expect(document.activeElement).toBe(items[0]);
      key(items[0], 'ArrowUp');
      expect(document.activeElement).toBe(items[3]);
    });

    it('jumps to the first and last items with Home and End', () => {
      const { items } = createList();
      items[1].focus();

      key(items[1], 'End');
      expect(document.activeElement).toBe(items[3]);
      key(items[3], 'Home');
      expect(document.activeElement).toBe(items[0]);
    });

    it('skips disabled items', () => {
      const { items } = createList({ disabled: [1] });
      items[0].focus();

      key(items[0], 'ArrowDown');

      expect(document.activeElement).toBe(items[2]);
    });

    it('prevents the default scroll for handled keys but leaves unrelated keys alone', () => {
      const { items } = createList();
      items[0].focus();

      expect(key(items[0], 'ArrowDown').defaultPrevented).toBe(true);
      expect(key(items[1], 'a').defaultPrevented).toBe(false);
      expect(key(items[1], 'ArrowDown', { ctrlKey: true }).defaultPrevented).toBe(false);
    });

    it('does not take arrow keys from editable controls inside an item', () => {
      const { items } = createList();
      const input = document.createElement('input');
      items[0].append(input);
      input.focus();

      const event = key(input, 'ArrowDown');

      expect(event.defaultPrevented).toBe(false);
      expect(document.activeElement).toBe(input);
    });

    it('makes the first enabled item the tab stop when none is marked', () => {
      const { items } = createList({ count: 3, tabStops: false });
      items.forEach(li => li.setAttribute('tabindex', '-1'));
      items[0].setAttribute('aria-disabled', 'true');
      document.body.innerHTML = '';
      document.body.append(items[0].closest('nt-list-view'));

      expect(items.map(li => li.tabIndex)).toEqual([-1, 0, -1]);
    });

    it('moves the tab stop to an item focused by a click or script', () => {
      const { items } = createList();

      items[2].focus();

      expect(items.map(li => li.tabIndex)).toEqual([-1, -1, 0, -1]);
    });

    it('keeps the focused item as the only tab stop after a render marks another item', () => {
      const { list, items } = createList();
      items[2].focus();
      items[0].tabIndex = 0;

      list.update();

      expect(items.map(li => li.tabIndex)).toEqual([-1, -1, 0, -1]);
    });

    it('moves focus between the controls inside items of a multi-action list', () => {
      const { items } = createList({ tabStops: false });
      const buttons = items.map(li => li.appendChild(document.createElement('button')));
      buttons[0].focus();

      key(buttons[0], 'ArrowDown');

      expect(document.activeElement).toBe(buttons[1]);
    });
  });

  describe('activation', () => {
    it.each([['Enter'], [' ']])('clicks the focused item for %j', pressed => {
      const { items } = createList();
      const clicked = jest.fn();
      items[2].addEventListener('click', clicked);

      const event = key(items[2], pressed);

      expect(clicked).toHaveBeenCalledTimes(1);
      expect(event.defaultPrevented).toBe(true);
    });

    it('does not click a disabled item', () => {
      const { items } = createList();
      items[2].setAttribute('aria-disabled', 'true');
      const clicked = jest.fn();
      items[2].addEventListener('click', clicked);

      key(items[2], 'Enter');

      expect(clicked).not.toHaveBeenCalled();
    });

    it('leaves Enter on a control inside the item to that control', () => {
      const { items } = createList();
      const button = items[1].appendChild(document.createElement('button'));
      const clicked = jest.fn();
      items[1].addEventListener('click', clicked);

      key(button, 'Enter');

      expect(clicked).not.toHaveBeenCalled();
    });
  });

  describe('keyboard reorder', () => {
    it('moves the item in the page, renumbers positions, moves the first and last shapes, announces and keeps focus', () => {
      const { list, ul, items, live } = createList();
      const moved = jest.fn();
      list.addEventListener('ntlistitemmove', event => moved(event.detail));
      items[0].focus();

      const event = key(items[0], 'ArrowDown', { altKey: true });

      expect(event.defaultPrevented).toBe(true);
      expect(moved).toHaveBeenCalledWith({ fromIndex: 0, toIndex: 1 });
      expect(order(ul)).toEqual(['B', 'A', 'C', 'D']);
      expect(indices(ul)).toEqual(['0', '1', '2', '3']);
      expect(ul.children[0]).toBe(items[1]);
      expect(items[1].classList.contains('nt-list-item-first')).toBe(true);
      expect(items[0].classList.contains('nt-list-item-first')).toBe(false);
      expect(ul.children[3].classList.contains('nt-list-item-last')).toBe(true);
      expect(live.textContent).toBe('Moved to position 2 of 4.');
      expect(document.activeElement).toBe(items[0]);
    });

    it('moves an item up and moves the last shape with the last position', () => {
      const { ul, items } = createList();
      items[3].focus();

      key(items[3], 'ArrowUp', { altKey: true });

      expect(order(ul)).toEqual(['A', 'B', 'D', 'C']);
      expect(indices(ul)).toEqual(['0', '1', '2', '3']);
      expect(items[2].classList.contains('nt-list-item-last')).toBe(true);
      expect(items[3].classList.contains('nt-list-item-last')).toBe(false);
    });

    it('does nothing at the ends of the list', () => {
      const { list, ul, items, live } = createList();
      const moved = jest.fn();
      list.addEventListener('ntlistitemmove', moved);

      key(items[0], 'ArrowUp', { altKey: true });
      key(items[3], 'ArrowDown', { altKey: true });

      expect(moved).not.toHaveBeenCalled();
      expect(order(ul)).toEqual(['A', 'B', 'C', 'D']);
      expect(live.textContent).toBe('');
    });

    it('lets a listener cancel the move with preventDefault', () => {
      const { list, ul, items, live } = createList();
      const ref = fakeRef();
      onLoad(list, ref);
      list.addEventListener('ntlistitemmove', event => event.preventDefault());

      key(items[0], 'ArrowDown', { altKey: true });

      expect(order(ul)).toEqual(['A', 'B', 'C', 'D']);
      expect(ref.invokeMethodAsync).not.toHaveBeenCalled();
      expect(live.textContent).toBe('');
    });

    it('does not move disabled items or lists that do not allow reordering', () => {
      const disabled = createList({ disabled: [1] });
      const plain = createList({ reorder: false });
      const moved = jest.fn();
      document.addEventListener('ntlistitemmove', moved);

      key(disabled.items[1], 'ArrowDown', { altKey: true });
      key(plain.items[0], 'ArrowDown', { altKey: true });
      document.removeEventListener('ntlistitemmove', moved);

      expect(moved).not.toHaveBeenCalled();
      expect(order(disabled.ul)).toEqual(['A', 'B', 'C', 'D']);
      expect(order(plain.ul)).toEqual(['A', 'B', 'C', 'D']);
    });

    it('leaves Alt+Arrow to editable controls inside the item', () => {
      const { list, ul, items } = createList();
      const input = items[0].appendChild(document.createElement('input'));
      const moved = jest.fn();
      list.addEventListener('ntlistitemmove', moved);

      key(input, 'ArrowDown', { altKey: true });

      expect(moved).not.toHaveBeenCalled();
      expect(order(ul)).toEqual(['A', 'B', 'C', 'D']);
    });

    it('commits through the .NET reference instead of moving the DOM', async () => {
      const { list, ul, items } = createList();
      const ref = fakeRef();
      onLoad(list, ref);

      key(items[1], 'ArrowDown', { altKey: true });
      await flush();

      expect(ref.invokeMethodAsync).toHaveBeenCalledTimes(1);
      expect(ref.invokeMethodAsync).toHaveBeenCalledWith('MoveItemAsync', 1, 2);
      expect(order(ul)).toEqual(['A', 'B', 'C', 'D']);
    });

    it('keeps the list in its order when the .NET call fails and accepts the next move', async () => {
      const { list, ul, items, live } = createList();
      const ref = fakeRef();
      ref.invokeMethodAsync.mockRejectedValueOnce(new Error('circuit disconnected'));
      onLoad(list, ref);

      key(items[1], 'ArrowDown', { altKey: true });
      await flush();
      expect(order(ul)).toEqual(['A', 'B', 'C', 'D']);

      key(items[1], 'ArrowUp', { altKey: true });
      await flush();
      expect(ref.invokeMethodAsync).toHaveBeenLastCalledWith('MoveItemAsync', 1, 0);
      expect(live.textContent).toBe('Moved to position 1 of 4.');
    });

    it('ignores an object that is not a .NET reference and moves the DOM instead', () => {
      const { list, ul, items } = createList();
      onLoad(list, {});

      key(items[0], 'ArrowDown', { altKey: true });

      expect(order(ul)).toEqual(['B', 'A', 'C', 'D']);
    });

    it('stops handling keys after onDispose', () => {
      const { list, ul, items } = createList();

      onDispose(list);
      key(items[0], 'ArrowDown', { altKey: true });

      expect(order(ul)).toEqual(['A', 'B', 'C', 'D']);
    });
  });

  describe('pointer drag', () => {
    function drag(handle, from, ...moves) {
      pointer(handle, 'pointerdown', from);
      moves.forEach(y => pointer(handle, 'pointermove', y));
    }

    it('commits the index past the sibling midpoints the item was dragged over', async () => {
      const { list, items, handles, ul } = createList();
      const ref = fakeRef();
      onLoad(list, ref);
      const moved = jest.fn();
      list.addEventListener('ntlistitemmove', event => moved(event.detail));

      drag(handles[0], 25, 80, 130);
      expect(list.classList.contains('nt-list-view-dragging')).toBe(true);
      expect(items[0].classList.contains('nt-list-item-dragged')).toBe(true);
      expect(items[0].style.transform).toBe('translateY(105px)');
      expect(items[1].style.transform).toBe('translateY(-50px)');
      expect(items[2].style.transform).toBe('translateY(-50px)');
      expect(items[3].style.transform).toBe('');
      pointer(handles[0], 'pointerup', 130);
      await flush();

      expect(moved).toHaveBeenCalledWith({ fromIndex: 0, toIndex: 2 });
      expect(ref.invokeMethodAsync).toHaveBeenCalledWith('MoveItemAsync', 0, 2);
      expect(order(ul)).toEqual(['A', 'B', 'C', 'D']);
      expect(list.classList.contains('nt-list-view-dragging')).toBe(false);
      expect(items[0].classList.contains('nt-list-item-dragged')).toBe(false);
      expect(items.every(li => li.style.transform === '')).toBe(true);
    });

    it('clears the drag offsets as soon as .NET reorders the items, before the call returns', async () => {
      const { list, items, handles, ul } = createList();
      let offsetsAfterReorder;
      onLoad(list, fakeRef(async () => {
        ul.insertBefore(items[0], items[3]);
        await Promise.resolve();
        offsetsAfterReorder = items.map(li => li.style.transform);
      }));

      drag(handles[0], 25, 80, 130);
      pointer(handles[0], 'pointerup', 130);
      await flush();

      expect(offsetsAfterReorder).toEqual(['', '', '', '']);
    });

    it('drags upward past a sibling midpoint', async () => {
      const { list, handles } = createList();
      const ref = fakeRef();
      onLoad(list, ref);

      drag(handles[3], 175, 120, 60);
      pointer(handles[3], 'pointerup', 60);
      await flush();

      expect(ref.invokeMethodAsync).toHaveBeenCalledWith('MoveItemAsync', 3, 1);
    });

    it('moves the element in the page when there is no .NET reference', () => {
      const { ul, handles, live } = createList();

      drag(handles[0], 25, 130);
      pointer(handles[0], 'pointerup', 130);

      expect(order(ul)).toEqual(['B', 'C', 'A', 'D']);
      expect(indices(ul)).toEqual(['0', '1', '2', '3']);
      expect(live.textContent).toBe('Moved to position 3 of 4.');
    });

    it('does not commit a drag that stays short of the next midpoint', () => {
      const { list, ul, handles } = createList();
      const moved = jest.fn();
      list.addEventListener('ntlistitemmove', moved);

      drag(handles[0], 25, 60);
      pointer(handles[0], 'pointerup', 60);

      expect(moved).not.toHaveBeenCalled();
      expect(order(ul)).toEqual(['A', 'B', 'C', 'D']);
    });

    it.each([['pointercancel'], ['Escape']])('abandons the drag on %s', type => {
      const { list, ul, items, handles } = createList();
      const moved = jest.fn();
      list.addEventListener('ntlistitemmove', moved);

      drag(handles[0], 25, 130);
      if (type === 'Escape') {
        key(items[0], 'Escape');
      }
      else {
        pointer(handles[0], type, 130);
      }
      pointer(handles[0], 'pointerup', 130);

      expect(moved).not.toHaveBeenCalled();
      expect(order(ul)).toEqual(['A', 'B', 'C', 'D']);
      expect(items.every(li => li.style.transform === '')).toBe(true);
      expect(list.classList.contains('nt-list-view-dragging')).toBe(false);
    });

    it('cannot start on a disabled item, on a list that does not reorder, or with a secondary mouse button', () => {
      const disabled = createList({ disabled: [0] });
      const plain = createList({ reorder: false });
      const normal = createList();

      drag(disabled.handles[0], 25, 130);
      drag(plain.handles[0], 25, 130);
      normal.handles[0].dispatchEvent(new PointerEvent('pointerdown', { bubbles: true, clientY: 25, pointerId: 1, pointerType: 'mouse', button: 2 }));

      expect(disabled.list.classList.contains('nt-list-view-dragging')).toBe(false);
      expect(plain.list.classList.contains('nt-list-view-dragging')).toBe(false);
      expect(normal.list.classList.contains('nt-list-view-dragging')).toBe(false);
    });

    it('cancels an in-progress drag when the list is removed from the page', () => {
      const { list, items, handles } = createList();

      drag(handles[0], 25, 130);
      list.remove();

      expect(list.classList.contains('nt-list-view-dragging')).toBe(false);
      expect(items[0].classList.contains('nt-list-item-dragged')).toBe(false);
    });

    it('lets a listener cancel the drop and clears the shifts', () => {
      const { list, ul, items, handles } = createList();
      list.addEventListener('ntlistitemmove', event => event.preventDefault());

      drag(handles[0], 25, 130);
      pointer(handles[0], 'pointerup', 130);

      expect(order(ul)).toEqual(['A', 'B', 'C', 'D']);
      expect(items.every(li => li.style.transform === '')).toBe(true);
    });
  });

  describe('drag handle clicks', () => {
    it('does not reach the item click listener', () => {
      const { items, handles } = createList();
      const clicked = jest.fn();
      items[0].addEventListener('click', clicked);

      handles[0].click();

      expect(clicked).not.toHaveBeenCalled();
    });

    it('still lets clicks on the item body through', () => {
      const { items } = createList();
      const clicked = jest.fn();
      items[0].addEventListener('click', clicked);

      items[0].click();

      expect(clicked).toHaveBeenCalledTimes(1);
    });
  });
});
