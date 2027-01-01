using Bunit;
using Flow.Diagrams.Components.Renderers;
using Flow.Diagrams.Core.Geometry;
using Flow.Diagrams.Core.Models;
using FluentAssertions;
using Xunit;

namespace Flow.Diagrams.Tests.Components;

public class GroupRendererTests
{
    [Fact]
    public void Children_ShouldBeDrawnInTheirLayerAndOrder()
    {
        // Arrange: the group lists a first, but b is in a higher layer and c is ordered before a.
        using var ctx = new BunitContext();
        ctx.JSInterop.Mode = JSRuntimeMode.Loose;
        var diagram = new BlazorDiagram();
        var (group, a, b, c) = GroupOfThree(diagram);
        b.Layer = 1;
        c.Order = a.Order - 1;

        // Act
        var cut = ctx.Render<GroupRenderer>(parameters => parameters
            .Add(n => n.Group, group)
            .AddCascadingValue(diagram));

        // Assert
        DrawnOrder(cut).Should().Equal(c.Id, a.Id, b.Id);
    }

    [Fact]
    public void SendingAChildToFront_ShouldRedrawTheGroupInTheNewOrder()
    {
        // Arrange
        using var ctx = new BunitContext();
        ctx.JSInterop.Mode = JSRuntimeMode.Loose;
        var diagram = new BlazorDiagram();
        var (group, a, b, c) = GroupOfThree(diagram);
        var cut = ctx.Render<GroupRenderer>(parameters => parameters
            .Add(n => n.Group, group)
            .AddCascadingValue(diagram));

        // Act
        diagram.SendToFront(a);

        // Assert
        cut.WaitForAssertion(() => DrawnOrder(cut).Should().Equal(b.Id, c.Id, a.Id));
    }

    [Fact]
    public void RemovingAChildInsideTheBounds_ShouldStopDrawingIt()
    {
        // Arrange
        using var ctx = new BunitContext();
        ctx.JSInterop.Mode = JSRuntimeMode.Loose;
        var diagram = new BlazorDiagram();
        var (group, a, b, c) = GroupOfThree(diagram);
        var cut = ctx.Render<GroupRenderer>(parameters => parameters
            .Add(n => n.Group, group)
            .AddCascadingValue(diagram));

        // Act
        cut.InvokeAsync(() => diagram.Nodes.Remove(b));

        // Assert
        cut.WaitForAssertion(() => DrawnOrder(cut).Should().Equal(a.Id, c.Id));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void AddingAChildInsideTheBounds_ShouldDrawIt(bool measured)
    {
        // Arrange
        using var ctx = new BunitContext();
        ctx.JSInterop.Mode = JSRuntimeMode.Loose;
        var diagram = new BlazorDiagram();
        var (group, a, b, c) = GroupOfThree(diagram);
        var cut = ctx.Render<GroupRenderer>(parameters => parameters
            .Add(n => n.Group, group)
            .AddCascadingValue(diagram));
        var added = diagram.Nodes.Add(new NodeModel(new Point(60, 10)));
        if (measured)
            added.Size = new Size(10, 10);

        // Act
        cut.InvokeAsync(() => group.AddChild(added));

        // Assert
        cut.WaitForAssertion(() => DrawnOrder(cut).Should().Equal(a.Id, b.Id, c.Id, added.Id));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void NestedGroup_ShouldBeDrawnWhenDroppedInside_AndGoneWhenDeletedOrRemoved(bool delete)
    {
        // Arrange: the inner group fits inside the outer one's bounds.
        using var ctx = new BunitContext();
        ctx.JSInterop.Mode = JSRuntimeMode.Loose;
        var diagram = new BlazorDiagram();
        var (outer, _, _, _) = GroupOfThree(diagram);
        var cut = ctx.Render<GroupRenderer>(parameters => parameters
            .Add(n => n.Group, outer)
            .AddCascadingValue(diagram));
        var inner = diagram.Groups.Add(new GroupModel(
            [diagram.Nodes.Add(new NodeModel(new Point(65, 10)) { Size = new Size(10, 10) })], padding: 5));
        var bounds = (outer.Position, outer.Size);

        // Act, Assert
        cut.InvokeAsync(() => outer.AddChild(inner));
        cut.WaitForAssertion(() => cut.FindAll($"[data-group-id='{inner.Id}']").Should().ContainSingle());

        cut.InvokeAsync(() =>
        {
            if (delete)
                diagram.Groups.Delete(inner);
            else
                diagram.Groups.Remove(inner);
        });
        cut.WaitForAssertion(() => cut.FindAll($"[data-group-id='{inner.Id}']").Should().BeEmpty());
        (outer.Position, outer.Size).Should().Be(bounds);
    }

    private static (GroupModel, NodeModel, NodeModel, NodeModel) GroupOfThree(BlazorDiagram diagram)
    {
        var a = diagram.Nodes.Add(new NodeModel(new Point(0, 0)) { Size = new Size(50, 50) });
        var b = diagram.Nodes.Add(new NodeModel(new Point(100, 0)) { Size = new Size(50, 50) });
        var c = diagram.Nodes.Add(new NodeModel(new Point(200, 0)) { Size = new Size(50, 50) });
        var group = diagram.Groups.Group(a, b, c);
        return (group, a, b, c);
    }

    private static List<string?> DrawnOrder(IRenderedComponent<GroupRenderer> cut) =>
        cut.FindAll(".children > [data-node-id]").Select(e => e.GetAttribute("data-node-id")).ToList();
}
