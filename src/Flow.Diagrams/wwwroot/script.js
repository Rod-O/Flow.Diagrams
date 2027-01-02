var flowDiagramsInternalObject = {
    canvases: {},
    tracked: {},
    getBoundingClientRect: el => {
        return el.getBoundingClientRect();
    },
    mo: new MutationObserver(() => {
        for (id in flowDiagramsInternalObject.canvases) {
            const canvas = flowDiagramsInternalObject.canvases[id];
            const lastBounds = canvas.lastBounds;
            const bounds = canvas.elem.getBoundingClientRect();
            if (lastBounds.left !== bounds.left || lastBounds.top !== bounds.top || lastBounds.width !== bounds.width ||
                lastBounds.height !== bounds.height) {
                canvas.lastBounds = bounds;
                canvas.ref.invokeMethodAsync('OnResize', bounds);
            }
        }
    }),
    ro: new ResizeObserver(entries => {
        for (const entry of entries) {
            let id = Array.from(entry.target.attributes).find(e => e.name.startsWith('_bl')).name.substring(4);
            let element = flowDiagramsInternalObject.tracked[id];
            if (element) {
                element.ref.invokeMethodAsync('OnResize', entry.target.getBoundingClientRect());
            }
        }
    }),
    observe: (element, ref, id) => {
        if (!element) return;
        flowDiagramsInternalObject.ro.observe(element);
        flowDiagramsInternalObject.tracked[id] = {
            ref: ref
        };
        if (element.classList.contains("diagram-canvas")) {
            flowDiagramsInternalObject.canvases[id] = {
                elem: element,
                ref: ref,
                lastBounds: element.getBoundingClientRect(),
                unwatchPointer: flowDiagramsInternalObject.watchPointer(element, ref)
            };
        }
    },
    unobserve: (element, id) => {
        if (element) {
            flowDiagramsInternalObject.ro.unobserve(element);
        }
        delete flowDiagramsInternalObject.tracked[id];
        flowDiagramsInternalObject.canvases[id]?.unwatchPointer();
        delete flowDiagramsInternalObject.canvases[id];
    },
    // The canvas only hears a pointer up on its own elements, and not one that a widget keeps to itself:
    // while a pointer pressed on the canvas is down, the window watches for the end of it.
    watchPointer: (element, ref) => {
        let press = null;
        let disposed = false;
        const send = (method, ...args) => {
            if (!disposed) ref.invokeMethodAsync(method, ...args);
        };
        const stop = () => {
            press = null;
            window.removeEventListener('pointermove', onMove, true);
            window.removeEventListener('pointerup', onEnd, true);
            window.removeEventListener('pointercancel', onEnd, true);
        };
        const release = (e, at) => {
            stop();
            const args = {
                clientX: at.clientX, clientY: at.clientY, button: e.button, buttons: e.buttons,
                ctrlKey: e.ctrlKey, shiftKey: e.shiftKey, altKey: e.altKey, pointerId: e.pointerId,
                pointerType: e.pointerType, isPrimary: e.isPrimary
            };
            // After the event has been dispatched, so that the elements' own handlers come first.
            setTimeout(() => send('OnPointerReleased', args));
        };
        const onMove = e => {
            if (e.pointerId !== press.pointerId) return;
            // No button held: the pointer up never arrived.
            if (e.buttons === 0) {
                release(e, e);
                return;
            }
            press.moved = true;
            press.last = e;
        };
        const onEnd = e => {
            if (e.pointerId !== press.pointerId) return;
            // A cancelled pointer has no meaningful position of its own.
            if (e.type === 'pointercancel') release(e, press.last);
            // A click on the canvas needs no report.
            else if (press.moved || !element.contains(e.target)) release(e, e);
            else stop();
        };
        const onDown = e => {
            if (!e.isPrimary) return;
            press = {pointerId: e.pointerId, moved: false, last: e};
            send('OnPointerPressed');
            window.addEventListener('pointermove', onMove, true);
            window.addEventListener('pointerup', onEnd, true);
            window.addEventListener('pointercancel', onEnd, true);
        };
        element.addEventListener('pointerdown', onDown, true);
        return () => {
            disposed = true;
            stop();
            element.removeEventListener('pointerdown', onDown, true);
        };
    }
};
window.FlowDiagrams = flowDiagramsInternalObject;
window.addEventListener('scroll', () => {
    for (id in flowDiagramsInternalObject.canvases) {
        const canvas = flowDiagramsInternalObject.canvases[id];
        canvas.lastBounds = canvas.elem.getBoundingClientRect();
        canvas.ref.invokeMethodAsync('OnResize', canvas.lastBounds);
    }
});
flowDiagramsInternalObject.mo.observe(document.body, {childList: true, subtree: true});