const initializations = new WeakMap();

/**
 * Loads the native diagram script once when the first interactive canvas needs it.
 * Concurrent mounts share the load, and a failed load can be retried.
 * @returns {Promise<void>} Completion of native diagram script initialization.
 */
export function ensureDiagramScript() {
    if (globalThis.ZBlazorDiagrams) {
        return Promise.resolve();
    }

    const owner = document;
    const pending = initializations.get(owner);

    if (pending) {
        return pending;
    }

    const initialization = new Promise((resolve, reject) => {
        const script = owner.createElement("script");
        script.src = new URL("_content/Z.Blazor.Diagrams/script.min.js", owner.baseURI).href;
        script.onload = () => resolve();
        script.onerror = () => {
            script.remove();
            reject(new Error("The diagram script could not be loaded."));
        };
        owner.head.append(script);
    }).catch(error => {
        initializations.delete(owner);
        throw error;
    });

    initializations.set(owner, initialization);
    return initialization;
}

const stylesheets = new WeakMap();

/**
 * Loads shared diagram CSS only when an interactive canvas needs it.
 * Loaded assets remain document-owned so closing one tab cannot invalidate another.
 * @returns {Promise<void>} Completion of the native diagram stylesheet load.
 */
export function ensureDiagramStyles() {
    const owner = document;
    const pending = stylesheets.get(owner);

    if (pending) {
        return pending;
    }

    const initialization = new Promise((resolve, reject) => {
        const link = owner.createElement("link");
        link.rel = "stylesheet";
        link.href = new URL("_content/Z.Blazor.Diagrams/style.min.css", owner.baseURI).href;
        link.onload = () => resolve();
        link.onerror = () => {
            link.remove();
            reject(new Error("The diagram stylesheet could not be loaded."));
        };
        owner.head.append(link);
    }).catch(error => {
        stylesheets.delete(owner);
        throw error;
    });

    stylesheets.set(owner, initialization);
    return initialization;
}

/**
 * Ensures both native assets are available before canvas initialization.
 * @returns {Promise<void>} Completion of shared script and stylesheet initialization.
 */
export async function ensureDiagramAssets() {
    await Promise.all([ensureDiagramScript(), ensureDiagramStyles()]);
}

/**
 * Attaches native pointer capture and selective resize-arrow default filtering to one canvas.
 * @param {HTMLElement|null} canvas The native canvas if it still exists.
 * @returns {object|null} The disposable listener handle, or null if the canvas has left the document.
 */
export function attachDiagramPointerCapture(canvas) {
    if (!canvas?.isConnected) {
        return null;
    }

    const view = canvas.ownerDocument.defaultView;
    const listeners = new view.AbortController();
    const options = { capture: true, signal: listeners.signal };
    const feedback = attachPlacementFeedback(canvas, listeners.signal);
    let capture;
    let focusVersion = 0;
    let focusMeasurement;

    canvas.addEventListener('keydown', event => {
        if (event.target.closest('.diagram-canvas') === canvas && event.target.closest('[data-diagram-resize]')
            && !event.altKey && !event.ctrlKey && !event.metaKey
            && ['ArrowLeft', 'ArrowRight', 'ArrowUp', 'ArrowDown'].includes(event.key)) {
            event.preventDefault();
        }
    }, options);

    const release = () => {
        const captured = capture;
        capture = undefined;
        if (captured?.target.hasPointerCapture(captured.id)) {
            captured.target.releasePointerCapture(captured.id);
        }
    };

    canvas.addEventListener('pointerdown', event => {
        if (event.target.closest('.diagram-canvas') !== canvas || !event.isPrimary || (event.button !== 0 && event.button !== 1)) {
            return;
        }

        if (event.button === 1) {
            event.preventDefault();
            canvas.focus({ preventScroll: true });
        }

        release();
        event.target.setPointerCapture(event.pointerId);
        capture = { target: event.target, id: event.pointerId };
    }, options);

    canvas.addEventListener('lostpointercapture', event => {
        if (capture?.target === event.target && capture.id === event.pointerId) {
            capture = undefined;
        }
    }, options);

    const hasFocus = () => canvas.ownerDocument.activeElement?.closest('.diagram-canvas') === canvas;
    const sameRect = (first, second) => ['left', 'top', 'width', 'height'].every(key => first[key] === second[key]);

    view.addEventListener('blur', () => {
        release();
        feedback.clear();
        if (hasFocus()) {
            canvas.ownerDocument.activeElement.blur();
        }
    }, { signal: listeners.signal });

    return {
        hasFocus,
        release,
        highlightPlacement: feedback.highlight,
        /**
         * Measures actual focus within this native canvas without changing focus, selection or viewport.
         * @returns {object|null} One client-pixel measurement, or null outside this mount.
         */
        measureFocus() {
            const target = canvas.ownerDocument.activeElement;
            focusMeasurement = undefined;
            if (listeners.signal.aborted || !canvas.isConnected || target === canvas || target?.closest('.diagram-canvas') !== canvas) {
                return null;
            }
            const bounds = target.getBoundingClientRect();
            const surface = canvas.getBoundingClientRect();
            const layout = view.getComputedStyle(canvas);
            const layoutWidth = Number.parseFloat(layout.width);
            const layoutHeight = Number.parseFloat(layout.height);
            const version = ++focusVersion;
            focusMeasurement = { version, target, bounds, surface, layoutWidth, layoutHeight };
            return {
                version,
                targetLeft: bounds.left, targetTop: bounds.top, targetWidth: bounds.width, targetHeight: bounds.height,
                canvasLeft: surface.left, canvasTop: surface.top, canvasWidth: surface.width, canvasHeight: surface.height,
                canvasLayoutWidth: layoutWidth, canvasLayoutHeight: layoutHeight
            };
        },
        /**
         * Rejects stale focus identity, geometry, nested ownership and disposed measurements.
         * @param {number} version The exact measurement being completed by C#.
         * @returns {boolean} Whether that measurement remains current.
         */
        isFocusCurrent(version) {
            const current = focusMeasurement;
            return !listeners.signal.aborted && current?.version === version && canvas.isConnected && current.target.isConnected
                && current.target === canvas.ownerDocument.activeElement && current.target.closest('.diagram-canvas') === canvas
                && sameRect(current.bounds, current.target.getBoundingClientRect()) && sameRect(current.surface, canvas.getBoundingClientRect())
                && current.layoutWidth === Number.parseFloat(view.getComputedStyle(canvas).width)
                && current.layoutHeight === Number.parseFloat(view.getComputedStyle(canvas).height);
        },
        dispose() {
            listeners.abort();
            focusMeasurement = undefined;
            feedback.dispose();
            release();
        }
    };
}

/**
 * Positions C#-rendered feedback using browser coordinates without transporting drag payloads.
 * @param {HTMLElement} canvas The current native mount inside its clipping surface.
 * @param {AbortSignal} signal The existing mount-owned listener lifetime.
 * @returns {object} Preview cleanup and accepted-occurrence animation operations.
 */
function attachPlacementFeedback(canvas, signal) {
    const view = canvas.ownerDocument.defaultView;
    const surface = canvas.parentElement;
    const highlights = new Map();
    let point;
    let frame;
    let pendingHighlight;
    const preview = () => surface.querySelector(':scope > .diagram-drop-preview, :scope > .diagram-drop-hint');

    const render = () => {
        frame = undefined;
        const element = preview();
        if (signal.aborted || !point || !element) {
            return;
        }

        const bounds = surface.getBoundingClientRect();
        surface.style.setProperty('--diagram-drop-x', `${point.x - bounds.left - surface.clientLeft}px`);
        surface.style.setProperty('--diagram-drop-y', `${point.y - bounds.top - surface.clientTop}px`);
        element.dataset.visible = 'true';
    };

    const queue = () => {
        if (!signal.aborted && point && frame === undefined) {
            frame = view.requestAnimationFrame(render);
        }
    };

    const clear = () => {
        point = undefined;
        if (frame !== undefined) {
            view.cancelAnimationFrame(frame);
            frame = undefined;
        }
        preview()?.removeAttribute('data-visible');
        surface.style.removeProperty('--diagram-drop-x');
        surface.style.removeProperty('--diagram-drop-y');
    };

    const highlight = () => {
        if (signal.aborted || !pendingHighlight) {
            return;
        }

        const element = canvas.querySelector(`[data-occurrence-id="${pendingHighlight}"]`);
        if (element?.closest('.diagram-canvas') !== canvas) {
            return;
        }

        pendingHighlight = undefined;
        if (highlights.has(element) || view.matchMedia?.('(prefers-reduced-motion: reduce)').matches) {
            return;
        }

        element.classList.add('diagram-occurrence--placed');
        const finish = event => {
            if (!event || event.target === element) {
                element.classList.remove('diagram-occurrence--placed');
                highlights.delete(element);
                element.removeEventListener('animationend', finish);
                element.removeEventListener('animationcancel', finish);
            }
        };
        highlights.set(element, finish);
        element.addEventListener('animationend', finish, { signal });
        element.addEventListener('animationcancel', finish, { signal });
    };

    const observer = new view.MutationObserver(() => {
        queue();
        highlight();
        for (const [element, finish] of highlights) {
            if (!canvas.contains(element)) {
                finish();
            }
        }
    });
    observer.observe(surface, { childList: true, subtree: true });

    canvas.addEventListener('dragover', event => {
        if (event.target.closest('.diagram-canvas') !== canvas) {
            clear();
            return;
        }
        point = { x: event.clientX, y: event.clientY };
        queue();
    }, { capture: true, signal });
    canvas.addEventListener('dragleave', event => {
        if (!canvas.contains(event.relatedTarget)) {
            clear();
        }
    }, { signal });
    canvas.addEventListener('drop', clear, { capture: true, signal });
    canvas.ownerDocument.addEventListener('dragend', clear, { capture: true, signal });
    canvas.ownerDocument.addEventListener('keydown', event => {
        if (event.key === 'Escape') {
            clear();
        }
    }, { capture: true, signal });
    view.addEventListener('resize', queue, { signal });
    view.addEventListener('scroll', queue, { capture: true, signal });

    return {
        clear,
        /**
         * Queues feedback for the exact graphical occurrence accepted by C#.
         * @param {string} occurrenceId The view-local Guid supplied after successful placement.
         * @returns {void}
         */
        highlight(occurrenceId) {
            if (!signal.aborted) {
                pendingHighlight = occurrenceId;
                highlight();
            }
        },
        dispose() {
            clear();
            observer.disconnect();
            pendingHighlight = undefined;
            for (const finish of highlights.values()) {
                finish();
            }
            highlights.clear();
        }
    };
}
