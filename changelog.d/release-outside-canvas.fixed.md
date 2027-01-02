- A drag whose pointer is released outside the canvas, over a widget that keeps the event to itself, cancelled by the
  browser or lost altogether now ends: moved models stay where they were dragged and raise `Moved`, and a link released
  there is removed or left loose as on empty canvas. The canvas raises `PointerUp` with no model for such a release.
  Needs the updated `script.min.js`.
