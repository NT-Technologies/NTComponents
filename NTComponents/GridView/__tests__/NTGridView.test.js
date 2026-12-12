import { NTGridViewElement, onLoad, onUpdate, onDispose, packMasonry } from '../NTGridView.razor.js';
import { jest } from '@jest/globals';

const cell = 100;

describe('NTGridView', () => {
  beforeAll(() => {
    if (!customElements.get('nt-grid-view')) {
      customElements.define('nt-grid-view', NTGridViewElement);
    }
  });

  beforeEach(() => {
    document.body.innerHTML = '';
    // Frames never fire on their own, so each test drives syncScrollState explicitly.
    jest.spyOn(window, 'requestAnimationFrame').mockImplementation(() => 1);
    jest.spyOn(window, 'cancelAnimationFrame').mockImplementation(() => undefined);
  });

  afterEach(() => {
    jest.restoreAllMocks();
  });

  /**
   * Builds the markup NTGridView.razor renders, laid out as a grid of `columns` 100px cells. Positions follow each item's place in
   * the list, so they update when items move, or follow the column and offset the script sets in masonry. `scroll` sets the scroll
   * container's metrics and `heights` the cards' heights.
   */
  function createGrid({ count = 7, columns = 3, reorder = true, hasMore = false, prefetchRows = 1, disabled = [], scroll = {}, masonry = false, heights = [] } = {}) {
    const grid = document.createElement('nt-grid-view');
    if (masonry) {
      grid.className = 'nt-grid-view-masonry';
    }
    if (reorder) {
      grid.dataset.reorder = 'true';
      grid.dataset.announcement = 'Moved to position {0} of {1}.';
    }
    if (hasMore) {
      grid.dataset.hasMore = 'true';
    }
    grid.dataset.count = String(count);
    grid.dataset.prefetchRows = String(prefetchRows);
    grid.dataset.reset = '0';

    const scroller = document.createElement('div');
    scroller.className = 'nt-grid-view-scroll';
    let scrollTop = scroll.top ?? 0;
    Object.defineProperty(scroller, 'scrollTop', { configurable: true, get: () => scrollTop, set: value => { scrollTop = value; } });
    Object.defineProperty(scroller, 'clientHeight', { configurable: true, get: () => scroll.clientHeight ?? 300 });
    Object.defineProperty(scroller, 'scrollHeight', { configurable: true, get: () => scroll.scrollHeight ?? 300 });
    scroller.scrollTo = jest.fn(({ top }) => { scrollTop = top; });
    Object.defineProperty(scroller, 'getBoundingClientRect', { configurable: true, value: () => ({ left: 0, top: 0, width: columns * cell, height: scroll.clientHeight ?? 300 }) });

    const ul = document.createElement('ul');
    ul.className = 'nt-grid-view-items';
    // Masonry reads the resolved tracks, gaps, and padding; jsdom resolves inline styles only.
    ul.style.gridTemplateColumns = Array.from({ length: columns }, () => `${cell}px`).join(' ');
    ul.style.columnGap = '0px';
    ul.style.rowGap = '8px';
    ul.style.paddingTop = '16px';
    Object.defineProperty(ul, 'offsetHeight', { configurable: true, get: () => Math.ceil(ul.children.length / columns) * cell });
    Object.defineProperty(ul, 'getBoundingClientRect', { configurable: true, value: () => ({ left: 0, top: -scrollTop, width: columns * cell, height: 0 }) });
    const position = li => Array.from(ul.children).indexOf(li);
    const items = Array.from({ length: count }, (_, i) => {
      const li = document.createElement('li');
      li.className = 'nt-grid-view-item';
      li.dataset.ntViewIndex = String(i);
      li.tabIndex = i === 0 ? 0 : -1;
      li.textContent = `Card ${i}`;
      if (disabled.includes(i)) {
        li.setAttribute('aria-disabled', 'true');
        li.removeAttribute('tabindex');
      }
      Object.defineProperty(li, 'offsetLeft', { configurable: true, get: () => (position(li) % columns) * cell });
      Object.defineProperty(li, 'offsetTop', { configurable: true, get: () => Math.floor(position(li) / columns) * cell });
      Object.defineProperty(li, 'offsetWidth', { configurable: true, value: cell });
      Object.defineProperty(li, 'offsetHeight', { configurable: true, value: heights[i] ?? cell });
      Object.defineProperty(li, 'getBoundingClientRect', {
        configurable: true,
        value: () => li.style.top
          ? { left: (Number(li.style.gridColumnStart) - 1) * cell, top: Number.parseFloat(li.style.top) - scrollTop, width: cell, height: li.offsetHeight }
          : { left: li.offsetLeft, top: li.offsetTop - scrollTop, width: cell, height: li.offsetHeight }
      });
      if (reorder) {
        const handle = document.createElement('span');
        handle.dataset.ntViewDragHandle = '';
        li.append(handle);
      }
      ul.append(li);
      return li;
    });
    scroller.append(ul);
    grid.append(scroller);

    const back = document.createElement('button');
    back.dataset.ntGridViewBackToTop = 'true';
    grid.append(back);
    const live = document.createElement('div');
    live.className = 'nt-grid-view-live';
    grid.append(live);
    document.body.append(grid);
    return { grid, scroller, ul, items, back, live, handles: items.map(li => li.querySelector('[data-nt-view-drag-handle]')) };
  }

  const order = ul => Array.from(ul.children).map(li => li.textContent);
  const key = (target, key, init = {}) => {
    const event = new KeyboardEvent('keydown', { key, bubbles: true, cancelable: true, ...init });
    target.dispatchEvent(event);
    return event;
  };
  const pointer = (target, type, clientX, clientY) => target.dispatchEvent(new PointerEvent(type, { bubbles: true, cancelable: true, clientX, clientY, pointerId: 1, pointerType: 'mouse', button: 0 }));
  const flush = () => new Promise(resolve => setTimeout(resolve, 0));
  const fakeRef = (impl = async () => undefined) => ({ invokeMethodAsync: jest.fn(impl) });

  describe('measuring', () => {
    it('counts the columns that share the first row', () => {
      expect(createGrid({ columns: 3 }).grid.getColumnCount()).toBe(3);
      expect(createGrid({ count: 2, columns: 4 }).grid.getColumnCount()).toBe(2);
      expect(createGrid({ count: 0 }).grid.getColumnCount()).toBe(1);
    });
  });

  describe('scroll state', () => {
    it('fades the bottom edge while there is more to scroll to and shows the top fade and back-to-top once scrolled', () => {
      const { grid, scroller } = createGrid({ scroll: { scrollHeight: 900, clientHeight: 300 } });

      grid.syncScrollState();
      expect(grid.classList.contains('nt-grid-view-more-below')).toBe(true);
      expect(grid.classList.contains('nt-grid-view-scrolled')).toBe(false);

      scroller.scrollTop = 600;
      grid.syncScrollState();
      expect(grid.classList.contains('nt-grid-view-more-below')).toBe(false);
      expect(grid.classList.contains('nt-grid-view-scrolled')).toBe(true);
    });

    it('keeps the bottom fade at the end of the loaded items while more can load', () => {
      const { grid, scroller } = createGrid({ hasMore: true, scroll: { scrollHeight: 900, clientHeight: 300 } });
      scroller.scrollTop = 600;

      grid.syncScrollState();

      expect(grid.classList.contains('nt-grid-view-more-below')).toBe(true);
    });

    it('scrolls back to the top and moves focus to the tab stop when the back-to-top button is pressed', () => {
      const { grid, scroller, back, items } = createGrid({ scroll: { scrollHeight: 900, clientHeight: 300 } });
      scroller.scrollTop = 400;
      back.focus();

      back.click();

      expect(scroller.scrollTo).toHaveBeenCalledWith(expect.objectContaining({ top: 0 }));
      expect(scroller.scrollTop).toBe(0);
      expect(document.activeElement).toBe(items[0]);
      expect(grid.classList.contains('nt-grid-view-scrolled')).toBe(false);
    });

    it('scrolls to the top when .NET starts the grid over, but not on its first update', () => {
      const { grid, scroller } = createGrid({ scroll: { scrollHeight: 900, clientHeight: 300 } });
      scroller.scrollTop = 400;
      onUpdate(grid, null);
      expect(scroller.scrollTop).toBe(400);

      grid.dataset.reset = '1';
      onUpdate(grid, null);

      expect(scroller.scrollTop).toBe(0);
    });
  });

  describe('loading more', () => {
    it('asks for a screenful of complete rows when the user nears the end', async () => {
      // 7 items in 3 columns: rows of 100px, the last row has 1 item. 300px of viewport is 3 rows, so 9 items plus 2 to fill the row.
      const { grid } = createGrid({ hasMore: true, scroll: { scrollHeight: 300, clientHeight: 300 } });
      const ref = fakeRef();

      onLoad(grid, ref);
      await flush();

      expect(ref.invokeMethodAsync).toHaveBeenCalledTimes(1);
      expect(ref.invokeMethodAsync).toHaveBeenCalledWith('LoadMoreAsync', 11);
    });

    it('loads the prefetch rows when they are more than a screenful', () => {
      const { grid } = createGrid({ hasMore: true, prefetchRows: 5, scroll: { scrollHeight: 300, clientHeight: 100 } });
      const ref = fakeRef();

      onLoad(grid, ref);

      expect(ref.invokeMethodAsync).toHaveBeenCalledWith('LoadMoreAsync', 17);
    });

    it('waits while the end is farther than the prefetch rows', () => {
      const { grid, scroller } = createGrid({ hasMore: true, prefetchRows: 1, scroll: { scrollHeight: 1000, clientHeight: 300 } });
      const ref = fakeRef();

      onLoad(grid, ref);
      expect(ref.invokeMethodAsync).not.toHaveBeenCalled();

      scroller.scrollTop = 600;
      grid.syncScrollState();
      expect(ref.invokeMethodAsync).toHaveBeenCalledTimes(1);
    });

    it('sends one request at a time and checks again when it settles', async () => {
      let finish;
      const { grid } = createGrid({ hasMore: true, scroll: { scrollHeight: 300, clientHeight: 300 } });
      const ref = fakeRef(() => new Promise(resolve => { finish = resolve; }));

      onLoad(grid, ref);
      grid.syncScrollState();
      grid.syncScrollState();
      expect(ref.invokeMethodAsync).toHaveBeenCalledTimes(1);

      finish();
      await flush();
      grid.syncScrollState();
      expect(ref.invokeMethodAsync).toHaveBeenCalledTimes(2);
    });

    it('does not load without more items, without .NET, or while dragging', () => {
      const ref = fakeRef();
      const done = createGrid({ hasMore: false, scroll: { scrollHeight: 300, clientHeight: 300 } });
      onLoad(done.grid, ref);
      const staticGrid = createGrid({ hasMore: true, scroll: { scrollHeight: 300, clientHeight: 300 } });
      onLoad(staticGrid.grid, null);
      const dragging = createGrid({ hasMore: true, scroll: { scrollHeight: 300, clientHeight: 300 } });
      pointer(dragging.handles[0], 'pointerdown', 50, 50);
      onLoad(dragging.grid, ref);

      expect(ref.invokeMethodAsync).not.toHaveBeenCalled();
    });

    it('keeps trying after a failed load', async () => {
      const { grid } = createGrid({ hasMore: true, scroll: { scrollHeight: 300, clientHeight: 300 } });
      const ref = fakeRef(async () => { throw new Error('disconnected'); });

      onLoad(grid, ref);
      await flush();
      grid.syncScrollState();

      expect(ref.invokeMethodAsync).toHaveBeenCalledTimes(2);
    });
  });

  describe('keyboard', () => {
    it('moves left and right without wrapping and up and down by row', () => {
      const { items } = createGrid();
      items[0].focus();

      key(items[0], 'ArrowLeft');
      expect(document.activeElement).toBe(items[0]);
      key(items[0], 'ArrowRight');
      expect(document.activeElement).toBe(items[1]);
      key(items[1], 'ArrowDown');
      expect(document.activeElement).toBe(items[4]);
      key(items[4], 'ArrowDown');
      expect(document.activeElement).toBe(items[6]);
      key(items[6], 'ArrowDown');
      expect(document.activeElement).toBe(items[6]);
      key(items[6], 'ArrowUp');
      expect(document.activeElement).toBe(items[3]);
      key(items[3], 'End');
      expect(document.activeElement).toBe(items[6]);
      key(items[6], 'Home');
      expect(document.activeElement).toBe(items[0]);
    });

    it('swaps left and right in a right-to-left grid', () => {
      const { grid, items } = createGrid();
      grid.style.direction = 'rtl';
      items[1].focus();

      key(items[1], 'ArrowLeft');

      expect(document.activeElement).toBe(items[2]);
    });

    it('moves a card one place with Alt+Left and Right and one row with Alt+Up and Down', () => {
      const { grid, ul, items, live } = createGrid();
      const moved = jest.fn();
      grid.addEventListener('ntlistitemmove', event => moved(event.detail));
      items[0].focus();

      key(items[0], 'ArrowDown', { altKey: true });
      expect(moved).toHaveBeenLastCalledWith({ fromIndex: 0, toIndex: 3 });
      expect(order(ul)).toEqual(['Card 1', 'Card 2', 'Card 3', 'Card 0', 'Card 4', 'Card 5', 'Card 6']);
      expect(live.textContent).toBe('Moved to position 4 of 7.');
      expect(document.activeElement).toBe(items[0]);

      key(items[0], 'ArrowRight', { altKey: true });
      expect(moved).toHaveBeenLastCalledWith({ fromIndex: 3, toIndex: 4 });

      key(items[0], 'ArrowDown', { altKey: true });
      expect(moved).toHaveBeenLastCalledWith({ fromIndex: 4, toIndex: 6 });
    });
  });

  describe('pointer drag', () => {
    it('drops a card on the slot nearest its center and shifts the cards between', async () => {
      const { grid, ul, items, handles } = createGrid();
      const ref = fakeRef();
      onLoad(grid, ref);

      pointer(handles[0], 'pointerdown', 50, 50);
      pointer(handles[0], 'pointermove', 250, 150);
      expect(items[0].style.transform).toBe('translate(200px, 100px)');
      // Card 0 moves to slot 5; cards 1-5 each shift back one slot, wrapping to the previous row at the start of a row.
      expect(items[1].style.transform).toBe('translate(-100px, 0px)');
      expect(items[3].style.transform).toBe('translate(200px, -100px)');
      expect(items[6].style.transform).toBe('');

      pointer(handles[0], 'pointerup', 250, 150);
      await flush();

      expect(ref.invokeMethodAsync).toHaveBeenCalledWith('MoveItemAsync', 0, 5);
      expect(order(ul)[0]).toBe('Card 0');
    });

    it('moves the card in the page when there is no .NET reference', async () => {
      const { ul, handles } = createGrid();

      pointer(handles[4], 'pointerdown', 150, 150);
      pointer(handles[4], 'pointermove', 50, 50);
      pointer(handles[4], 'pointerup', 50, 50);
      await flush();

      expect(order(ul)).toEqual(['Card 4', 'Card 0', 'Card 1', 'Card 2', 'Card 3', 'Card 5', 'Card 6']);
      expect(Array.from(ul.children).map(li => li.dataset.ntViewIndex)).toEqual(['0', '1', '2', '3', '4', '5', '6']);
    });

    it('does not commit a drag that ends over its own slot', async () => {
      const { grid, items, handles } = createGrid();
      const ref = fakeRef();
      onLoad(grid, ref);

      pointer(handles[1], 'pointerdown', 150, 50);
      pointer(handles[1], 'pointermove', 180, 60);
      pointer(handles[1], 'pointerup', 180, 60);
      await flush();

      expect(ref.invokeMethodAsync).not.toHaveBeenCalled();
      expect(items.every(item => item.style.transform === '')).toBe(true);
    });
  });

  describe('masonry', () => {
    // Columns of 100px with no column gap, an 8px row gap, and 16px of list padding above the first row.
    const heights = [100, 50, 80, 30, 60];
    const columnsOf = items => items.map(item => item.style.gridColumnStart);
    const topsOf = items => items.map(item => item.style.top);

    it('puts each card at the bottom of the shortest column, leftmost on a tie', () => {
      expect(packMasonry(heights, 3, 8)).toEqual({
        placements: [{ column: 0, top: 0 }, { column: 1, top: 0 }, { column: 2, top: 0 }, { column: 1, top: 58 }, { column: 2, top: 88 }],
        height: 148
      });
      expect(packMasonry([10, 10], 2, 0).placements.map(placement => placement.column)).toEqual([0, 1]);
      expect(packMasonry([], 3, 8)).toEqual({ placements: [], height: 0 });
      expect(packMasonry([10, 10], 0, 0).placements.map(placement => placement.column)).toEqual([0, 0]);
    });

    it('places the cards in their columns and sizes the list to the tallest column', () => {
      const { ul, items } = createGrid({ count: 5, masonry: true, heights });

      expect(ul.hasAttribute('data-nt-grid-view-placed')).toBe(true);
      expect(columnsOf(items)).toEqual(['1', '2', '3', '2', '3']);
      expect(items.map(item => item.style.gridColumnEnd)).toEqual(Array(5).fill('span 1'));
      expect(topsOf(items)).toEqual(['16px', '16px', '16px', '74px', '104px']);
      expect(ul.style.height).toBe('148px');
    });

    it('places the cards again when they move, before the browser paints', async () => {
      const { ul, items } = createGrid({ count: 5, masonry: true, heights });

      ul.insertBefore(items[4], items[0]);
      await flush();

      expect(columnsOf([items[4], items[0], items[1], items[2], items[3]])).toEqual(['1', '2', '3', '3', '1']);
      expect(topsOf([items[4], items[3]])).toEqual(['16px', '84px']);
    });

    it('returns the cards to rows when the grid switches to the standard layout', async () => {
      const { grid, ul, items } = createGrid({ count: 5, masonry: true, heights });

      grid.classList.remove('nt-grid-view-masonry');
      await flush();

      expect(ul.hasAttribute('data-nt-grid-view-placed')).toBe(false);
      expect(ul.style.height).toBe('');
      expect(columnsOf(items).every(column => column === '')).toBe(true);
      expect(items.every(item => item.style.gridColumnEnd === '')).toBe(true);
      expect(topsOf(items).every(top => top === '')).toBe(true);
    });

    it('counts the resolved column tracks, even when fewer cards than columns are loaded', () => {
      expect(createGrid({ count: 2, columns: 4, masonry: true }).grid.getColumnCount()).toBe(4);
    });

    it('moves focus up and down within a column', () => {
      const { items } = createGrid({ count: 5, masonry: true, heights });
      items[2].focus();

      key(items[2], 'ArrowDown');
      expect(document.activeElement).toBe(items[4]);
      key(items[4], 'ArrowUp');
      expect(document.activeElement).toBe(items[2]);

      // The first column has one card, so Down falls back to the nearest card in the next row.
      items[0].focus();
      key(items[0], 'ArrowDown');
      expect(document.activeElement).toBe(items[3]);
    });

    it('previews a drop by packing the columns in the new order, then places the cards there', async () => {
      const { ul, items, handles } = createGrid({ count: 5, masonry: true, heights });

      pointer(handles[0], 'pointerdown', 50, 50);
      pointer(handles[0], 'pointermove', 150, 25);
      // Card 0 drops into card 1's slot; in the order 1, 0, 2, 3, 4, cards 1 and 3 move to the first column.
      expect(items[1].style.transform).toBe('translate(-100px, 0px)');
      expect(items[3].style.transform).toBe('translate(-100px, 0px)');
      expect(items[2].style.transform).toBe('');
      expect(items[4].style.transform).toBe('');

      pointer(handles[0], 'pointerup', 150, 25);
      await flush();

      expect(Array.from(ul.children)).toEqual([items[1], items[0], items[2], items[3], items[4]]);
      expect(columnsOf([items[1], items[0], items[3]])).toEqual(['1', '2', '1']);
      expect(items.every(item => item.style.transform === '')).toBe(true);
    });
  });

  describe('reveal', () => {
    let observers;
    let original;

    class FakeIntersectionObserver {
      constructor(callback) {
        this.callback = callback;
        this.targets = new Set();
        observers.push(this);
      }

      observe(target) { this.targets.add(target); }
      unobserve(target) { this.targets.delete(target); }
      disconnect() { this.targets.clear(); }
      show(target) { this.callback([{ target, isIntersecting: true }]); }
    }

    beforeEach(() => {
      observers = [];
      original = window.IntersectionObserver;
      window.IntersectionObserver = FakeIntersectionObserver;
    });

    afterEach(() => {
      window.IntersectionObserver = original;
    });

    const revealed = items => items.map(item => item.hasAttribute('data-nt-grid-view-revealed'));

    it('shows the cards already on screen and fades in the rest as they scroll into view', () => {
      // Twelve 100px cards in three columns; the fourth row starts at the bottom of the 300px viewport.
      const { grid, items } = createGrid({ count: 12 });
      const [observer] = observers;

      expect(grid.hasAttribute('data-nt-grid-view-reveal')).toBe(true);
      expect(revealed(items)).toEqual([...Array(9).fill(true), false, false, false]);
      expect(observer.targets).toEqual(new Set(items.slice(9)));

      observer.show(items[10]);

      expect(revealed(items.slice(9))).toEqual([false, true, false]);
      expect(observer.targets.has(items[10])).toBe(false);
    });

    it('watches cards that arrive later and stops watching removed ones', async () => {
      const { ul, items } = createGrid({ count: 12 });
      const [observer] = observers;
      const added = items[0].cloneNode(true);
      added.removeAttribute('data-nt-grid-view-revealed');
      added.dataset.ntViewIndex = '12';

      ul.append(added);
      items[11].remove();
      await flush();

      expect(observer.targets.has(added)).toBe(true);
      expect(observer.targets.has(items[11])).toBe(false);
    });

    it('fades images in once they load or fail', () => {
      const { items } = createGrid({ count: 3 });
      const loaded = document.createElement('img');
      const pending = document.createElement('img');
      const broken = document.createElement('img');
      Object.defineProperty(pending, 'complete', { value: false });
      Object.defineProperty(broken, 'complete', { value: false });
      items[0].append(loaded, pending, broken);
      onUpdate(items[0].closest('nt-grid-view'), null);

      expect(loaded.hasAttribute('data-nt-grid-view-loaded')).toBe(true);
      expect(pending.hasAttribute('data-nt-grid-view-loaded')).toBe(false);

      pending.dispatchEvent(new Event('load'));
      broken.dispatchEvent(new Event('error'));

      expect(pending.hasAttribute('data-nt-grid-view-loaded')).toBe(true);
      expect(broken.hasAttribute('data-nt-grid-view-loaded')).toBe(true);
    });

    it('shows every card at once without IntersectionObserver, and stops when disposed', () => {
      window.IntersectionObserver = undefined;
      const { grid, items } = createGrid({ count: 12 });

      expect(grid.hasAttribute('data-nt-grid-view-reveal')).toBe(false);
      expect(revealed(items).every(Boolean)).toBe(true);

      window.IntersectionObserver = FakeIntersectionObserver;
      const other = createGrid({ count: 3 });
      onDispose(other.grid);
      expect(other.grid.hasAttribute('data-nt-grid-view-reveal')).toBe(false);
    });
  });

  it('stops listening when disposed', () => {
    const { grid, scroller, back } = createGrid({ scroll: { scrollHeight: 900, clientHeight: 300 } });
    scroller.scrollTop = 400;

    onDispose(grid);
    back.click();

    expect(scroller.scrollTo).not.toHaveBeenCalled();
  });
});
