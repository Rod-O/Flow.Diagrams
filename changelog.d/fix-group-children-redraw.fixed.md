- `GroupModel.AddChild` and `RemoveChild` redraw the group even when its bounds stay the same. A child removed from inside
  the bounds stayed on screen, and one added there was not drawn.
- A node or group already on the canvas that joins a group with `AddChild` is no longer drawn twice, and one released with
  `RemoveChild` or `Ungroup` no longer disappears until something else redraws the canvas.
