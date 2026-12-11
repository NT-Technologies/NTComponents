export type Maybe<T> = T | null | undefined

export interface DotNetItemsViewRef {
    invokeMethodAsync(methodName: 'MoveItemAsync', fromIndex: number, toIndex: number): Promise<unknown>
    invokeMethodAsync(methodName: 'LoadMoreAsync', count: number): Promise<unknown>
}

export interface DragState {
    readonly fromIndex: number
    readonly handle: HTMLElement
    readonly item: HTMLElement
    readonly pointerId: number
    readonly startX: number
    readonly startY: number
    /** The list's viewport position when the drag started, so scrolling any ancestor keeps the item under the pointer. */
    readonly startListLeft: number
    readonly startListTop: number
    clientX: number
    clientY: number
    scrollFrame: number | null
    toIndex: number
}

/** The class names an items view renders: `{prefix}-scroll > {prefix}-items > {itemClass}` items, plus `{prefix}-live`. */
export interface ItemsViewClasses {
    readonly prefix: string
    readonly itemClass: string
}

declare global {
    interface HTMLElementTagNameMap {
        'nt-list-view': NTListViewElement
    }
}

/** Distance in CSS pixels from a scroll edge where dragging starts auto-scrolling. */
const autoScrollEdge = 48
/** Maximum auto-scroll speed in CSS pixels per frame. */
const autoScrollSpeed = 16
const editableSelector = 'input:not([type="hidden"]), textarea, select, [contenteditable=""], [contenteditable="true"]'
export const focusableSelector = 'a[href], button:not([disabled]), input:not([type="hidden"]):not([disabled]), select:not([disabled]), textarea:not([disabled]), [tabindex]:not([tabindex="-1"])'

export function isDotNetReference(value: unknown): value is DotNetItemsViewRef {
    return typeof (value as DotNetItemsViewRef | null)?.invokeMethodAsync === 'function'
}

export function getIndex(item: Element): number {
    return Number.parseInt(item.getAttribute('data-nt-view-index') ?? '', 10)
}

export function isDisabled(item: Element): boolean {
    return item.getAttribute('aria-disabled') === 'true'
}

function findScrollContainer(element: HTMLElement): HTMLElement {
    for (let current = element.parentElement; current; current = current.parentElement) {
        const overflowY = getComputedStyle(current).overflowY
        if ((overflowY === 'auto' || overflowY === 'scroll') && current.scrollHeight > current.clientHeight) {
            return current
        }
    }
    return (document.scrollingElement as HTMLElement | null) ?? document.documentElement
}

/**
 * Progressive enhancement shared by NTListView and NTGridView: roving arrow-key focus, Enter and Space activation, and
 * drag-and-drop or Alt+Arrow reordering. It works in static SSR; when a .NET reference is supplied, moves are committed
 * through it and Blazor re-renders the new order, otherwise the item is moved in the page. Views supply the arrow-key
 * steps and the drag layout.
 */
export abstract class NTItemsViewElement extends HTMLElement {
    protected committing = false
    protected dotNetRef: DotNetItemsViewRef | null = null
    protected drag: DragState | null = null

    protected abstract readonly classes: ItemsViewClasses

    /** The position in `stops` an arrow, Home, or End key moves focus to, or null when the key does not move focus. */
    protected abstract getFocusTarget(key: string, stops: HTMLElement[], current: number): number | null

    /** The index an Alt+Arrow key moves an item to, or null when the key is not a move. */
    protected abstract getMoveTarget(key: string, fromIndex: number, firstIndex: number, lastIndex: number): number | null

    /** Positions the dragged item under the pointer and shifts the others to preview the drop; sets `drag.toIndex`. */
    protected abstract layoutDrag(drag: DragState, list: HTMLElement): void

    private readonly onClickCapture = (event: MouseEvent): void => {
        // A press on the drag handle is never an item activation, even when the pointer did not move.
        if (event.target instanceof Element && this.ownsItem(event.target.closest('[data-nt-view-drag-handle]')?.closest('[data-nt-view-index]'))) {
            event.preventDefault()
            event.stopPropagation()
        }
    }

    private readonly onKeyDown = (event: KeyboardEvent): void => {
        const target = event.target instanceof HTMLElement ? event.target : null
        const item = target?.closest<HTMLElement>(`[data-nt-view-index], .${this.classes.itemClass}`)
        if (!target || !this.ownsItem(item)) {
            return
        }

        if (this.drag) {
            if (event.key === 'Escape') {
                event.preventDefault()
                this.endDrag(false)
            }
            return
        }

        if (event.altKey) {
            const items = this.getItems()
            const toIndex = items.length > 0 && Number.isFinite(getIndex(item))
                ? this.getMoveTarget(event.key, getIndex(item), getIndex(items[0]), getIndex(items[items.length - 1]))
                : null
            if (toIndex !== null && this.canReorder(item) && !target.matches(editableSelector)) {
                event.preventDefault()
                void this.commitMove(item, getIndex(item), toIndex, true)
            }
            return
        }

        if (event.ctrlKey || event.metaKey || target.matches(editableSelector)) {
            return
        }

        if ((event.key === 'Enter' || event.key === ' ' || event.key === 'Spacebar') && target === item) {
            event.preventDefault()
            if (!isDisabled(item)) {
                item.click()
            }
            return
        }

        const stops = this.getFocusStops()
        const current = stops.indexOf(target)
        const next = stops.length > 0 && current >= 0 ? this.getFocusTarget(event.key, stops, current) : null
        if (next !== null) {
            event.preventDefault()
            const stop = stops[next]
            stop.focus()
            stop.scrollIntoView?.({ block: 'nearest' })
        }
    }

    private readonly onPointerDown = (event: PointerEvent): void => {
        const handle = event.target instanceof Element ? event.target.closest<HTMLElement>('[data-nt-view-drag-handle]') : null
        const item = handle?.closest<HTMLElement>('[data-nt-view-index]')
        if (!handle || !this.ownsItem(item) || !this.canReorder(item) || this.drag || this.committing || (event.pointerType === 'mouse' && event.button !== 0)) {
            return
        }

        event.preventDefault()
        handle.setPointerCapture?.(event.pointerId)
        const listRect = this.getListElement()?.getBoundingClientRect()
        this.drag = {
            fromIndex: getIndex(item),
            handle,
            item,
            pointerId: event.pointerId,
            startX: event.clientX,
            startY: event.clientY,
            startListLeft: listRect?.left ?? 0,
            startListTop: listRect?.top ?? 0,
            clientX: event.clientX,
            clientY: event.clientY,
            scrollFrame: null,
            toIndex: getIndex(item)
        }
        this.classList.add(`${this.classes.prefix}-dragging`)
        item.classList.add(`${this.classes.itemClass}-dragged`)
        handle.addEventListener('pointermove', this.onPointerMove)
        handle.addEventListener('pointerup', this.onPointerUp)
        handle.addEventListener('pointercancel', this.onPointerCancel)
        handle.addEventListener('lostpointercapture', this.onPointerCancel)
        this.updateDrag()
    }

    private readonly onPointerMove = (event: PointerEvent): void => {
        if (this.drag?.pointerId === event.pointerId) {
            this.drag.clientX = event.clientX
            this.drag.clientY = event.clientY
            this.updateDrag()
            this.scheduleAutoScroll()
        }
    }

    private readonly onPointerUp = (event: PointerEvent): void => {
        if (this.drag?.pointerId === event.pointerId) {
            this.endDrag(true)
        }
    }

    private readonly onPointerCancel = (event: PointerEvent): void => {
        if (this.drag?.pointerId === event.pointerId) {
            this.endDrag(false)
        }
    }

    /** The focused item becomes the tab stop, however focus got there (arrow keys, a click, or the refocus after a move). */
    private readonly onFocusIn = (event: FocusEvent): void => {
        const item = event.target instanceof HTMLElement ? event.target.closest(`.${this.classes.itemClass}`) : null
        if (this.ownsItem(item) && item.hasAttribute('tabindex')) {
            this.setTabStop(item)
        }
    }

    public connectedCallback(): void {
        this.addEventListener('keydown', this.onKeyDown)
        this.addEventListener('focusin', this.onFocusIn)
        this.addEventListener('pointerdown', this.onPointerDown)
        this.addEventListener('click', this.onClickCapture, true)
        this.ensureTabStop()
    }

    public disconnectedCallback(): void {
        this.removeElementListeners()
    }

    public removeElementListeners(): void {
        this.endDrag(false)
        this.removeEventListener('keydown', this.onKeyDown)
        this.removeEventListener('focusin', this.onFocusIn)
        this.removeEventListener('pointerdown', this.onPointerDown)
        this.removeEventListener('click', this.onClickCapture, true)
    }

    public update(dotNetRef?: Maybe<DotNetItemsViewRef>): void {
        if (isDotNetReference(dotNetRef)) {
            this.dotNetRef = dotNetRef
        }
        this.ensureTabStop()
    }

    /** Items rendered by this view, in page order. Nested views inside item content are excluded. */
    public getItems(): HTMLElement[] {
        return Array.from(this.querySelectorAll<HTMLElement>(`:scope > .${this.classes.prefix}-scroll > .${this.classes.prefix}-items > [data-nt-view-index]`))
    }

    protected getListElement(): HTMLElement | null {
        return this.querySelector<HTMLElement>(`:scope > .${this.classes.prefix}-scroll > .${this.classes.prefix}-items`)
    }

    protected ownsItem(item: Maybe<Element>): item is HTMLElement {
        return item instanceof HTMLElement && item.parentElement === this.getListElement()
    }

    private canReorder(item: HTMLElement): boolean {
        return this.dataset.reorder === 'true' && !isDisabled(item) && Number.isFinite(getIndex(item))
    }

    private getItemElements(selector = ''): HTMLElement[] {
        return Array.from(this.querySelectorAll<HTMLElement>(`:scope > .${this.classes.prefix}-scroll > .${this.classes.prefix}-items > .${this.classes.itemClass}${selector}`))
    }

    /** Focusable items when the items take focus themselves, otherwise the focusable controls inside items (multi-action views). */
    private getFocusStops(): HTMLElement[] {
        const items = this.getItemElements()
        if (items.some(item => item.hasAttribute('tabindex'))) {
            return items.filter(item => item.hasAttribute('tabindex') && !isDisabled(item))
        }
        return items.flatMap(item => Array.from(item.querySelectorAll<HTMLElement>(focusableSelector)))
    }

    private setTabStop(stop: HTMLElement): void {
        this.getItemElements('[tabindex]').forEach(item => {
            item.tabIndex = item === stop ? 0 : -1
        })
    }

    // Keeps exactly one tab stop after a render: the focused item, else the one .NET marked, else the first enabled item
    // (virtualized and selected-off-page views may not render the item .NET marked).
    private ensureTabStop(): void {
        const items = this.getItemElements('[tabindex]')
        const stop = items.find(item => item.contains(document.activeElement)) ?? items.find(item => item.tabIndex === 0) ?? items.find(item => !isDisabled(item)) ?? items[0]
        if (stop) {
            this.setTabStop(stop)
        }
    }

    private updateDrag(): void {
        const list = this.getListElement()
        if (this.drag && list) {
            this.layoutDrag(this.drag, list)
        }
    }

    private scheduleAutoScroll(): void {
        const drag = this.drag
        if (!drag || drag.scrollFrame !== null) {
            return
        }

        const scroller = findScrollContainer(drag.item)
        const isPage = scroller === document.scrollingElement || scroller === document.documentElement
        const top = isPage ? 0 : scroller.getBoundingClientRect().top
        const bottom = isPage ? window.innerHeight : scroller.getBoundingClientRect().bottom
        const speed = drag.clientY < top + autoScrollEdge ? -autoScrollSpeed * (1 - Math.max(0, drag.clientY - top) / autoScrollEdge)
            : drag.clientY > bottom - autoScrollEdge ? autoScrollSpeed * (1 - Math.max(0, bottom - drag.clientY) / autoScrollEdge)
                : 0
        if (speed === 0) {
            return
        }

        drag.scrollFrame = requestAnimationFrame(() => {
            drag.scrollFrame = null
            if (this.drag === drag) {
                const before = scroller.scrollTop
                scroller.scrollTop += speed
                if (scroller.scrollTop !== before) {
                    this.updateDrag()
                    this.scheduleAutoScroll()
                }
            }
        })
    }

    private endDrag(commit: boolean): void {
        const drag = this.drag
        if (!drag) {
            return
        }

        this.drag = null
        if (drag.scrollFrame !== null) {
            cancelAnimationFrame(drag.scrollFrame)
        }
        drag.handle.removeEventListener('pointermove', this.onPointerMove)
        drag.handle.removeEventListener('pointerup', this.onPointerUp)
        drag.handle.removeEventListener('pointercancel', this.onPointerCancel)
        drag.handle.removeEventListener('lostpointercapture', this.onPointerCancel)
        if (drag.handle.hasPointerCapture?.(drag.pointerId)) {
            drag.handle.releasePointerCapture(drag.pointerId)
        }
        this.classList.remove(`${this.classes.prefix}-dragging`)
        drag.item.classList.remove(`${this.classes.itemClass}-dragged`)
        if (commit && drag.toIndex !== drag.fromIndex) {
            void this.commitMove(drag.item, drag.fromIndex, drag.toIndex, false)
        }
        else {
            this.clearShifts()
        }
    }

    /** Raises the cancelable ntlistitemmove event, then commits through .NET or, in static SSR, moves the element in the page. */
    private async commitMove(item: HTMLElement, fromIndex: number, toIndex: number, fromKeyboard: boolean): Promise<void> {
        if (fromIndex === toIndex || this.committing) {
            this.clearShifts()
            return
        }

        const moveEvent = new CustomEvent('ntlistitemmove', { bubbles: true, cancelable: true, detail: { fromIndex, toIndex } })
        if (!this.dispatchEvent(moveEvent)) {
            this.clearShifts()
            return
        }

        const hadFocus = item.contains(document.activeElement)
        this.committing = true
        try {
            if (this.dotNetRef) {
                // Keep the dropped layout until Blazor renders the new order, then clear the offsets before that render paints:
                // clearing earlier shows the old order for a frame, and clearing after the call returns shows doubled offsets.
                const list = this.getListElement()
                const observer = new MutationObserver(() => this.clearShifts())
                if (list) {
                    observer.observe(list, { childList: true })
                }
                try {
                    await this.dotNetRef.invokeMethodAsync('MoveItemAsync', fromIndex, toIndex)
                }
                finally {
                    observer.disconnect()
                }
            }
            else {
                this.moveElement(item, fromIndex, toIndex)
            }
        }
        catch {
            // The move failed, for example because the circuit disconnected; the view keeps its order.
        }
        finally {
            this.committing = false
            this.clearShifts()
        }

        this.announce(toIndex)
        if (hadFocus || fromKeyboard) {
            const moved = this.getItems().find(candidate => getIndex(candidate) === toIndex)
            if (moved && !moved.contains(document.activeElement)) {
                (moved.hasAttribute('tabindex') ? moved : moved.querySelector<HTMLElement>(focusableSelector) ?? moved).focus()
            }
        }
    }

    /** Moves the element in the page (static SSR) and renumbers the items. Returns the items in their new order. */
    protected moveElement(item: HTMLElement, fromIndex: number, toIndex: number): HTMLElement[] {
        const items = this.getItems()
        const target = items.find(candidate => getIndex(candidate) === toIndex)
        if (!target) {
            return items
        }

        target.parentElement?.insertBefore(item, toIndex > fromIndex ? target.nextSibling : target)
        const reordered = this.getItems()
        const firstIndex = getIndex(items[0])
        reordered.forEach((candidate, position) => candidate.setAttribute('data-nt-view-index', String(firstIndex + position)))
        return reordered
    }

    protected clearShifts(): void {
        const items = this.getItems()
        if (!items.some(item => item.style.transform)) {
            return
        }

        // Settle without the shift transition, or items would animate back from their old offsets after the reorder.
        this.classList.add(`${this.classes.prefix}-settling`)
        for (const item of items) {
            item.style.transform = ''
        }
        void this.offsetHeight
        this.classList.remove(`${this.classes.prefix}-settling`)
    }

    private announce(toIndex: number): void {
        const region = this.querySelector<HTMLElement>(`:scope > .${this.classes.prefix}-live`)
        const template = this.dataset.announcement
        if (region && template) {
            const count = this.dataset.count ?? String(this.getItems().length)
            region.textContent = template.replace('{0}', String(toIndex + 1)).replace('{1}', count)
        }
    }
}

/** NTListView's page script: one column, Up and Down arrows that wrap, and a vertical drag. */
export class NTListViewElement extends NTItemsViewElement {
    protected readonly classes: ItemsViewClasses = { prefix: 'nt-list-view', itemClass: 'nt-list-item' }

    protected getFocusTarget(key: string, stops: HTMLElement[], current: number): number | null {
        // Arrows wrap at the ends of the list; Home and End go to the first and last stop.
        switch (key) {
            case 'ArrowDown':
            case 'ArrowRight':
                return (current + 1) % stops.length
            case 'ArrowUp':
            case 'ArrowLeft':
                return (current - 1 + stops.length) % stops.length
            case 'Home':
                return 0
            case 'End':
                return stops.length - 1
            default:
                return null
        }
    }

    protected getMoveTarget(key: string, fromIndex: number, firstIndex: number, lastIndex: number): number | null {
        const step = key === 'ArrowUp' ? -1 : key === 'ArrowDown' ? 1 : 0
        return step === 0 ? null : Math.min(Math.max(fromIndex + step, firstIndex), lastIndex)
    }

    protected layoutDrag(drag: DragState, list: HTMLElement): void {
        // offsetTop ignores transforms, so positions stay in layout space while items are shifted or the list scrolls.
        const offset = drag.clientY - drag.startY - (list.getBoundingClientRect().top - drag.startListTop)
        drag.item.style.transform = `translateY(${offset}px)`
        const center = drag.item.offsetTop + (drag.item.offsetHeight / 2) + offset
        const shift = drag.item.offsetHeight + (Number.parseFloat(getComputedStyle(drag.item).marginBottom) || 0)
        let toIndex = drag.fromIndex
        const items = this.getItems()
        for (const item of items) {
            const index = getIndex(item)
            const middle = item.offsetTop + (item.offsetHeight / 2)
            if (index > drag.fromIndex && center > middle) {
                toIndex = Math.max(toIndex, index)
            }
            else if (index < drag.fromIndex && center < middle) {
                toIndex = Math.min(toIndex, index)
            }
        }

        drag.toIndex = toIndex
        for (const item of items) {
            if (item !== drag.item) {
                const index = getIndex(item)
                item.style.transform = index > drag.fromIndex && index <= toIndex ? `translateY(${-shift}px)`
                    : index < drag.fromIndex && index >= toIndex ? `translateY(${shift}px)`
                        : ''
            }
        }
    }

    protected override moveElement(item: HTMLElement, fromIndex: number, toIndex: number): HTMLElement[] {
        // The first and last shapes belong to positions, not to the moved items.
        const items = this.getItems()
        const first = items.find(candidate => candidate.classList.contains('nt-list-item-first'))
        const last = items.find(candidate => candidate.classList.contains('nt-list-item-last'))
        const reordered = super.moveElement(item, fromIndex, toIndex)
        if (first && reordered.length > 0) {
            first.classList.remove('nt-list-item-first')
            reordered[0].classList.add('nt-list-item-first')
        }
        if (last && reordered.length > 0) {
            last.classList.remove('nt-list-item-last')
            reordered[reordered.length - 1].classList.add('nt-list-item-last')
        }
        return reordered
    }
}

export function onLoad(element: Maybe<HTMLElement>, dotNetRef: Maybe<DotNetItemsViewRef>): void {
    if (!customElements.get('nt-list-view')) {
        customElements.define('nt-list-view', NTListViewElement)
    }
    if (element instanceof NTListViewElement) {
        element.update(dotNetRef)
    }
}

export function onUpdate(element: Maybe<HTMLElement>, dotNetRef: Maybe<DotNetItemsViewRef>): void {
    if (element instanceof NTListViewElement) {
        element.update(dotNetRef)
    }
}

export function onDispose(element: Maybe<HTMLElement>): void {
    if (element instanceof NTListViewElement) {
        element.removeElementListeners()
    }
}
