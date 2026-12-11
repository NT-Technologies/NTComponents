import { NTItemsViewElement, getIndex, type DotNetItemsViewRef, type DragState, type ItemsViewClasses, type Maybe } from '../ListView/NTListView.razor.js'

declare global {
    interface HTMLElementTagNameMap {
        'nt-grid-view': NTGridViewElement
    }
}

interface Slot {
    readonly left: number
    readonly top: number
}

/** Where masonry puts a card: its column and its offset from the top of the list's content. */
export interface MasonryPlacement {
    readonly column: number
    readonly top: number
}

function rectOf(element: HTMLElement): DOMRect {
    return element.getBoundingClientRect()
}

/** Puts each card, in order, at the bottom of the shortest column (the first one on a tie). Returns the placements and the tallest column's height. */
export function packMasonry(heights: readonly number[], columns: number, gap: number): { placements: MasonryPlacement[], height: number } {
    const bottoms = new Array<number>(Math.max(1, columns)).fill(0)
    const placements = heights.map(height => {
        let column = 0
        for (let candidate = 1; candidate < bottoms.length; candidate++) {
            // Half a pixel of slack keeps subpixel heights from shuffling cards between columns.
            if (bottoms[candidate] < bottoms[column] - 0.5) {
                column = candidate
            }
        }
        const top = bottoms[column]
        bottoms[column] = top + height + gap
        return { column, top }
    })
    return { placements, height: heights.length === 0 ? 0 : Math.max(...bottoms) - gap }
}

/** The number of column tracks the browser resolved for a grid. */
function getTrackCount(list: HTMLElement): number {
    const tracks = getComputedStyle(list).gridTemplateColumns.trim()
    return tracks && tracks !== 'none' ? tracks.split(/\s+/).length : 1
}

function markLoaded(image: HTMLImageElement): void {
    image.setAttribute('data-nt-grid-view-loaded', '')
}

/**
 * NTGridView's page script. On top of the shared keyboard focus and reordering, it moves focus and items in two dimensions,
 * measures the columns and rows that fit to request just enough items as the user scrolls, fades the scroll edges, runs the
 * back-to-top button, places masonry cards, and fades cards and images in as they come into view. Loading needs the .NET
 * reference; everything else also works in static SSR.
 */
export class NTGridViewElement extends NTItemsViewElement {
    protected readonly classes: ItemsViewClasses = { prefix: 'nt-grid-view', itemClass: 'nt-grid-view-item' }
    private columnStep = 0
    private frame: number | null = null
    private list: HTMLElement | null = null
    private listObserver: MutationObserver | null = null
    private loading = false
    private readonly placements = new Map<HTMLElement, MasonryPlacement>()
    private resetVersion: string | undefined
    private resizeObserver: ResizeObserver | null = null
    private revealObserver: IntersectionObserver | null = null
    private scroller: HTMLElement | null = null
    private slotDrag: DragState | null = null
    private slots: Slot[] = []

    private readonly onMediaSettled = (event: Event): void => {
        if (event.target instanceof HTMLImageElement && this.contains(event.target)) {
            markLoaded(event.target)
        }
    }

    private readonly onScroll = (): void => this.schedule()

    private readonly onBackToTop = (event: MouseEvent): void => {
        const button = event.target instanceof Element ? event.target.closest('[data-nt-grid-view-back-to-top]') : null
        const scroller = this.getScroller()
        if (!button || !this.contains(button) || !scroller) {
            return
        }

        event.preventDefault()
        const reduceMotion = window.matchMedia?.('(prefers-reduced-motion: reduce)').matches ?? false
        scroller.scrollTo?.({ top: 0, behavior: reduceMotion ? 'auto' : 'smooth' })
        if (!scroller.scrollTo) {
            scroller.scrollTop = 0
        }
        // The button hides at the top, so focus moves to the grid's tab stop instead of falling back to the page.
        this.querySelector<HTMLElement>(':scope > .nt-grid-view-scroll > .nt-grid-view-items > .nt-grid-view-item[tabindex="0"]')?.focus({ preventScroll: true })
        this.syncScrollState()
    }

    public override connectedCallback(): void {
        super.connectedCallback()
        this.addEventListener('click', this.onBackToTop)
        // Load and error don't bubble, so the grid listens while they capture.
        this.addEventListener('load', this.onMediaSettled, true)
        this.addEventListener('error', this.onMediaSettled, true)
        if (typeof ResizeObserver === 'function') {
            // Watches the grid for viewport changes, and the list and cards for the sizes masonry depends on.
            this.resizeObserver = new ResizeObserver(() => {
                this.layoutMasonry()
                this.schedule()
            })
            this.resizeObserver.observe(this)
        }
        if (typeof IntersectionObserver === 'function') {
            this.revealObserver = new IntersectionObserver(entries => {
                for (const entry of entries) {
                    if (entry.isIntersecting) {
                        entry.target.setAttribute('data-nt-grid-view-revealed', '')
                        this.revealObserver?.unobserve(entry.target)
                    }
                }
            })
        }
        this.listObserver = new MutationObserver(records => this.onItemsChanged(records))
        this.attachScroller()
        this.attachList()
        // Cards already on screen stay visible; only cards that arrive or scroll in later fade in.
        this.revealVisibleItems()
        if (this.revealObserver) {
            this.setAttribute('data-nt-grid-view-reveal', '')
        }
        this.trackItems(this.getItems())
        this.layoutMasonry()
        this.syncScrollState()
    }

    public override removeElementListeners(): void {
        super.removeElementListeners()
        this.removeEventListener('click', this.onBackToTop)
        this.removeEventListener('load', this.onMediaSettled, true)
        this.removeEventListener('error', this.onMediaSettled, true)
        this.resizeObserver?.disconnect()
        this.resizeObserver = null
        this.revealObserver?.disconnect()
        this.revealObserver = null
        this.listObserver?.disconnect()
        this.listObserver = null
        this.list = null
        this.removeAttribute('data-nt-grid-view-reveal')
        this.scroller?.removeEventListener('scroll', this.onScroll)
        this.scroller = null
        if (this.frame !== null) {
            cancelAnimationFrame(this.frame)
            this.frame = null
        }
    }

    public override update(dotNetRef?: Maybe<DotNetItemsViewRef>): void {
        super.update(dotNetRef)
        const scroller = this.attachScroller()
        this.attachList()
        this.trackItems(this.getItems())
        this.layoutMasonry()
        if (this.dataset.reset !== this.resetVersion) {
            if (this.resetVersion !== undefined && scroller) {
                scroller.scrollTop = 0
            }
            this.resetVersion = this.dataset.reset
        }
        this.syncScrollState()
    }

    /**
     * Updates the edge fades and the back-to-top button, then asks .NET for more items when the user is within the prefetch rows
     * of the end. Runs after every render, scroll, and resize.
     */
    public syncScrollState(): void {
        const scroller = this.getScroller()
        if (!scroller) {
            return
        }

        const remaining = scroller.scrollHeight - scroller.scrollTop - scroller.clientHeight
        this.classList.toggle('nt-grid-view-scrolled', scroller.scrollTop > 1)
        this.classList.toggle('nt-grid-view-more-below', remaining > 1 || this.dataset.hasMore === 'true')
        this.loadIfNeeded(remaining, scroller.clientHeight)
    }

    /** The number of columns: the grid's tracks in masonry, otherwise the items that share the first item's row. */
    public getColumnCount(): number {
        const list = this.getListElement()
        if (this.isMasonry && list) {
            return getTrackCount(list)
        }

        const items = this.getItems()
        if (items.length === 0) {
            return 1
        }

        const top = items[0].offsetTop
        let columns = 0
        while (columns < items.length && items[columns].offsetTop === top) {
            columns++
        }
        return Math.max(1, columns)
    }

    protected getFocusTarget(key: string, stops: HTMLElement[], current: number): number | null {
        const forward = getComputedStyle(this).direction === 'rtl' ? 'ArrowLeft' : 'ArrowRight'
        switch (key) {
            case 'ArrowLeft':
            case 'ArrowRight':
                // Left and right stop at the ends of the grid rather than wrapping.
                return Math.min(Math.max(current + (key === forward ? 1 : -1), 0), stops.length - 1)
            case 'ArrowUp':
            case 'ArrowDown':
                return this.getStopInAdjacentRow(stops, current, key === 'ArrowDown')
            case 'Home':
                return 0
            case 'End':
                return stops.length - 1
            default:
                return null
        }
    }

    protected getMoveTarget(key: string, fromIndex: number, firstIndex: number, lastIndex: number): number | null {
        const forward = getComputedStyle(this).direction === 'rtl' ? 'ArrowLeft' : 'ArrowRight'
        const columns = this.getColumnCount()
        const step = key === 'ArrowLeft' || key === 'ArrowRight' ? (key === forward ? 1 : -1)
            : key === 'ArrowUp' ? -columns
                : key === 'ArrowDown' ? columns
                    : 0
        return step === 0 ? null : Math.min(Math.max(fromIndex + step, firstIndex), lastIndex)
    }

    protected layoutDrag(drag: DragState, list: HTMLElement): void {
        const items = this.getItems()
        if (this.slotDrag !== drag) {
            // Slots are the layout positions at the start of the drag; offsets ignore the transforms applied while dragging.
            // Masonry slots are measured in columns, so the preview can re-pack the columns in the same units.
            this.slotDrag = drag
            this.columnStep = (drag.item.offsetWidth + (Number.parseFloat(getComputedStyle(list).columnGap) || 0)) * (getComputedStyle(this).direction === 'rtl' ? -1 : 1)
            this.slots = items.map(item => {
                const placement = this.isMasonry ? this.placements.get(item) : undefined
                return placement ? { left: placement.column * this.columnStep, top: placement.top } : { left: item.offsetLeft, top: item.offsetTop }
            })
        }

        const listRect = rectOf(list)
        const dx = drag.clientX - drag.startX - (listRect.left - drag.startListLeft)
        const dy = drag.clientY - drag.startY - (listRect.top - drag.startListTop)
        drag.item.style.transform = `translate(${dx}px, ${dy}px)`

        // The drop slot is the one whose center is nearest the dragged card's center.
        const from = items.indexOf(drag.item)
        const centerX = this.slots[from].left + (drag.item.offsetWidth / 2) + dx
        const centerY = this.slots[from].top + (drag.item.offsetHeight / 2) + dy
        let to = from
        let nearest = Infinity
        items.forEach((item, position) => {
            const distance = ((this.slots[position].left + (item.offsetWidth / 2) - centerX) ** 2) + ((this.slots[position].top + (item.offsetHeight / 2) - centerY) ** 2)
            if (distance < nearest) {
                nearest = distance
                to = position
            }
        })

        // The other cards preview the order with the dragged card at the drop slot: in their new slots, or re-packed in masonry.
        drag.toIndex = getIndex(items[to])
        const order = items.filter(item => item !== drag.item)
        order.splice(to, 0, drag.item)
        const targets = this.isMasonry
            ? packMasonry(order.map(item => item.offsetHeight), getTrackCount(list), this.getRowGap(list)).placements.map(placement => ({ left: placement.column * this.columnStep, top: placement.top }))
            : this.slots
        order.forEach((item, position) => {
            if (item === drag.item) {
                return
            }
            const slot = this.slots[items.indexOf(item)]
            const left = targets[position].left - slot.left
            const top = targets[position].top - slot.top
            item.style.transform = left === 0 && top === 0 ? '' : `translate(${left}px, ${top}px)`
        })
    }

    private get isMasonry(): boolean {
        return this.classList.contains('nt-grid-view-masonry')
    }

    private getRowGap(list: HTMLElement): number {
        return Number.parseFloat(getComputedStyle(list).rowGap) || 0
    }

    /**
     * Places masonry cards: each goes to the bottom of the shortest column, in order, and the list grows to the tallest column.
     * Runs when cards are added, moved, or resized and when the grid resizes; a drag keeps the layout until it ends.
     */
    private layoutMasonry(): void {
        const list = this.getListElement()
        if (!list || this.drag) {
            return
        }

        const items = this.getItems()
        if (!this.isMasonry) {
            if (list.hasAttribute('data-nt-grid-view-placed')) {
                list.removeAttribute('data-nt-grid-view-placed')
                list.style.height = ''
                for (const item of items) {
                    item.style.gridColumnStart = ''
                    item.style.gridColumnEnd = ''
                    item.style.top = ''
                }
                this.placements.clear()
            }
            return
        }

        // Placed cards are taken out of flow at the column width, so measure them after the attribute applies.
        list.setAttribute('data-nt-grid-view-placed', '')
        const style = getComputedStyle(list)
        const offset = Number.parseFloat(style.paddingTop) || 0
        const { placements, height } = packMasonry(items.map(item => item.offsetHeight), getTrackCount(list), this.getRowGap(list))
        this.placements.clear()
        items.forEach((item, position) => {
            const placement = placements[position]
            this.placements.set(item, placement)
            // An absolutely placed card with no end line would stretch to the grid's edge, so it spans its one column.
            item.style.gridColumnStart = String(placement.column + 1)
            item.style.gridColumnEnd = 'span 1'
            item.style.top = `${offset + placement.top}px`
        })
        list.style.height = `${height}px`
    }

    private onItemsChanged(records: MutationRecord[]): void {
        const added: HTMLElement[] = []
        for (const record of records) {
            record.addedNodes.forEach(node => {
                if (node instanceof HTMLElement) {
                    added.push(node)
                }
            })
            record.removedNodes.forEach(node => {
                if (node instanceof HTMLElement) {
                    this.resizeObserver?.unobserve(node)
                    this.revealObserver?.unobserve(node)
                }
            })
        }
        this.trackItems(added.filter(node => this.ownsItem(node) && node.hasAttribute('data-nt-view-index')))
        // Runs before the browser paints, so new and reordered masonry cards never show in their unplaced spots.
        this.layoutMasonry()
    }

    /** Watches cards for size changes and for coming into view, and marks the images that already loaded. */
    private trackItems(items: HTMLElement[]): void {
        for (const item of items) {
            this.resizeObserver?.observe(item)
            if (this.revealObserver && !item.hasAttribute('data-nt-grid-view-revealed')) {
                this.revealObserver.observe(item)
            }
            else if (!this.revealObserver) {
                item.setAttribute('data-nt-grid-view-revealed', '')
            }
            item.querySelectorAll('img').forEach(image => {
                if (image.complete) {
                    markLoaded(image)
                }
            })
        }
    }

    private revealVisibleItems(): void {
        const scroller = this.getScroller()
        if (!scroller) {
            return
        }

        const bounds = rectOf(scroller)
        const top = Math.max(bounds.top, 0)
        const bottom = Math.min(bounds.top + bounds.height, window.innerHeight)
        for (const item of this.getItems()) {
            const rect = rectOf(item)
            if (rect.top < bottom && rect.top + rect.height > top) {
                item.setAttribute('data-nt-grid-view-revealed', '')
            }
        }
    }

    private attachList(): void {
        const list = this.getListElement()
        if (list !== this.list) {
            // The grid's class says which layout applies, so a layout change re-places the cards before it paints.
            this.listObserver?.disconnect()
            this.listObserver?.observe(this, { attributes: true, attributeFilter: ['class'] })
            if (list) {
                this.listObserver?.observe(list, { childList: true })
                this.resizeObserver?.observe(list)
            }
            this.list = list
        }
    }

    private getScroller(): HTMLElement | null {
        return this.querySelector<HTMLElement>(':scope > .nt-grid-view-scroll')
    }

    private attachScroller(): HTMLElement | null {
        const scroller = this.getScroller()
        if (scroller !== this.scroller) {
            this.scroller?.removeEventListener('scroll', this.onScroll)
            scroller?.addEventListener('scroll', this.onScroll, { passive: true })
            this.scroller = scroller
        }
        return scroller
    }

    private schedule(): void {
        if (this.frame === null) {
            this.frame = requestAnimationFrame(() => {
                this.frame = null
                this.syncScrollState()
            })
        }
    }

    private loadIfNeeded(remaining: number, viewportHeight: number): void {
        const list = this.getListElement()
        const items = this.getItems()
        if (!this.dotNetRef || this.loading || this.drag || this.committing || this.dataset.hasMore !== 'true' || !list || items.length === 0) {
            return
        }

        const columns = this.getColumnCount()
        const rowHeight = list.offsetHeight / Math.ceil(items.length / columns)
        const prefetchRows = Math.max(0, Number.parseInt(this.dataset.prefetchRows ?? '', 10) || 0)
        if (!(rowHeight > 0) || remaining > rowHeight * prefetchRows) {
            return
        }

        // Load a screenful of rows, or the prefetch rows when that is more, and complete the last row.
        const rows = Math.max(1, prefetchRows, Math.ceil(viewportHeight / rowHeight))
        const count = (rows * columns) + ((columns - (items.length % columns)) % columns)
        this.loading = true
        this.dotNetRef.invokeMethodAsync('LoadMoreAsync', count)
            .catch(() => {
                // The load failed, for example because the circuit disconnected; the next scroll tries again.
            })
            .finally(() => {
                this.loading = false
                this.schedule()
            })
    }

    /**
     * The nearest stop above or below in the same column. When the column has none, as under a short last row, it is the stop in
     * the next or previous row whose horizontal center is nearest the current stop's.
     */
    private getStopInAdjacentRow(stops: HTMLElement[], current: number, down: boolean): number | null {
        const origin = rectOf(stops[current])
        let inColumn: number | null = null
        let columnDistance = Infinity
        stops.forEach((stop, position) => {
            const rect = rectOf(stop)
            const distance = down ? rect.top - origin.top : origin.top - rect.top
            const overlaps = rect.left < origin.left + origin.width - 1 && rect.left + rect.width > origin.left + 1
            if (overlaps && distance > 1 && distance < columnDistance) {
                columnDistance = distance
                inColumn = position
            }
        })
        if (inColumn !== null) {
            return inColumn
        }

        const centerX = origin.left + (origin.width / 2)
        let rowTop: number | null = null
        let best: number | null = null
        let bestDistance = Infinity
        stops.forEach((stop, position) => {
            const rect = rectOf(stop)
            const inDirection = down ? rect.top > origin.top + 1 : rect.top < origin.top - 1
            if (!inDirection) {
                return
            }
            // Only the nearest row in that direction counts.
            if (rowTop === null || (down ? rect.top < rowTop - 1 : rect.top > rowTop + 1)) {
                rowTop = rect.top
                best = null
                bestDistance = Infinity
            }
            if (Math.abs(rect.top - rowTop) <= 1) {
                const distance = Math.abs(rect.left + (rect.width / 2) - centerX)
                if (distance < bestDistance) {
                    bestDistance = distance
                    best = position
                }
            }
        })
        return best
    }
}

export function onLoad(element: Maybe<HTMLElement>, dotNetRef: Maybe<DotNetItemsViewRef>): void {
    if (!customElements.get('nt-grid-view')) {
        customElements.define('nt-grid-view', NTGridViewElement)
    }
    if (element instanceof NTGridViewElement) {
        element.update(dotNetRef)
    }
}

export function onUpdate(element: Maybe<HTMLElement>, dotNetRef: Maybe<DotNetItemsViewRef>): void {
    if (element instanceof NTGridViewElement) {
        element.update(dotNetRef)
    }
}

export function onDispose(element: Maybe<HTMLElement>): void {
    if (element instanceof NTGridViewElement) {
        element.removeElementListeners()
    }
}
