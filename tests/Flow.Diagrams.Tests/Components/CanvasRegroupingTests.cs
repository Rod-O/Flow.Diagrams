using Bunit;
using Flow.Diagrams.Components;
using Flow.Diagrams.Core.Geometry;
using Flow.Diagrams.Core.Models;
using FluentAssertions;
using Xunit;

namespace Flow.Diagrams.Tests.Components;

// A model already on the canvas changes who draws it when it joins or leaves a group.
public class CanvasRegroupingTests
{
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void AModelAddedToAGroup_ShouldBeDrawnOnce(bool nested)
    {
        using var ctx = Context();
        var diagram = new BlazorDiagram();
        var outer = diagram.Groups.Add(new GroupModel([]) { Size = new Size(200, 200) });
        var cut = ctx.Render<DiagramCanvas>(p => p.AddCascadingValue(diagram));
        NodeModel child = nested
            ? diagram.Groups.Add(new GroupModel([]) { Size = new Size(50, 50) })
            : diagram.Nodes.Add(new NodeModel(new Point(60, 10)));

        cut.InvokeAsync(() => outer.AddChild(child));

        cut.WaitForAssertion(() => cut.FindAll(Selector(child)).Should().HaveCount(1));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void AModelRemovedFromAGroup_ShouldStayDrawn(bool nested)
    {
        using var ctx = Context();
        var diagram = new BlazorDiagram();
        NodeModel child = nested
            ? diagram.Groups.Add(new GroupModel([]) { Size = new Size(50, 50) })
            : diagram.Nodes.Add(new NodeModel(new Point(60, 10)));
        var outer = diagram.Groups.Add(new GroupModel([child]));
        var cut = ctx.Render<DiagramCanvas>(p => p.AddCascadingValue(diagram));

        cut.InvokeAsync(() => outer.RemoveChild(child));

        cut.WaitForAssertion(() => cut.FindAll(Selector(child)).Should().HaveCount(1));
    }

    [Fact]
    public void Ungrouping_ShouldDrawTheReleasedNodesOutsideTheGroup()
    {
        using var ctx = Context();
        var diagram = new BlazorDiagram();
        var node = diagram.Nodes.Add(new NodeModel(new Point(60, 10)));
        var group = diagram.Groups.Add(new GroupModel([node]));
        var cut = ctx.Render<DiagramCanvas>(p => p.AddCascadingValue(diagram));

        cut.InvokeAsync(group.Ungroup);

        cut.WaitForAssertion(() =>
        {
            cut.FindAll(Selector(node)).Should().HaveCount(1);
            cut.FindAll($"{Selector(group)} {Selector(node)}").Should().BeEmpty();
        });
    }

    private static BunitContext Context()
    {
        var ctx = new BunitContext();
        ctx.JSInterop.Mode = JSRuntimeMode.Loose;
        ctx.JSInterop.Setup<Rectangle>("FlowDiagrams.getBoundingClientRect", _ => true).SetResult(new Rectangle(0, 0, 800, 600));
        return ctx;
    }

    private static string Selector(NodeModel model) =>
        model is GroupModel ? $"[data-group-id='{model.Id}']" : $"[data-node-id='{model.Id}']";
}
