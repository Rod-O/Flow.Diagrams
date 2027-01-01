- `GroupModel.AddChild` and `RemoveChild` redraw the group even when its bounds stay the same. A child removed from inside
  the bounds stayed on screen, and one added there was not drawn.
