type Maybe<T> = T | null | undefined
type LayoutName = 'multi-browse' | 'uncontained' | 'uncontained-multi-aspect-ratio' | 'hero' | 'center-aligned-hero' | 'full-screen'

interface DotNetCarouselRef {
    invokeMethodAsync(methodName: 'NotifyIndexChangedAsync', index: number): Promise<unknown> | void
}

interface ItemGeometry {
    readonly size: number
    readonly start: number
}

interface MultiBrowseArrangement {
    readonly large: number
    readonly largeCount: number
    readonly medium: number
    readonly small: number
}

interface ContainedLayout {
    readonly containerSize: number
    readonly focalCount: number
    readonly keylines: ReadonlyMap<number, ItemGeometry>
    readonly largestSize: number
    readonly maximumKeyline: number
    readonly minimumKeyline: number
    readonly smallSize: number
    readonly states: readonly (readonly ItemGeometry[])[]
    readonly step: number
}

interface DragState {
    lastAxis: number
    lastTime: number
    moved: boolean
    pointerId: number
    startAxis: number
    startScroll: number
    velocity: number
}

interface TransferredInteractionState {
    readonly activeIndex: number
    readonly autoPlayUserPaused: boolean
    readonly dragState: DragState | null
    readonly expiresAt: number
    readonly itemCount: number
    readonly logicalScroll: number
}

declare global {
    interface HTMLElementTagNameMap {
        'nt-carousel': NTCarouselElement
    }
}

const gap = 8
const horizontalPadding = 16
const verticalPadding = 8
const pointerMoveThreshold = 6
const parallaxDistance = 24
const anchorSize = 1
const preferredItemWidthDefault = 186
const interactionTransferLifetime = 1500
// A looping carousel scrolls through this much native range per side before it recenters on settling.
const loopReach = 20000
const transferredInteractions = new Map<string, TransferredInteractionState>()

function clamp(value: number, minimum: number, maximum: number): number {
    return Math.min(maximum, Math.max(minimum, value))
}

function isDotNetReference(value: unknown): value is DotNetCarouselRef {
    return typeof (value as DotNetCarouselRef | null)?.invokeMethodAsync === 'function'
}

function isCarouselElement(value: unknown): value is NTCarouselElement {
    return value instanceof NTCarouselElement
}

function wrapIndex(value: number, count: number): number {
    return ((value % count) + count) % count
}

function lerp(start: number, end: number, progress: number): number {
    return start + ((end - start) * progress)
}

function parseBoolean(value: string | null, fallback: boolean): boolean {
    if (value == null) {
        return fallback
    }

    return !['false', '0', 'no', 'off'].includes(value.trim().toLowerCase())
}

function parsePositiveNumber(value: string | null): number | null {
    if (value == null || value.trim() === '') {
        return null
    }

    const parsed = Number.parseFloat(value)
    return Number.isFinite(parsed) && parsed > 0 ? parsed : null
}

export class NTCarouselElement extends HTMLElement {
    private activeIndex = 0
    private allowDragging = true
    private animationFrame: number | null = null
    private animationGeneration = 0
    private autoPlayDueAt = 0
    private autoPlayIntervalMs: number | null = null
    private autoPlayTimer: number | null = null
    private autoPlayUserPaused = false
    private containedLayout: ContainedLayout | null = null
    private dotNetRef: DotNetCarouselRef | null = null
    private dragState: DragState | null = null
    private heldIndex: number | null = null
    private heldRemaining: number | null = null
    private holdPointerId: number | null = null
    private hovering = false
    private indicatorActive = -1
    private indicators: HTMLElement | null = null
    private pointerPressed = false
    private initialized = false
    private isRtl = false
    private itemPositions: number[] = []
    private itemSizes: number[] = []
    // The rendered items, then any copies a loop adds when it has too few items to fill every slot.
    private items: HTMLElement[] = []
    private sourceItems: HTMLElement[] = []
    private lastNotifiedIndex = 0
    private lastLogicalScroll = 0
    private layout: LayoutName = 'multi-browse'
    // Looping keeps one cycle of snap positions in the middle of a long native range; items render from the position within the cycle.
    private loopCycle = 0
    private loopRequested = false
    private looping = false
    private trackSize = 0
    private maxLargeItemWidth: number | null = null
    private preferredItemWidth = preferredItemWidthDefault
    private maxScroll = 0
    private mutationObserver: MutationObserver | null = null
    private reducedMotion = false
    private readonly reducedMotionQuery = window.matchMedia('(prefers-reduced-motion: reduce)')
    private resizeObserver: ResizeObserver | null = null
    private restoreInteractionFrame: number | null = null
    private scrollEndTimer: number | null = null
    private scrollFrame: number | null = null
    private autoPlayControl: HTMLButtonElement | null = null
    private snapEnabled = true
    private snapPositions: number[] = []
    private suppressNextClick = false
    private track: HTMLElement | null = null
    private viewport: HTMLElement | null = null

    private readonly onClickCapture = (event: MouseEvent): void => {
        if (this.suppressNextClick) {
            event.preventDefault()
            event.stopImmediatePropagation()
            this.suppressNextClick = false
            return
        }

        const control = (event.target as Element | null)?.closest('[data-autoplay-control]')
        if (control && control === this.autoPlayControl) {
            this.setAutoPlayPaused(!this.autoPlayUserPaused)
        }
    }

    private readonly onFocusIn = (event: FocusEvent): void => {
        // With dots shown, focus from a press is part of a grab or a dot click: the dots follow where the carousel settles, and
        // rotation pauses only while the press lasts. Keyboard focus still moves the current item and pauses rotation.
        if (this.indicators && (this.pointerPressed || this.indicators.contains(event.target as Node | null))) {
            return
        }

        const item = (event.target as Element | null)?.closest<HTMLElement>('[data-carousel-item]')
        if (item) {
            const index = this.items.indexOf(item)
            if (index >= 0) {
                this.activeIndex = index
                this.updateTabStops(index)
            }
        }

        this.setAutoPlayPaused(true)
    }

    private readonly onPointerPressChange = (event: PointerEvent): void => {
        this.pointerPressed = event.type === 'pointerdown'
    }

    private readonly onKeyDown = (event: KeyboardEvent): void => {
        const item = (event.target as Element | null)?.closest<HTMLElement>('[data-carousel-item]')
        if (!item) {
            return
        }

        const currentIndex = this.items.indexOf(item)
        if (currentIndex < 0) {
            return
        }

        if ((event.key === 'Enter' || event.key === ' ') && item.dataset.clickable === 'true' && item.dataset.disabled !== 'true') {
            event.preventDefault()
            item.querySelector<HTMLElement>('.nt-carousel-item-content')?.click()
            return
        }

        let targetIndex: number | null = null
        if (event.key === 'Home') {
            targetIndex = 0
        }
        else if (event.key === 'End') {
            targetIndex = this.sourceItems.length - 1
        }
        else if (this.layout === 'full-screen') {
            if (event.key === 'ArrowUp') {
                targetIndex = currentIndex - 1
            }
            else if (event.key === 'ArrowDown') {
                targetIndex = currentIndex + 1
            }
        }
        else if (event.key === 'ArrowLeft') {
            targetIndex = currentIndex + (this.isRtl ? 1 : -1)
        }
        else if (event.key === 'ArrowRight') {
            targetIndex = currentIndex + (this.isRtl ? -1 : 1)
        }

        if (targetIndex == null) {
            return
        }

        event.preventDefault()
        this.clearAutoPlayTimer()
        if (this.looping) {
            const direction = event.key === 'Home' || event.key === 'End' ? 0 : Math.sign(targetIndex - currentIndex)
            const index = wrapIndex(targetIndex, this.items.length)
            this.animateToIndex(index, true, 0, this.getLoopSnap(index, this.getLogicalScroll(), direction))
            return
        }
        this.animateToIndex(clamp(targetIndex, 0, this.items.length - 1), true)
    }

    private readonly onPointerDown = (event: PointerEvent): void => {
        this.cancelAnimation()
        if (!this.viewport || (event.pointerType === 'mouse' && event.button !== 0)) {
            return
        }
        if (event.pointerType === 'touch') {
            this.holdAutoPlay()
            return
        }
        if (!this.allowDragging) {
            return
        }

        const axis = this.layout === 'full-screen' ? event.clientY : event.clientX
        this.dragState = {
            lastAxis: axis,
            lastTime: event.timeStamp,
            moved: false,
            pointerId: event.pointerId,
            startAxis: axis,
            startScroll: this.getLogicalScroll(),
            velocity: 0
        }
        this.holdAutoPlay()
    }

    // A press stays an ordinary click on the pressed link or button until it moves past the threshold: capturing the
    // pointer any sooner makes Chromium send that click to the viewport.
    private startDragging(): void {
        if (!this.viewport || !this.dragState) {
            return
        }

        this.viewport.classList.add('nt-carousel-dragging')
        window.getSelection()?.removeAllRanges()
        try {
            this.viewport.setPointerCapture(this.dragState.pointerId)
        }
        catch {
            // The pointer is already up or gone; the drag continues while it stays over the viewport.
        }
    }

    // Without capture, a press that leaves the viewport before it moves far enough to drag would never see its pointerup.
    private readonly onViewportPointerLeave = (event: PointerEvent): void => {
        if (this.dragState && !this.dragState.moved) {
            this.onPointerUp(event)
        }
    }

    // A press on a link or image would otherwise start a native drag, which cancels the pointer and ends the carousel drag.
    private readonly onDragStart = (event: DragEvent): void => {
        if (this.dragState) {
            event.preventDefault()
        }
    }

    private readonly onPointerMove = (event: PointerEvent): void => {
        if (!this.viewport || !this.dragState || this.dragState.pointerId !== event.pointerId) {
            return
        }

        const axis = this.layout === 'full-screen' ? event.clientY : event.clientX
        const delta = axis - this.dragState.startAxis
        const direction = this.layout !== 'full-screen' && this.isRtl ? 1 : -1
        const target = this.dragState.startScroll + (delta * direction)
        const elapsed = Math.max(1, event.timeStamp - this.dragState.lastTime)
        const logicalDelta = (axis - this.dragState.lastAxis) * direction

        this.dragState.velocity = (this.dragState.velocity * 0.72) + ((logicalDelta / elapsed) * 0.28)
        this.dragState.lastAxis = axis
        this.dragState.lastTime = event.timeStamp
        if (!this.dragState.moved) {
            if (Math.abs(delta) < pointerMoveThreshold) {
                return
            }

            this.dragState.moved = true
            this.startDragging()
        }

        this.setLogicalScroll(target)
        this.scheduleRender()
        event.preventDefault()
    }

    private readonly onPointerUp = (event: PointerEvent): void => {
        if (!this.viewport) {
            return
        }
        if (!this.dragState) {
            if (event.pointerType === 'touch') {
                this.resumeAutoPlay()
            }
            return
        }
        if (this.dragState.pointerId !== event.pointerId) {
            return
        }

        const releaseVelocity = this.dragState.velocity
        const projectedScroll = this.getLogicalScroll() + (releaseVelocity * 220)
        const singleStep = this.layout === 'hero' || this.layout === 'center-aligned-hero' || this.layout === 'full-screen'
        let targetIndex = this.findNearestIndex(projectedScroll)
        let targetPosition: number | undefined
        if (this.looping) {
            const target = this.findNearestSnap(projectedScroll)
            const start = this.findNearestSnap(this.dragState.startScroll)
            const direction = Math.sign(target.position - start.position)
            targetIndex = singleStep && direction !== 0 ? wrapIndex(start.index + direction, this.items.length) : target.index
            targetPosition = singleStep && direction !== 0 ? this.getLoopSnap(targetIndex, start.position, direction) : target.position
        }
        else if (singleStep) {
            const startingIndex = this.findNearestIndex(this.dragState.startScroll)
            targetIndex = clamp(targetIndex, startingIndex - 1, startingIndex + 1)
        }
        this.suppressNextClick = this.dragState.moved
        window.setTimeout(() => {
            this.suppressNextClick = false
        }, 0)
        this.dragState = null
        this.viewport.classList.remove('nt-carousel-dragging')
        if (this.viewport.hasPointerCapture(event.pointerId)) {
            this.viewport.releasePointerCapture(event.pointerId)
        }

        if (this.snapEnabled) {
            if (targetPosition == null) {
                this.animateToIndex(targetIndex, false, releaseVelocity)
            }
            else {
                this.animateToIndex(targetIndex, false, releaseVelocity, targetPosition)
            }
        }
        else {
            this.finishSettlement(this.findNearestSnap(this.getLogicalScroll()).index)
        }
    }

    private readonly onReducedMotionChange = (): void => {
        this.cancelAnimation()
        this.reducedMotion = this.reducedMotionQuery.matches
        if (this.reducedMotion) {
            this.setAutoPlayPaused(true)
        }
        this.layoutCarousel()
    }

    private readonly onScroll = (): void => {
        this.getLogicalScroll()
        this.clearAutoPlayTimer()
        if (this.animationFrame == null) {
            this.scheduleRender()
        }
        if (!this.viewport || 'onscrollend' in this.viewport) {
            return
        }
        if (this.scrollEndTimer != null) {
            window.clearTimeout(this.scrollEndTimer)
        }
        this.scrollEndTimer = window.setTimeout(() => this.handleScrollEnd(), 140)
    }

    private readonly onScrollEnd = (): void => {
        this.handleScrollEnd()
    }

    // Only a wheel along the carousel's axis scrolls it; scrolling the page past it leaves the rotation alone.
    private readonly onWheel = (event: WheelEvent): void => {
        const along = this.layout === 'full-screen' ? event.deltaY : event.deltaX || (event.shiftKey ? event.deltaY : 0)
        if (along === 0) {
            return
        }
        this.cancelAnimation()
        this.scheduleAutoPlay()
    }

    private readonly onVisibilityChange = (): void => {
        if (document.hidden) {
            this.cancelAnimation()
            this.clearAutoPlayTimer()
        }
        else {
            this.scheduleAutoPlay()
        }
    }

    public connectedCallback(): void {
        this.update()
        this.observeMutations()
        this.restoreInteractionFrame = requestAnimationFrame(() => {
            this.restoreInteractionFrame = null
            this.restoreTransferredInteraction()
        })
    }

    public disconnectedCallback(): void {
        this.preserveInteractionForReplacement()
        this.removeElementListeners()
    }

    public removeElementListeners(): void {
        this.cancelAnimation()
        this.clearAutoPlayTimer()
        if (this.scrollEndTimer != null) {
            window.clearTimeout(this.scrollEndTimer)
            this.scrollEndTimer = null
        }
        if (this.scrollFrame != null) {
            cancelAnimationFrame(this.scrollFrame)
            this.scrollFrame = null
        }
        if (this.restoreInteractionFrame != null) {
            cancelAnimationFrame(this.restoreInteractionFrame)
            this.restoreInteractionFrame = null
        }

        this.resizeObserver?.disconnect()
        this.resizeObserver = null
        this.mutationObserver?.disconnect()
        this.mutationObserver = null
        this.reducedMotionQuery.removeEventListener('change', this.onReducedMotionChange)
        document.removeEventListener('visibilitychange', this.onVisibilityChange)
        this.removeEventListener('click', this.onClickCapture, true)
        this.removeEventListener('focusin', this.onFocusIn)
        this.removeEventListener('pointerdown', this.onPointerPressChange, true)
        this.removeEventListener('pointerup', this.onPointerPressChange, true)
        this.removeEventListener('pointercancel', this.onPointerPressChange, true)
        this.removeEventListener('keydown', this.onKeyDown)
        this.removeEventListener('pointerenter', this.onPointerEnter)
        this.removeEventListener('pointerleave', this.onPointerLeave)
        this.setIndicators(null)
        this.viewport?.removeEventListener('pointerdown', this.onPointerDown)
        this.viewport?.removeEventListener('pointermove', this.onPointerMove)
        this.viewport?.removeEventListener('pointerup', this.onPointerUp)
        this.viewport?.removeEventListener('pointercancel', this.onPointerUp)
        this.viewport?.removeEventListener('dragstart', this.onDragStart)
        this.viewport?.removeEventListener('pointerleave', this.onViewportPointerLeave)
        this.viewport?.removeEventListener('scroll', this.onScroll)
        this.viewport?.removeEventListener('scrollend', this.onScrollEnd)
        this.viewport?.removeEventListener('wheel', this.onWheel)
        this.initialized = false
    }

    public update(dotNetRef?: Maybe<DotNetCarouselRef>): void {
        if (isDotNetReference(dotNetRef)) {
            this.dotNetRef = dotNetRef
        }

        const viewport = this.querySelector<HTMLElement>(':scope > [data-carousel-viewport]')
        const track = viewport?.querySelector<HTMLElement>(':scope > [data-carousel-track]') ?? null
        if (!viewport || !track) {
            return
        }

        const elementsChanged = viewport !== this.viewport || track !== this.track
        const replacedInteraction = elementsChanged && this.initialized ? this.captureInteractionState() : null
        if (elementsChanged && this.initialized) {
            this.removeElementListeners()
        }

        this.viewport = viewport
        this.track = track
        track.querySelectorAll(':scope > [data-carousel-copy]').forEach(copy => copy.remove())
        this.sourceItems = Array.from(track.querySelectorAll<HTMLElement>(':scope > [data-carousel-item]'))
        this.items = [...this.sourceItems]
        this.updateItemLabels()
        this.layout = this.readLayout()
        this.allowDragging = parseBoolean(this.dataset.allowDragging ?? null, true)
        this.snapEnabled = parseBoolean(this.dataset.snap ?? null, true)
        this.loopRequested = parseBoolean(this.dataset.loop ?? null, false)
        const previousInterval = this.autoPlayIntervalMs
        this.autoPlayIntervalMs = parsePositiveNumber(this.dataset.autoPlayInterval ?? null)
        this.autoPlayIntervalMs = this.autoPlayIntervalMs == null ? null : this.autoPlayIntervalMs * 1000
        this.maxLargeItemWidth = parsePositiveNumber(this.dataset.maxLargeWidth ?? null)
        this.preferredItemWidth = parsePositiveNumber(this.dataset.preferredItemWidth ?? null) ?? preferredItemWidthDefault
        this.isRtl = getComputedStyle(this).direction === 'rtl'
        this.reducedMotion = this.reducedMotionQuery.matches
        this.viewport.style.direction = 'ltr'
        for (const item of this.items) {
            item.style.direction = this.isRtl ? 'rtl' : 'ltr'
        }

        this.updateAutoPlayControl()
        if (!this.initialized) {
            this.addElementListeners()
        }
        this.setIndicators(this.querySelector<HTMLElement>(':scope > [data-carousel-indicators]'))

        this.activeIndex = clamp(this.activeIndex, 0, Math.max(0, this.items.length - 1))
        this.lastNotifiedIndex = clamp(this.lastNotifiedIndex, 0, Math.max(0, this.items.length - 1))
        this.layoutCarousel()
        if (replacedInteraction) {
            this.applyTransferredInteraction(replacedInteraction)
        }
        else {
            this.restoreTransferredInteraction()
        }
        this.observeMutations()
        // Re-renders and enhanced navigation call update again; a running interval keeps going so the progress dot doesn't restart.
        if (this.autoPlayTimer == null || this.autoPlayIntervalMs !== previousInterval || this.sourceItems.length < 2) {
            this.scheduleAutoPlay()
        }
    }

    // Hovering pauses rotation unless dots are shown, where the progress keeps running; data-pause-on-hover overrides either way.
    // Touch has no hover: holding the carousel pauses it instead.
    private readonly onPointerEnter = (event: PointerEvent): void => {
        const pauseOnHover = this.dataset.pauseOnHover == null ? !this.indicators : parseBoolean(this.dataset.pauseOnHover, false)
        if (!pauseOnHover || event.pointerType === 'touch') {
            return
        }

        this.hovering = true
        this.holdAutoPlay()
    }

    private readonly onPointerLeave = (): void => {
        if (!this.hovering) {
            return
        }

        this.hovering = false
        // With dots the fill shows where rotation stopped, so it continues from there; without them a fresh interval starts.
        if (!this.indicators) {
            this.heldIndex = null
        }
        this.resumeAutoPlay()
    }

    private readonly onIndicatorClick = (event: MouseEvent): void => {
        const index = this.getIndicatorIndex(event.target)
        if (index != null && index !== this.activeIndex) {
            this.clearAutoPlayTimer()
            this.animateToIndex(index)
        }
    }

    // Holding the current dot freezes rotation and its progress; letting go continues the interval where it stopped.
    private readonly onIndicatorPointerDown = (event: PointerEvent): void => {
        const button = this.getIndicatorButton(event.target)
        if (!button || Number(button.dataset.index) !== this.activeIndex || this.autoPlayIntervalMs == null || this.holdPointerId != null || (event.pointerType === 'mouse' && event.button !== 0)) {
            return
        }

        this.holdPointerId = event.pointerId
        button.setAttribute('data-held', '')
        this.holdAutoPlay()
        button.setPointerCapture?.(event.pointerId)
    }

    private readonly onIndicatorPointerUp = (event: PointerEvent): void => {
        if (this.holdPointerId !== event.pointerId) {
            return
        }

        this.holdPointerId = null
        this.indicators?.querySelector(':scope > [data-held]')?.removeAttribute('data-held')
        this.resumeAutoPlay()
    }

    private addElementListeners(): void {
        if (!this.viewport) {
            return
        }

        this.initialized = true
        this.addEventListener('click', this.onClickCapture, true)
        this.addEventListener('focusin', this.onFocusIn)
        this.addEventListener('pointerdown', this.onPointerPressChange, true)
        this.addEventListener('pointerup', this.onPointerPressChange, true)
        this.addEventListener('pointercancel', this.onPointerPressChange, true)
        this.addEventListener('keydown', this.onKeyDown)
        this.addEventListener('pointerenter', this.onPointerEnter)
        this.addEventListener('pointerleave', this.onPointerLeave)
        this.viewport.addEventListener('pointerdown', this.onPointerDown)
        this.viewport.addEventListener('pointermove', this.onPointerMove, { passive: false })
        this.viewport.addEventListener('pointerup', this.onPointerUp)
        this.viewport.addEventListener('pointercancel', this.onPointerUp)
        this.viewport.addEventListener('dragstart', this.onDragStart)
        this.viewport.addEventListener('pointerleave', this.onViewportPointerLeave)
        this.viewport.addEventListener('scroll', this.onScroll, { passive: true })
        this.viewport.addEventListener('scrollend', this.onScrollEnd)
        this.viewport.addEventListener('wheel', this.onWheel, { passive: true })
        this.reducedMotionQuery.addEventListener('change', this.onReducedMotionChange)
        document.addEventListener('visibilitychange', this.onVisibilityChange)
        this.resizeObserver = new ResizeObserver(() => this.layoutCarousel())
        this.resizeObserver.observe(this.viewport)
    }

    private animateToIndex(index: number, focus = false, initialVelocity = 0, targetPosition?: number): void {
        if (!this.viewport || this.snapPositions.length === 0) {
            return
        }

        const targetIndex = clamp(index, 0, this.snapPositions.length - 1)
        const start = this.getLogicalScroll()
        const target = targetPosition ?? (this.looping ? this.getLoopSnap(targetIndex, start, 0) : this.snapPositions[targetIndex])
        this.activeIndex = targetIndex
        this.updateTabStops(targetIndex)
        // A loop copy can't take focus; its real item gets it once settling has moved it into place.
        const focusTarget: HTMLElement | undefined = this.sourceItems[targetIndex]
        const settle = (): void => {
            this.finishSettlement(targetIndex)
            if (focus) {
                this.items[this.activeIndex]?.focus({ preventScroll: true })
            }
        }
        focusTarget?.removeAttribute('aria-hidden')
        if (focus && focusTarget) {
            focusTarget.style.visibility = 'visible'
            focusTarget.focus({ preventScroll: true })
        }

        if (this.reducedMotion || Math.abs(target - start) < 1) {
            this.setLogicalScroll(target)
            this.renderItems()
            settle()
            return
        }

        this.cancelAnimation()
        const generation = this.animationGeneration
        const startedAt = performance.now()
        const distance = Math.abs(target - start)
        const directedVelocity = Math.sign(target - start) * initialVelocity
        const duration = clamp(180 + (distance * 0.45) - (Math.max(0, directedVelocity) * 60), 180, 500)
        const initialSlope = clamp(Math.max(0, directedVelocity) * duration / distance, 0, 3)
        const tick = (now: number): void => {
            if (generation !== this.animationGeneration) {
                return
            }

            const progress = clamp((now - startedAt) / duration, 0, 1)
            const progressSquared = progress * progress
            const progressCubed = progressSquared * progress
            const eased = ((progressCubed - (2 * progressSquared) + progress) * initialSlope) + (-2 * progressCubed) + (3 * progressSquared)
            this.setLogicalScroll(lerp(start, target, eased))
            this.renderItems()
            if (progress < 1) {
                this.animationFrame = requestAnimationFrame(tick)
            }
            else {
                this.animationFrame = null
                settle()
            }
        }
        this.animationFrame = requestAnimationFrame(tick)
    }

    private cancelAnimation(): void {
        this.animationGeneration++
        if (this.animationFrame != null) {
            cancelAnimationFrame(this.animationFrame)
            this.animationFrame = null
        }
    }

    // Holding the carousel or its current dot stops rotation, keeping the time left so a release on the same item continues it.
    private holdAutoPlay(): void {
        if (this.heldIndex == null) {
            this.heldIndex = this.activeIndex
            this.heldRemaining = this.autoPlayTimer == null ? null : Math.max(0, this.autoPlayDueAt - performance.now())
        }
        this.clearAutoPlayTimer()
    }

    private resumeAutoPlay(): void {
        // Still hovered or held: keep the paused time for when that ends.
        if (this.hovering || this.holdPointerId != null) {
            return
        }

        const remaining = this.heldIndex === this.activeIndex ? this.heldRemaining : null
        this.heldIndex = null
        this.heldRemaining = null
        this.scheduleAutoPlay(remaining ?? undefined)
    }

    private clearAutoPlayTimer(): void {
        if (this.autoPlayTimer != null) {
            window.clearTimeout(this.autoPlayTimer)
            this.autoPlayTimer = null
        }
        this.indicators?.removeAttribute('data-autoplay-running')
    }

    private createContainedLayout(width: number): ContainedLayout {
        if (this.reducedMotion) {
            const hero = this.layout === 'hero' || this.layout === 'center-aligned-hero'
            const size = hero ? Math.max(120, width - 48) : Math.max(96, Math.min(this.maxLargeItemWidth ?? 240, (width - gap) / 2.2))
            const visibleCount = Math.max(2, Math.ceil(width / (size + gap)) + 1)
            const keylines = new Map<number, ItemGeometry>()
            for (let index = 0; index < visibleCount; index++) {
                keylines.set(index, { start: index * (size + gap), size })
            }

            return { containerSize: width, focalCount: 1, keylines, largestSize: size, maximumKeyline: visibleCount - 1, minimumKeyline: 0, smallSize: size, states: [[...keylines.values()]], step: size + gap }
        }

        const available = Math.max(120, width - (horizontalPadding * 2))
        const targetLarge = Math.min(this.preferredItemWidth, this.maxLargeItemWidth ?? Number.POSITIVE_INFINITY, available)
        const small = clamp(targetLarge / 3, 40, 56)
        const keylines = new Map<number, ItemGeometry>()
        if (this.layout === 'hero') {
            const large = Math.max(80, Math.min(this.maxLargeItemWidth ?? Number.POSITIVE_INFINITY, available - small - gap))
            const groupWidth = large + gap + small
            const start = horizontalPadding + Math.max(0, (available - groupWidth) / 2)
            keylines.set(0, { start, size: large })
            keylines.set(1, { start: start + large + gap, size: small })
            return { containerSize: width, focalCount: 1, keylines, largestSize: large, maximumKeyline: 1, minimumKeyline: 0, smallSize: small, states: [[...keylines.values()]], step: large + gap }
        }

        if (this.layout === 'center-aligned-hero') {
            const large = Math.max(80, Math.min(this.maxLargeItemWidth ?? Number.POSITIVE_INFINITY, available - (small * 2) - (gap * 2)))
            const groupWidth = large + (small * 2) + (gap * 2)
            const start = horizontalPadding + Math.max(0, (available - groupWidth) / 2)
            keylines.set(-1, { start, size: small })
            keylines.set(0, { start: start + small + gap, size: large })
            keylines.set(1, { start: start + small + gap + large + gap, size: small })
            return { containerSize: width, focalCount: 1, keylines, largestSize: large, maximumKeyline: 1, minimumKeyline: -1, smallSize: small, states: [[...keylines.values()]], step: large + gap }
        }

        const arrangement = this.createMultiBrowseArrangement(available, targetLarge)
        const sizes = [...Array<number>(arrangement.largeCount).fill(arrangement.large), arrangement.medium, arrangement.small]
        const states: ItemGeometry[][] = []
        for (let stateIndex = 0; stateIndex <= sizes.length - arrangement.largeCount; stateIndex++) {
            if (stateIndex > 0) {
                sizes.splice(stateIndex - 1, 0, sizes.pop()!)
            }
            let start = horizontalPadding
            const state = sizes.map(size => {
                const geometry = { start, size }
                start += size + gap
                return geometry
            })
            states.push(state)
        }
        states[0].forEach((geometry, index) => keylines.set(index, geometry))
        return {
            containerSize: width,
            focalCount: arrangement.largeCount,
            keylines,
            largestSize: arrangement.large,
            maximumKeyline: states[0].length - 1,
            minimumKeyline: 0,
            smallSize: arrangement.small,
            states,
            step: arrangement.large + gap
        }
    }

    private createMultiBrowseArrangement(available: number, targetLarge: number): MultiBrowseArrangement {
        const targetSmall = clamp(targetLarge / 3, 40, 56)
        const targetMedium = (targetLarge + targetSmall) / 2
        // A loop has no end, so its copies can fill every large slot; otherwise the items cap how many are large.
        const itemLimit = this.loopRequested && this.sourceItems.length >= 2 ? Number.POSITIVE_INFINITY : this.sourceItems.length
        const maximumLargeCount = Math.max(1, Math.min(itemLimit - 2, Math.floor((available - targetMedium - targetSmall - (gap * 2)) / (targetLarge + gap))))
        let best: (MultiBrowseArrangement & { cost: number }) | null = null

        for (let largeCount = maximumLargeCount; largeCount >= 1; largeCount--) {
            const spacing = gap * (largeCount + 1)
            let large = targetLarge
            let medium = targetMedium
            let small = targetSmall
            let delta = available - spacing - (large * largeCount) - medium - small

            const adjustedSmall = clamp(small + delta, 40, 56)
            delta -= adjustedSmall - small
            small = adjustedSmall
            const adjustedMedium = clamp(medium + delta, small, large)
            delta -= adjustedMedium - medium
            medium = adjustedMedium
            large += delta / largeCount

            if (large < medium || large <= 0) {
                continue
            }

            const cost = (Math.abs(large - targetLarge) * largeCount) + Math.abs(medium - targetMedium) + Math.abs(small - targetSmall)
            if (!best || cost < best.cost || (Math.abs(cost - best.cost) < 0.01 && largeCount > best.largeCount)) {
                best = { cost, large, largeCount, medium, small }
            }
        }

        return best ?? { large: available - 96, largeCount: 1, medium: 48, small: 40 }
    }

    private findNearestIndex(scroll: number): number {
        if (this.snapPositions.length === 0) {
            return 0
        }

        let nearestIndex = 0
        let nearestDistance = Number.POSITIVE_INFINITY
        for (let index = 0; index < this.snapPositions.length; index++) {
            const distance = Math.abs(this.snapPositions[index] - scroll)
            if (distance < nearestDistance) {
                nearestDistance = distance
                nearestIndex = index
            }
        }

        const activeDistance = Math.abs(this.snapPositions[this.activeIndex] - scroll)
        if (Math.abs(activeDistance - nearestDistance) < 0.5) {
            return this.activeIndex
        }

        return nearestIndex
    }

    // The nearest snap in any cycle, for a looping carousel; otherwise the nearest of the fixed snaps.
    private findNearestSnap(scroll: number): { index: number, position: number } {
        if (!this.looping) {
            const index = this.findNearestIndex(scroll)
            return { index, position: this.snapPositions[index] ?? 0 }
        }

        const cycle = Math.floor(scroll / this.loopCycle)
        let best = { index: 0, position: this.snapPositions[0] }
        for (let offset = -1; offset <= 1; offset++) {
            for (let index = 0; index < this.snapPositions.length; index++) {
                const position = this.snapPositions[index] + ((cycle + offset - this.getLoopMiddle()) * this.loopCycle)
                if (Math.abs(position - scroll) < Math.abs(best.position - scroll)) {
                    best = { index, position }
                }
            }
        }
        return best
    }

    // The copy of an item's snap to move to: the nearest one, or the first one past the current position in the given direction.
    private getLoopSnap(index: number, from: number, direction: number): number {
        const base = this.snapPositions[index] - (this.getLoopMiddle() * this.loopCycle)
        const cycle = Math.floor((from - base) / this.loopCycle)
        const candidates = [cycle - 1, cycle, cycle + 1, cycle + 2].map(value => base + (value * this.loopCycle))
        if (direction > 0) {
            return candidates.find(position => position > from + 0.5) ?? candidates[3]
        }
        if (direction < 0) {
            return [...candidates].reverse().find(position => position < from - 0.5) ?? candidates[0]
        }
        return candidates.reduce((best, position) => Math.abs(position - from) < Math.abs(best - from) ? position : best)
    }

    private getLoopMiddle(): number {
        return Math.floor(this.maxScroll / this.loopCycle / 2)
    }

    // How many sets of the items a loop needs so that none has to show in two places at once.
    private getLoopSets(slotCount: number): number {
        return Math.ceil(Math.max(3, slotCount) / this.sourceItems.length)
    }

    // Loops two or more items. When they can't fill every slot, the track gets inert copies of whole sets of them; the copies are
    // hidden from assistive technology and never take focus, and settling moves the real item into place.
    private prepareLoop(sets: number): boolean {
        const looping = this.loopRequested && this.sourceItems.length >= 2
        const copyCount = looping ? (sets - 1) * this.sourceItems.length : 0
        if (this.items.length - this.sourceItems.length !== copyCount) {
            this.items.slice(this.sourceItems.length).forEach(copy => copy.remove())
            const copies: HTMLElement[] = []
            for (let index = 0; index < copyCount; index++) {
                const copy = this.sourceItems[index % this.sourceItems.length].cloneNode(true) as HTMLElement
                copy.querySelectorAll('[id]').forEach(element => element.removeAttribute('id'))
                copy.removeAttribute('id')
                copy.setAttribute('data-carousel-copy', '')
                copy.setAttribute('aria-hidden', 'true')
                copy.inert = true
                copies.push(copy)
            }
            this.track?.append(...copies)
            this.items = [...this.sourceItems, ...copies]
        }
        return looping
    }

    // Sets up the snaps of one cycle in the middle of a native range that reaches far in both directions.
    private applyLoopRange(cycle: number, snaps: readonly number[]): void {
        const middle = Math.max(1, Math.ceil(loopReach / cycle))
        this.loopCycle = cycle
        this.maxScroll = cycle * middle * 2
        this.snapPositions = snaps.map(position => position + (middle * cycle))
    }

    // Moves a looping carousel that has drifted toward either end of its range back by whole cycles, which renders identically.
    private recenterLoop(): void {
        if (!this.looping) {
            return
        }

        const scroll = this.getLogicalScroll()
        const drift = Math.floor(scroll / this.loopCycle) - this.getLoopMiddle()
        if (Math.abs(drift) * this.loopCycle >= loopReach / 2) {
            this.setLogicalScroll(scroll - (drift * this.loopCycle))
            this.renderItems()
        }
    }

    private finishSettlement(index: number): void {
        index = clamp(index, 0, Math.max(0, this.items.length - 1))
        const source = index % Math.max(1, this.sourceItems.length)
        if (this.looping && source !== index) {
            // A copy settled in place: shift by whole sets so its real item, identical to look at, takes the spot.
            this.setLogicalScroll(this.getLogicalScroll() - (this.snapPositions[index] - this.snapPositions[source]))
            this.renderItems()
            index = source
        }
        this.recenterLoop()
        this.activeIndex = index
        this.updateTabStops(this.activeIndex)
        if (this.activeIndex !== this.lastNotifiedIndex) {
            this.lastNotifiedIndex = this.activeIndex
            if (isDotNetReference(this.dotNetRef)) {
                Promise.resolve(this.dotNetRef.invokeMethodAsync('NotifyIndexChangedAsync', this.activeIndex)).catch(() => {
                    // Ignore late interop failures after a circuit or page disconnects.
                })
            }
        }
        this.resumeAutoPlay()
    }

    private getContainedGeometry(position: number): ItemGeometry {
        const layout = this.containedLayout
        if (!layout) {
            return { start: 0, size: 0 }
        }

        const lowerIndex = Math.floor(position)
        const progress = position - lowerIndex
        const lower = this.getIntegerGeometry(lowerIndex, layout)
        const upper = this.getIntegerGeometry(lowerIndex + 1, layout)
        return {
            start: lerp(lower.start, upper.start, progress),
            size: lerp(lower.size, upper.size, progress)
        }
    }

    private getIntegerGeometry(index: number, layout: ContainedLayout): ItemGeometry {
        const exact = layout.keylines.get(index)
        if (exact) {
            return exact
        }

        if (index < layout.minimumKeyline) {
            const distance = layout.minimumKeyline - index
            return { start: -anchorSize - ((distance - 1) * (anchorSize + gap)), size: anchorSize }
        }

        const distance = index - layout.maximumKeyline
        return { start: layout.containerSize + ((distance - 1) * (anchorSize + gap)), size: anchorSize }
    }

    private getLogicalScroll(): number {
        if (!this.viewport || !this.viewport.isConnected) {
            return this.lastLogicalScroll
        }
        let logical: number
        if (this.layout === 'full-screen') {
            logical = clamp(this.viewport.scrollTop, 0, this.maxScroll)
        }
        else {
            logical = clamp(this.isRtl ? this.maxScroll - this.viewport.scrollLeft : this.viewport.scrollLeft, 0, this.maxScroll)
        }
        this.lastLogicalScroll = logical
        return logical
    }

    private handleScrollEnd(): void {
        if (this.scrollEndTimer != null) {
            window.clearTimeout(this.scrollEndTimer)
            this.scrollEndTimer = null
        }
        if (this.dragState || this.animationFrame != null) {
            return
        }

        const scroll = this.getLogicalScroll()
        if (this.looping) {
            const nearest = this.findNearestSnap(scroll)
            if (this.snapEnabled && Math.abs(scroll - nearest.position) > 1) {
                this.animateToIndex(nearest.index, false, 0, nearest.position)
            }
            else {
                this.finishSettlement(nearest.index)
            }
            return
        }

        const nearest = this.findNearestIndex(scroll)
        if (this.snapEnabled && Math.abs(scroll - this.snapPositions[nearest]) > 1) {
            this.animateToIndex(nearest)
        }
        else {
            this.finishSettlement(nearest)
        }
    }

    private layoutCarousel(): void {
        if (!this.viewport || !this.track || this.items.length === 0) {
            return
        }

        const active = this.activeIndex
        const dragScroll = this.dragState ? this.lastLogicalScroll : null
        this.isRtl = getComputedStyle(this).direction === 'rtl'
        this.setAttribute('data-enhanced', 'true')
        if (this.layout === 'full-screen') {
            this.layoutFullScreen()
        }
        else if (this.layout === 'uncontained' || this.layout === 'uncontained-multi-aspect-ratio') {
            this.layoutUncontained()
        }
        else {
            this.layoutContained()
        }

        this.setLogicalScroll(dragScroll ?? this.snapPositions[clamp(active, 0, this.snapPositions.length - 1)] ?? 0)
        this.updateTabStops(active)
        this.renderItems()
    }

    private layoutContained(): void {
        if (!this.viewport || !this.track) {
            return
        }

        const width = this.viewport.clientWidth
        const height = Math.max(40, this.viewport.clientHeight - (verticalPadding * 2))
        this.containedLayout = this.createContainedLayout(width)
        const visibleKeylines = this.containedLayout.maximumKeyline - this.containedLayout.minimumKeyline + 1
        // Looping fills every keyline plus the item leaving at the start and the one entering at the end.
        this.looping = this.prepareLoop(this.getLoopSets(visibleKeylines + 2))
        if (this.looping) {
            const step = this.containedLayout.step
            this.applyLoopRange(this.items.length * step, this.items.map((_, index) => index * step))
        }
        else if (!this.reducedMotion && this.layout === 'multi-browse') {
            const baseShift = Math.max(0, this.items.length - visibleKeylines)
            const lastDefaultIndex = baseShift + this.containedLayout.focalCount - 1
            const trailingSizes = this.containedLayout.states[0].slice(this.containedLayout.focalCount).map(keyline => keyline.size).reverse()
            this.snapPositions = this.items.map((_, index) => {
                if (index <= lastDefaultIndex) {
                    return Math.max(0, index - this.containedLayout!.focalCount + 1) * this.containedLayout!.step
                }

                const endStep = Math.min(index - lastDefaultIndex, trailingSizes.length)
                return (baseShift * this.containedLayout!.step) + trailingSizes.slice(0, endStep).reduce((total, size) => total + size + gap, 0)
            })
        }
        else {
            const maximumState = this.reducedMotion ? Math.max(0, this.items.length - visibleKeylines) : Math.max(0, this.items.length - 1)
            this.snapPositions = this.items.map((_, index) => Math.min(index, maximumState) * this.containedLayout!.step)
        }
        if (!this.looping) {
            this.maxScroll = this.snapPositions.at(-1) ?? 0
        }
        this.track.style.inlineSize = `${this.maxScroll + width}px`
        this.track.style.blockSize = '100%'
        this.track.style.minBlockSize = '0'
        this.itemPositions = []
        this.itemSizes = []
        for (const item of this.items) {
            item.style.inlineSize = `${this.containedLayout.largestSize}px`
            item.style.blockSize = `${height}px`
            item.style.setProperty('--nt-carousel-item-width', `${this.containedLayout.largestSize}px`)
            item.style.setProperty('--nt-carousel-media-width', `${this.containedLayout.largestSize + (parallaxDistance * 2)}px`)
        }
    }

    private layoutFullScreen(): void {
        if (!this.viewport || !this.track) {
            return
        }

        this.containedLayout = null
        const width = this.viewport.clientWidth
        const height = this.viewport.clientHeight
        this.looping = this.prepareLoop(this.getLoopSets(3))
        this.itemPositions = this.items.map((_, index) => index * (height + 16))
        this.itemSizes = this.items.map(() => height)
        if (this.looping) {
            this.applyLoopRange(this.items.length * (height + 16), this.itemPositions)
            this.itemPositions = [...this.snapPositions]
        }
        else {
            this.snapPositions = [...this.itemPositions]
            this.maxScroll = this.snapPositions.at(-1) ?? 0
        }
        this.track.style.inlineSize = `${width}px`
        this.track.style.blockSize = `${this.maxScroll + height}px`
        this.track.style.minBlockSize = '0'
        for (let index = 0; index < this.items.length; index++) {
            const item = this.items[index]
            item.style.inlineSize = `${width}px`
            item.style.blockSize = `${height}px`
            item.style.transform = `translate3d(0, ${this.itemPositions[index]}px, 0)`
            item.style.removeProperty('--nt-carousel-item-width')
            item.style.removeProperty('--nt-carousel-mask-offset')
            item.style.removeProperty('--nt-carousel-mask-width')
            item.style.removeProperty('--nt-carousel-media-width')
            item.style.setProperty('--nt-carousel-parallax-x', '0px')
        }
    }

    private layoutUncontained(): void {
        if (!this.viewport || !this.track) {
            return
        }

        this.containedLayout = null
        const width = this.viewport.clientWidth
        const height = Math.max(40, this.viewport.clientHeight - (verticalPadding * 2))
        const sizes = this.sourceItems.map(item => {
            const ratio = this.layout === 'uncontained-multi-aspect-ratio'
                ? clamp(parsePositiveNumber(item.dataset.aspectRatio ?? null) ?? 1, 9 / 16, 16 / 9)
                : null
            return ratio == null
                ? Math.max(120, Math.min(this.maxLargeItemWidth ?? 320, Math.min(width * 0.72, height * 1.25)))
                : height * ratio
        })
        // A loop needs one cycle to be wider than the viewport plus its widest item, so no item shows twice.
        const setWidth = sizes.reduce((total, size) => total + size + gap, 0)
        this.looping = this.prepareLoop(Math.max(this.getLoopSets(3), Math.ceil((width + Math.max(...sizes) + gap) / setWidth)))
        let start = horizontalPadding
        this.itemPositions = []
        this.itemSizes = []
        for (let index = 0; index < this.items.length; index++) {
            const size = sizes[index % sizes.length]
            this.itemPositions.push(start)
            this.itemSizes.push(size)
            start += size + gap
        }

        const cycle = start - horizontalPadding
        let trackWidth: number
        if (this.looping) {
            this.applyLoopRange(cycle, this.itemPositions.map(position => position - horizontalPadding))
            // Inset by the gap rather than the padding, so the previous item ends at the edge instead of showing a sliver.
            this.itemPositions = this.snapPositions.map(position => position + gap)
            trackWidth = this.maxScroll + width
        }
        else {
            trackWidth = Math.max(width, start - gap + horizontalPadding)
            this.maxScroll = Math.max(0, trackWidth - width)
            this.snapPositions = this.itemPositions.map(position => clamp(position - horizontalPadding, 0, this.maxScroll))
        }
        this.trackSize = trackWidth
        this.track.style.inlineSize = `${trackWidth}px`
        this.track.style.blockSize = '100%'
        this.track.style.minBlockSize = '0'
        for (let index = 0; index < this.items.length; index++) {
            const item = this.items[index]
            const size = this.itemSizes[index]
            const physicalStart = this.isRtl ? trackWidth - this.itemPositions[index] - size : this.itemPositions[index]
            item.style.visibility = 'visible'
            item.removeAttribute('aria-hidden')
            item.style.inlineSize = `${size}px`
            item.style.blockSize = `${height}px`
            item.style.transform = `translate3d(${physicalStart}px, 0, 0)`
            item.style.removeProperty('--nt-carousel-item-width')
            item.style.removeProperty('--nt-carousel-mask-offset')
            item.style.removeProperty('--nt-carousel-mask-width')
            item.style.setProperty('--nt-carousel-media-width', `${size + (parallaxDistance * 2)}px`)
            item.style.setProperty('--nt-carousel-parallax-y', '0px')
        }
    }

    private readLayout(): LayoutName {
        const value = this.dataset.layout
        switch (value) {
            case 'uncontained':
            case 'uncontained-multi-aspect-ratio':
            case 'hero':
            case 'center-aligned-hero':
            case 'full-screen':
                return value
            default:
                return 'multi-browse'
        }
    }

    private getInteractionTransferKey(): string | null {
        if (this.id) {
            return `id:${this.id}`
        }

        const label = this.getAttribute('aria-label')
        return label ? `label:${this.dataset.layout ?? 'multi-browse'}:${label}` : null
    }

    private observeMutations(): void {
        if (this.mutationObserver) {
            return
        }

        this.mutationObserver = new MutationObserver(() => this.update())
        this.mutationObserver.observe(this, { childList: true })
    }

    private preserveInteractionForReplacement(): void {
        if (!this.initialized) {
            return
        }

        const key = this.getInteractionTransferKey()
        const state = this.captureInteractionState()
        if (!key || !state) {
            return
        }

        transferredInteractions.set(key, state)
        window.setTimeout(() => {
            if (transferredInteractions.get(key) === state) {
                transferredInteractions.delete(key)
            }
        }, interactionTransferLifetime)
    }

    private restoreTransferredInteraction(): void {
        const key = this.getInteractionTransferKey()
        const state = key ? transferredInteractions.get(key) : null
        if (!key || !state) {
            return
        }
        if (state.expiresAt < performance.now() || (this.sourceItems.length > 0 && state.itemCount !== this.sourceItems.length)) {
            transferredInteractions.delete(key)
            return
        }
        if (this.items.length === 0 || !this.viewport) {
            return
        }

        transferredInteractions.delete(key)
        this.applyTransferredInteraction(state)
    }

    private captureInteractionState(): TransferredInteractionState | null {
        const preserveAutoPlayPause = this.autoPlayIntervalMs != null && this.autoPlayUserPaused
        if (this.dragState == null && !preserveAutoPlayPause) {
            return null
        }

        return {
            activeIndex: this.activeIndex,
            autoPlayUserPaused: preserveAutoPlayPause,
            dragState: this.dragState ? { ...this.dragState } : null,
            expiresAt: performance.now() + interactionTransferLifetime,
            itemCount: this.sourceItems.length,
            logicalScroll: this.lastLogicalScroll
        }
    }

    private applyTransferredInteraction(state: TransferredInteractionState): void {
        if (!this.viewport) {
            return
        }

        this.activeIndex = clamp(state.activeIndex, 0, this.items.length - 1)
        this.lastNotifiedIndex = this.activeIndex
        this.autoPlayUserPaused = state.autoPlayUserPaused
        this.updateAutoPlayControlText()
        this.setLogicalScroll(state.logicalScroll)
        this.dragState = state.dragState
        this.updateTabStops(this.activeIndex)
        this.clearAutoPlayTimer()
        if (!this.dragState) {
            this.viewport.classList.remove('nt-carousel-dragging')
            this.renderItems()
            return
        }

        if (this.dragState.moved) {
            this.startDragging()
        }
        this.renderItems()
    }

    private renderContainedItems(): void {
        if (!this.viewport || !this.containedLayout) {
            return
        }

        const width = this.viewport.clientWidth
        const scroll = this.getLogicalScroll()
        const physicalScroll = this.isRtl ? this.maxScroll - scroll : scroll
        if (this.looping) {
            this.renderLoopedContainedItems(scroll, physicalScroll, width)
            return
        }
        let lowerState = this.reducedMotion ? this.findNearestIndex(scroll) : 0
        if (!this.reducedMotion) {
            for (let index = 1; index < this.snapPositions.length && this.snapPositions[index] <= scroll; index++) {
                lowerState = index
            }
        }
        let upperState = lowerState
        if (!this.reducedMotion) {
            while (upperState + 1 < this.snapPositions.length && this.snapPositions[upperState + 1] <= this.snapPositions[lowerState]) {
                upperState++
            }
            upperState = Math.min(upperState + 1, this.items.length - 1)
        }
        const stateDistance = this.snapPositions[upperState] - this.snapPositions[lowerState]
        const stateProgress = !this.reducedMotion && stateDistance > 0 ? clamp((scroll - this.snapPositions[lowerState]) / stateDistance, 0, 1) : 0
        for (let index = 0; index < this.items.length; index++) {
            const item = this.items[index]
            const lower = this.getContainedGeometryForState(index, lowerState, width)
            const upper = this.getContainedGeometryForState(index, upperState, width)
            const geometry = this.interpolateContainedGeometry(lower, upper, stateProgress)
            this.placeContainedItem(item, geometry, physicalScroll, width)
        }
    }

    // In a loop every state looks like the first: each item takes the keyline slot of its distance from the leading item, wrapped
    // around the cycle, and moves one slot toward the start as the carousel advances.
    private renderLoopedContainedItems(scroll: number, physicalScroll: number, width: number): void {
        const layout = this.containedLayout!
        const count = this.items.length
        const statePosition = scroll / layout.step
        const lowerState = this.reducedMotion ? Math.round(statePosition) : Math.floor(statePosition)
        const progress = statePosition - lowerState
        const firstSlot = layout.minimumKeyline - 1
        const slotGeometry = (slot: number): ItemGeometry => !this.reducedMotion && this.layout === 'multi-browse'
            ? this.getStateGeometry(slot, layout.states[0], layout.containerSize, layout.smallSize)
            : this.getIntegerGeometry(slot, layout)
        for (let index = 0; index < count; index++) {
            const slot = wrapIndex(index - lowerState - firstSlot, count) + firstSlot
            const geometry = this.reducedMotion
                ? slotGeometry(slot)
                : this.interpolateContainedGeometry(slotGeometry(slot), slotGeometry(slot - 1), progress)
            this.placeContainedItem(this.items[index], geometry, physicalScroll, width)
        }
    }

    private placeContainedItem(item: HTMLElement, geometry: ItemGeometry, physicalScroll: number, width: number): void {
        const layout = this.containedLayout!
        const physicalStart = this.isRtl ? width - geometry.start - geometry.size : geometry.start
        const maskOffset = (layout.largestSize - geometry.size) / 2
        const physicalHostStart = this.isRtl ? physicalStart - maskOffset : geometry.start - maskOffset
        const visible = geometry.start + geometry.size > 0 && geometry.start < width
        item.style.visibility = visible ? 'visible' : 'hidden'
        if (visible) {
            item.removeAttribute('aria-hidden')
        }
        else {
            item.setAttribute('aria-hidden', 'true')
        }
        item.style.transform = visible ? `translate3d(${physicalScroll + physicalHostStart}px, 0, 0)` : 'translate3d(0, 0, 0)'
        item.style.setProperty('--nt-carousel-mask-offset', `${maskOffset}px`)
        item.style.setProperty('--nt-carousel-mask-width', `${geometry.size}px`)
        this.updateParallax(item, physicalStart, geometry.size, width)
    }

    // The copy of a looping item's position nearest the given viewport center.
    private getLoopedPosition(position: number, size: number, center: number): number {
        return position + (Math.round((center - position - (size / 2)) / this.loopCycle) * this.loopCycle)
    }

    private getContainedGeometryForState(itemIndex: number, state: number, width: number): ItemGeometry {
        const layout = this.containedLayout
        if (!layout) {
            return { start: 0, size: 0 }
        }

        const relativeIndex = itemIndex - state
        if (!this.reducedMotion && this.layout === 'multi-browse') {
            return this.getMultiBrowseGeometry(itemIndex, state, layout)
        }

        if (!this.reducedMotion && this.layout === 'center-aligned-hero' && state === 0) {
            const largeStart = horizontalPadding
            if (relativeIndex === 0) {
                return { start: largeStart, size: layout.largestSize }
            }

            return this.keepWithinPadding({
                start: largeStart + layout.largestSize + gap + ((relativeIndex - 1) * (layout.smallSize + gap)),
                size: layout.smallSize
            }, layout)
        }

        if (!this.reducedMotion && (this.layout === 'hero' || this.layout === 'center-aligned-hero') && state === this.items.length - 1) {
            const largeStart = width - horizontalPadding - layout.largestSize
            if (relativeIndex === 0) {
                return { start: largeStart, size: layout.largestSize }
            }

            return this.keepWithinPadding({
                start: largeStart + (relativeIndex * (layout.smallSize + gap)),
                size: layout.smallSize
            }, layout)
        }

        return this.getContainedGeometry(relativeIndex)
    }

    // The hero end states line up small previews beside the large item. Any preview that would cross the side padding goes to the
    // offscreen anchor instead, so no sliver of a further item shows at the edge.
    private keepWithinPadding(geometry: ItemGeometry, layout: ContainedLayout): ItemGeometry {
        if (geometry.start < horizontalPadding - 0.5) {
            return { start: -anchorSize, size: anchorSize }
        }
        if (geometry.start + geometry.size > layout.containerSize - horizontalPadding + 0.5) {
            return { start: layout.containerSize, size: anchorSize }
        }
        return geometry
    }

    private interpolateContainedGeometry(lower: ItemGeometry, upper: ItemGeometry, progress: number): ItemGeometry {
        const start = lerp(lower.start, upper.start, progress)
        if (this.layout === 'multi-browse' && start < 0 && lower.start > 0 && upper.start + upper.size <= 0 && lower.size > upper.size) {
            const end = lerp(lower.start + lower.size, upper.start + upper.size, progress)
            const size = Math.max(upper.size, end)
            return {
                start: end - size,
                size
            }
        }

        return {
            start,
            size: lerp(lower.size, upper.size, progress)
        }
    }

    private getMultiBrowseGeometry(itemIndex: number, state: number, layout: ContainedLayout): ItemGeometry {
        const visibleCount = layout.states[0].length
        const baseShift = Math.max(0, this.items.length - visibleCount)
        const lastDefaultIndex = baseShift + layout.focalCount - 1
        if (state <= lastDefaultIndex) {
            const shift = clamp(state - layout.focalCount + 1, 0, baseShift)
            return this.getStateGeometry(itemIndex - shift, layout.states[0], layout.containerSize, layout.smallSize)
        }

        const endStep = Math.min(state - lastDefaultIndex, layout.states.length - 1)
        return this.getStateGeometry(itemIndex - baseShift, layout.states[endStep], layout.containerSize, layout.smallSize)
    }

    private getStateGeometry(slot: number, state: readonly ItemGeometry[], containerSize: number, minimumSize: number): ItemGeometry {
        if (slot < 0) {
            return { start: -minimumSize - ((Math.abs(slot) - 1) * (minimumSize + gap)), size: minimumSize }
        }
        if (slot >= state.length) {
            return { start: containerSize + ((slot - state.length) * (minimumSize + gap)), size: minimumSize }
        }
        return state[slot]
    }

    private renderFullScreenItems(): void {
        if (!this.viewport) {
            return
        }

        const height = this.viewport.clientHeight
        const scroll = this.getLogicalScroll()
        for (let index = 0; index < this.items.length; index++) {
            const item = this.items[index]
            let start = this.itemPositions[index]
            if (this.looping) {
                start = this.getLoopedPosition(start, height, scroll + (height / 2))
                item.style.transform = `translate3d(0, ${start}px, 0)`
            }
            const screenStart = start - scroll
            const visible = screenStart + height > -64 && screenStart < height + 64
            item.style.visibility = visible ? 'visible' : 'hidden'
            if (visible) {
                item.removeAttribute('aria-hidden')
            }
            else {
                item.setAttribute('aria-hidden', 'true')
            }
            const normalized = clamp(((screenStart + (height / 2)) / height - 0.5) * 2, -1, 1)
            item.style.setProperty('--nt-carousel-parallax-y', this.reducedMotion ? '0px' : `${-normalized * parallaxDistance}px`)
        }
    }

    private renderItems(): void {
        if (this.layout === 'full-screen') {
            this.renderFullScreenItems()
        }
        else if (this.containedLayout) {
            this.renderContainedItems()
        }
        else {
            this.renderUncontainedItems()
        }
    }

    private renderUncontainedItems(): void {
        if (!this.viewport || !this.track) {
            return
        }

        const width = this.viewport.clientWidth
        const scroll = this.getLogicalScroll()
        for (let index = 0; index < this.items.length; index++) {
            const item = this.items[index]
            const size = this.itemSizes[index]
            let logicalStart = this.itemPositions[index]
            if (this.looping) {
                logicalStart = this.getLoopedPosition(logicalStart, size, scroll + (width / 2))
                const physicalStart = this.isRtl ? this.trackSize - logicalStart - size : logicalStart
                item.style.transform = `translate3d(${physicalStart}px, 0, 0)`
            }
            const screenStart = logicalStart - scroll
            const physicalScreenStart = this.isRtl ? width - screenStart - size : screenStart
            const normalized = clamp(((physicalScreenStart + (size / 2)) / width - 0.5) * 2, -1, 1)
            item.style.setProperty('--nt-carousel-parallax-x', this.reducedMotion ? '0px' : `${-normalized * parallaxDistance}px`)
        }
    }

    private scheduleAutoPlay(delay?: number): void {
        this.clearAutoPlayTimer()
        if (this.autoPlayIntervalMs == null || this.autoPlayUserPaused || this.hovering || this.holdPointerId != null || this.dragState || document.hidden || this.sourceItems.length < 2) {
            return
        }

        const wait = clamp(delay ?? this.autoPlayIntervalMs, 0, this.autoPlayIntervalMs)
        this.autoPlayDueAt = performance.now() + wait
        this.indicators?.setAttribute('data-autoplay-running', '')
        this.autoPlayTimer = window.setTimeout(() => {
            this.clearAutoPlayTimer()
            if (this.looping) {
                const next = wrapIndex(this.activeIndex + 1, this.items.length)
                this.animateToIndex(next, false, 0, this.getLoopSnap(next, this.getLogicalScroll(), 1))
                return
            }

            const currentPosition = this.snapPositions[this.activeIndex] ?? this.getLogicalScroll()
            let nextIndex = this.activeIndex + 1
            while (nextIndex < this.snapPositions.length && this.snapPositions[nextIndex] <= currentPosition + 0.5) {
                nextIndex++
            }

            if (nextIndex >= this.snapPositions.length) {
                this.animateToIndex(0)
                return
            }

            this.animateToIndex(nextIndex)
        }, wait)
        this.restartIndicatorProgress()
    }

    private scheduleRender(): void {
        if (this.scrollFrame != null) {
            return
        }
        this.scrollFrame = requestAnimationFrame(() => {
            this.scrollFrame = null
            this.renderItems()
        })
    }

    private setAutoPlayPaused(paused: boolean): void {
        if (this.autoPlayUserPaused === paused) {
            if (!paused) {
                this.scheduleAutoPlay()
            }
            return
        }

        this.autoPlayUserPaused = paused
        this.updateAutoPlayControlText()
        if (paused) {
            this.clearAutoPlayTimer()
        }
        else {
            this.scheduleAutoPlay()
        }

    }

    private setLogicalScroll(value: number): void {
        if (!this.viewport) {
            return
        }

        const logical = clamp(value, 0, this.maxScroll)
        this.lastLogicalScroll = logical
        if (this.layout === 'full-screen') {
            this.viewport.scrollTop = logical
        }
        else {
            this.viewport.scrollLeft = this.isRtl ? this.maxScroll - logical : logical
        }
    }

    private updateAutoPlayControl(): void {
        const control = this.querySelector<HTMLButtonElement>(':scope > [data-autoplay-control]')
        this.autoPlayControl = control
        if (this.reducedMotion && !this.autoPlayUserPaused) {
            this.autoPlayUserPaused = true
        }
        this.updateAutoPlayControlText()
    }

    private updateAutoPlayControlText(): void {
        if (!this.autoPlayControl) {
            return
        }
        const text = this.autoPlayUserPaused ? 'Start rotation' : 'Pause rotation'
        this.autoPlayControl.textContent = text
        this.autoPlayControl.setAttribute('aria-label', text)
    }

    private updateTabStops(activeIndex: number): void {
        const active = activeIndex % Math.max(1, this.sourceItems.length)
        for (let index = 0; index < this.items.length; index++) {
            this.items[index].tabIndex = index === active ? 0 : -1
        }
        this.updateIndicators(active)
    }

    private getIndicatorButton(target: EventTarget | null): HTMLButtonElement | null {
        const button = (target as Element | null)?.closest?.<HTMLButtonElement>('[data-carousel-indicator]') ?? null
        return button && button.parentElement === this.indicators ? button : null
    }

    private getIndicatorIndex(target: EventTarget | null): number | null {
        const button = this.getIndicatorButton(target)
        return button ? Number(button.dataset.index) : null
    }

    // Time already spent on the current item: from the running interval, or from a hold on this item.
    private getAutoPlayElapsed(): number {
        const interval = this.autoPlayIntervalMs ?? 0
        if (this.autoPlayTimer != null) {
            return clamp(interval - (this.autoPlayDueAt - performance.now()), 0, interval)
        }
        return this.heldIndex === this.activeIndex && this.heldRemaining != null ? interval - this.heldRemaining : 0
    }

    // Restarts the current dot's progress fill at the time already spent; the fill's CSS animation runs while rotation does.
    private restartIndicatorProgress(): void {
        const elapsed = this.getAutoPlayElapsed()
        const fill = this.indicators?.querySelector<HTMLElement>(':scope > [data-active] > .nt-carousel-indicator-dot > .nt-carousel-indicator-progress')
        if (!fill) {
            return
        }

        fill.style.animation = 'none'
        void fill.offsetWidth
        fill.style.removeProperty('animation')
        fill.style.animationDelay = `${-elapsed}ms`
    }

    private setIndicators(indicators: HTMLElement | null): void {
        if (indicators === this.indicators) {
            return
        }

        this.indicators?.removeEventListener('click', this.onIndicatorClick)
        this.indicators?.removeEventListener('pointerdown', this.onIndicatorPointerDown)
        this.indicators?.removeEventListener('pointerup', this.onIndicatorPointerUp)
        this.indicators?.removeEventListener('pointercancel', this.onIndicatorPointerUp)
        this.indicators?.removeEventListener('lostpointercapture', this.onIndicatorPointerUp)
        this.indicators = indicators
        this.indicatorActive = -1
        this.holdPointerId = null
        indicators?.addEventListener('click', this.onIndicatorClick)
        indicators?.addEventListener('pointerdown', this.onIndicatorPointerDown)
        indicators?.addEventListener('pointerup', this.onIndicatorPointerUp)
        indicators?.addEventListener('pointercancel', this.onIndicatorPointerUp)
        indicators?.addEventListener('lostpointercapture', this.onIndicatorPointerUp)
        this.updateIndicators(this.activeIndex)
    }

    private updateIndicators(activeIndex: number): void {
        const indicators = this.indicators
        if (!indicators) {
            return
        }

        const count = this.sourceItems.length
        if (indicators.children.length !== count) {
            indicators.replaceChildren(...this.sourceItems.map((_, index) => {
                const button = document.createElement('button')
                button.type = 'button'
                button.tabIndex = -1
                button.className = 'nt-carousel-indicator'
                button.dataset.carouselIndicator = ''
                button.dataset.index = String(index)
                button.setAttribute('aria-label', `Show item ${index + 1} of ${count}`)
                button.innerHTML = '<span class="nt-carousel-indicator-dot"><span class="nt-carousel-indicator-progress"></span></span>'
                return button
            }))
            this.indicatorActive = -1
        }

        if (this.autoPlayIntervalMs == null) {
            indicators.removeAttribute('data-autoplay')
        }
        else {
            indicators.setAttribute('data-autoplay', '')
            indicators.style.setProperty('--nt-carousel-autoplay-duration', `${this.autoPlayIntervalMs}ms`)
        }

        indicators.toggleAttribute('data-autoplay-running', this.autoPlayTimer != null)
        if (activeIndex === this.indicatorActive) {
            return
        }

        this.indicatorActive = activeIndex
        for (const button of Array.from(indicators.children)) {
            const active = Number((button as HTMLElement).dataset.index) === activeIndex
            button.toggleAttribute('data-active', active)
            if (active) {
                button.setAttribute('aria-current', 'true')
            }
            else {
                button.removeAttribute('aria-current')
                button.removeAttribute('data-held')
            }
        }
        this.restartIndicatorProgress()
    }

    private updateItemLabels(): void {
        const count = this.sourceItems.length
        for (let index = 0; index < count; index++) {
            const item = this.items[index]
            const baseLabel = item.dataset.carouselAriaLabel ?? item.getAttribute('aria-label') ?? 'Item'
            item.setAttribute('aria-label', `${baseLabel}, ${index + 1} of ${count}`)
        }
    }

    private updateParallax(item: HTMLElement, physicalStart: number, size: number, width: number): void {
        const normalized = clamp(((physicalStart + (size / 2)) / width - 0.5) * 2, -1, 1)
        item.style.setProperty('--nt-carousel-parallax-x', this.reducedMotion ? '0px' : `${-normalized * parallaxDistance}px`)
        item.style.setProperty('--nt-carousel-parallax-y', '0px')
    }
}

// Interop passes the carousel itself. In static rendering the page-script loader passes its own <nt-page-script>, which the
// component renders right after the carousel; enhanced navigation reaches the carousel only this way, after it patches the DOM.
function getCarousel(element: Maybe<HTMLElement>): NTCarouselElement | null {
    if (isCarouselElement(element)) {
        return element
    }
    const previous = element?.previousElementSibling
    return isCarouselElement(previous) ? previous : null
}

export function onLoad(element: Maybe<HTMLElement>, dotNetRef: Maybe<DotNetCarouselRef>): void {
    if (!customElements.get('nt-carousel')) {
        customElements.define('nt-carousel', NTCarouselElement)
    }
    getCarousel(element)?.update(dotNetRef)
}

export function onUpdate(element: Maybe<HTMLElement>, dotNetRef: Maybe<DotNetCarouselRef>): void {
    getCarousel(element)?.update(dotNetRef)
}

export function onDispose(element: Maybe<HTMLElement>): void {
    getCarousel(element)?.removeElementListeners()
}
