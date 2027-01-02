using Bunit;
using Flow.Diagrams.Components;
using Flow.Diagrams.Core.Events;
using Flow.Diagrams.Core.Geometry;
using Flow.Diagrams.Core.Models;
using FluentAssertions;
using Xunit;
using WebPointerEventArgs = Microsoft.AspNetCore.Components.Web.PointerEventArgs;

namespace Flow.Diagrams.Tests.Components;

// The script reports the end of a pointer pressed on the canvas; the canvas passes on those no element heard.
public class CanvasPointerReleaseTests
{
    [Fact]
    public async Task ADragReleasedOutsideTheCanvas_ShouldEnd()
    {
        // Arrange
        using var ctx = Context();
        var diagram = new BlazorDiagram();
        var node = diagram.Nodes.Add(new NodeModel(new Point(100, 100)));
        diagram.SelectModel(node, true);
        var moved = 0;
        node.Moved += _ => moved++;
        var cut = ctx.Render<DiagramCanvas>(p => p.AddCascadingValue(diagram));

        // Act
        await cut.InvokeAsync(() =>
        {
            cut.Instance.OnPointerPressed();
            diagram.TriggerPointerDown(node, At(100, 100));
            diagram.TriggerPointerMove(null, At(130, 120));
            cut.Instance.OnPointerReleased(WebAt(900, 120));
            diagram.TriggerPointerMove(null, At(300, 300));
        });

        // Assert
        moved.Should().Be(1);
        node.Position.Should().Be(new Point(130, 120));
    }

    [Fact]
    public async Task ALinkReleasedOutsideTheCanvas_ShouldBeRemoved()
    {
        // Arrange
        using var ctx = Context();
        var diagram = new BlazorDiagram();
        diagram.Options.Links.RequireTarget = true;
        var node = diagram.Nodes.Add(new NodeModel(new Point(100, 100)));
        var port = node.AddPort(new PortModel(node));
        var cut = ctx.Render<DiagramCanvas>(p => p.AddCascadingValue(diagram));

        // Act
        await cut.InvokeAsync(() =>
        {
            cut.Instance.OnPointerPressed();
            diagram.TriggerPointerDown(port, At(100, 100));
            cut.Instance.OnPointerReleased(WebAt(900, 120));
        });

        // Assert
        diagram.Links.Should().BeEmpty();
    }

    [Fact]
    public async Task AReleaseAnElementHeard_ShouldNotBeRaisedAgain()
    {
        // Arrange
        using var ctx = Context();
        var diagram = new BlazorDiagram();
        var cut = ctx.Render<DiagramCanvas>(p => p.AddCascadingValue(diagram));
        var releases = 0;
        diagram.PointerUp += (_, _) => releases++;

        // Act
        await cut.InvokeAsync(() =>
        {
            cut.Instance.OnPointerPressed();
            diagram.TriggerPointerUp(null, At(10, 10));
            cut.Instance.OnPointerReleased(WebAt(10, 10));
        });

        // Assert
        releases.Should().Be(1);
    }

    [Fact]
    public async Task EachPress_ShouldBeReleasedOnItsOwn()
    {
        // Arrange
        using var ctx = Context();
        var diagram = new BlazorDiagram();
        var cut = ctx.Render<DiagramCanvas>(p => p.AddCascadingValue(diagram));
        var releases = 0;
        diagram.PointerUp += (_, _) => releases++;

        // Act
        await cut.InvokeAsync(() =>
        {
            cut.Instance.OnPointerPressed();
            diagram.TriggerPointerUp(null, At(10, 10));
            cut.Instance.OnPointerPressed();
            cut.Instance.OnPointerReleased(WebAt(900, 10));
        });

        // Assert
        releases.Should().Be(2);
    }

    private static PointerEventArgs At(double x, double y) =>
        new(x, y, 0, 1, false, false, false, 1, 1, 1, 0.5f, 0, 0, "mouse", true);

    private static WebPointerEventArgs WebAt(double x, double y) =>
        new() { ClientX = x, ClientY = y, PointerId = 1, PointerType = "mouse", IsPrimary = true };

    private static BunitContext Context()
    {
        var ctx = new BunitContext();
        ctx.JSInterop.Mode = JSRuntimeMode.Loose;
        ctx.JSInterop.Setup<Rectangle>("FlowDiagrams.getBoundingClientRect", _ => true).SetResult(new Rectangle(0, 0, 800, 600));
        return ctx;
    }
}
