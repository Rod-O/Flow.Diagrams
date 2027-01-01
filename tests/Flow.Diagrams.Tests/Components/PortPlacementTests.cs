using Bunit;
using Flow.Diagrams.Components.Renderers;
using Flow.Diagrams.Core;
using Flow.Diagrams.Core.Geometry;
using Flow.Diagrams.Core.Models;
using Flow.Diagrams.Core.Models.Base;
using Flow.Diagrams.Core.Routers;
using FluentAssertions;
using Xunit;

namespace Flow.Diagrams.Tests.Components;

/// <summary>A link keeps its route through a resize, whoever places its ports.</summary>
public class PortPlacementTests
{
    [Theory]
    [InlineData(PortAlignment.TopLeft)] // Ends where it was.
    [InlineData(PortAlignment.BottomRight)]
    public void PortPlacedByAChangedHandler_ShouldKeepItsLinkRouted_WhenItsNodeIsMeasured(PortAlignment alignment)
    {
        // Arrange
        using var ctx = new BunitContext();
        ctx.JSInterop.Mode = JSRuntimeMode.Loose;
        var diagram = new BlazorDiagram();
        var node = diagram.Nodes.Add(new NodeModel(new Point(0, 0)));
        var other = diagram.Nodes.Add(new NodeModel(new Point(300, 0)) { Size = new Size(50, 50) });
        var port = PlaceByHandler(node, alignment);
        var link = diagram.Links.Add(new LinkModel(port, PlaceByHandler(other, PortAlignment.Left)));
        var cut = ctx.Render<NodeRenderer>(p => p.Add(n => n.Node, node).AddCascadingValue(diagram));

        foreach (var size in new[] { new Size(100, 60), new Size(140, 90) })
        {
            // Act
            cut.InvokeAsync(() => cut.Instance.OnResize(size));

            // Assert
            port.Initialized.Should().BeTrue();
            link.Route.Should().NotBeNull();
            link.PathGeneratorResult.Should().NotBeNull();
        }
    }

    [Theory]
    [InlineData(0, 0)] // Measured where it was.
    [InlineData(20, 30)]
    public void PortMeasuredByItsRenderer_ShouldRouteItsLinkOnceMore(double left, double top)
    {
        // Arrange
        using var ctx = new BunitContext();
        var measured = new Rectangle(0, 0, 10, 10);
        ctx.JSInterop.Setup<Rectangle>("FlowDiagrams.getBoundingClientRect", _ => true).SetResult(measured);
        var diagram = new BlazorDiagram();
        diagram.SetContainer(new Rectangle(0, 0, 800, 600));
        var node = diagram.Nodes.Add(new NodeModel(new Point(0, 0)) { Size = new Size(50, 50) });
        var other = diagram.Nodes.Add(new NodeModel(new Point(300, 0)) { Size = new Size(50, 50) });
        var port = node.AddPort(PortAlignment.TopLeft);
        var router = new CountingRouter();
        var link = diagram.Links.Add(new LinkModel(port, PlaceByHandler(other, PortAlignment.Left)) { Router = router });
        var cut = ctx.Render<PortRenderer>(p => p.Add(n => n.Port, port).AddCascadingValue(diagram));
        cut.WaitForAssertion(() => link.PathGeneratorResult.Should().NotBeNull());
        var renders = cut.RenderCount;
        router.Routes = 0;
        ctx.JSInterop.Setup<Rectangle>("FlowDiagrams.getBoundingClientRect", _ => true)
            .SetResult(new Rectangle(left, top, left + 10, top + 10));

        // Act
        cut.InvokeAsync(node.ReinitializePorts);

        // Assert
        cut.WaitForAssertion(() => port.Initialized.Should().BeTrue());
        link.PathGeneratorResult.Should().NotBeNull();
        router.Routes.Should().Be(1);
        cut.RenderCount.Should().Be(renders + 1);
    }

    /// <summary>A port the app places from its node's size instead of letting <see cref="PortRenderer"/> measure it.</summary>
    private static PortModel PlaceByHandler(NodeModel node, PortAlignment alignment)
    {
        var port = node.AddPort(alignment);
        port.Changed += (_, _) =>
        {
            if (!port.Initialized)
                Place();
        };
        node.SizeChanged += _ => Place();
        Place();
        return port;

        void Place()
        {
            if (node.Size is not { } size)
                return;

            var far = alignment == PortAlignment.BottomRight;
            port.Position = new Point(node.Position.X + (far ? size.Width : 0), node.Position.Y + (far ? size.Height : 0));
            port.Size = new Size(10, 10);
            port.Initialized = true;
        }
    }

    private sealed class CountingRouter : Router
    {
        private readonly NormalRouter _inner = new();

        public int Routes { get; set; }

        public override Point[] GetRoute(Diagram diagram, BaseLinkModel link)
        {
            Routes++;
            return _inner.GetRoute(diagram, link);
        }
    }
}
