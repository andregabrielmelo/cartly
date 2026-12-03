// Browser APIs jsdom lacks that Spartan's overlays call (the select's list measures and
// scrolls to its options). Specs never assert on layout, so doing nothing is enough.
if (typeof globalThis.ResizeObserver === 'undefined') {
  globalThis.ResizeObserver = class {
    observe(): void {
      // Nothing to measure in jsdom.
    }
    unobserve(): void {
      // Nothing to measure in jsdom.
    }
    disconnect(): void {
      // Nothing to measure in jsdom.
    }
  };
}
if (typeof Element.prototype.scrollIntoView !== 'function') {
  Element.prototype.scrollIntoView = () => undefined;
}
