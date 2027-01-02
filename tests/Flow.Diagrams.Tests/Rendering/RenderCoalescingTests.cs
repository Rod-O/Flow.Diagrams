using System.Runtime.CompilerServices;
using Bunit;
using Flow.Diagrams.Components;
using Flow.Diagrams.Components.Rendering;
using Flow.Diagrams.Components.Renderers;
using Flow.Diagrams.Components.Widgets;
using Flow.Diagrams.Core.Geometry;
using Flow.Diagrams.Core.Models;
using Flow.Diagrams.Tests.Memory;
using FluentAssertions;
using Xunit;

#pragma warning disable BL0006 // CountingRenderer derives from Blazor's internal renderer contract.

namespace Flow.Diagrams.Tests.Rendering;

public class RenderCoalescingTests
{
    public enum BulkEdit { RetitleAll, MoveAll, RemoveHalf, AddTen }

    public enum SingleChange { Title, Position, Size }

    [Theory]
    [InlineData(BulkEdit.RetitleAll)]
    [InlineData(BulkEdit.MoveAll)]
    [InlineData(BulkEdit.RemoveHalf)]
    [InlineData(BulkEdit.AddTen)]
    public async Task ABatch_ShouldRenderOnce(BulkEdit edit)
    {
        // Arrange
        var (diagram, nodes) = Grid();
        using var renderer = new CountingRenderer();
        await renderer.Mount(diagram);

        // Act
        var batches = await renderer.CountBatches(() => diagram.Batch(() => Apply(edit, diagram, nodes)));

        // Assert
        batches.Should().Be(1);
    }

    [Theory]
    [InlineData(SingleChange.Title)]
    [InlineData(SingleChange.Position)]
    [InlineData(SingleChange.Size)]
    public async Task AChangeOutsideABatch_ShouldRenderOnce(SingleChange change)
    {
        // Arrange
        var (diagram, nodes) = Grid();
        // A new size makes ports measure themselves again, and each answer is a turn of its own.
        var node = change == SingleChange.Size
            ? diagram.Nodes.Add(new NodeModel(new Point(900, 900)) { Size = new Size(100, 60) })
            : nodes[12];
        using var renderer = new CountingRenderer();
        await renderer.Mount(diagram);

        // Act
        var batches = await renderer.CountBatches(() =>
        {
            switch (change)
            {
                case SingleChange.Title: node.Title = "x"; break;
                case SingleChange.Position: node.SetPosition(450, 450); break;
                case SingleChange.Size: node.SetSize(new Size(150, 90)); break;
            }
        });

        // Assert
        batches.Should().Be(1);
    }

    public enum PortReset { SetSize, SetSizeInABatch, ReinitializeInABatch, SetSizeInAnInputEvent }

    [Theory]
    [InlineData(PortReset.SetSize)]
    [InlineData(PortReset.SetSizeInABatch)]
    [InlineData(PortReset.ReinitializeInABatch)]
    [InlineData(PortReset.SetSizeInAnInputEvent)]
    public async Task Ports_ShouldBeMeasuredAfterTheNewLayoutIsRendered(PortReset reset)
    {
        // Arrange
        var (diagram, nodes) = Grid();
        var node = nodes[12];
        diagram.PointerMove += (_, _) => node.SetSize(new Size(150, 90));
        using var renderer = new CountingRenderer();
        await renderer.Mount(diagram);
        renderer.Log.Clear();

        // Act
        await renderer.CountBatches(() =>
        {
            switch (reset)
            {
                case PortReset.SetSize: node.SetSize(new Size(150, 90)); break;
                case PortReset.SetSizeInABatch: diagram.Batch(() => node.SetSize(new Size(150, 90))); break;
                case PortReset.ReinitializeInABatch:
                    diagram.Batch(() =>
                    {
                        node.SetPosition(450, 450);
                        node.ReinitializePorts();
                    });
                    break;
                case PortReset.SetSizeInAnInputEvent: diagram.TriggerPointerMove(null, Pointer()); break;
            }
        });

        // Assert
        renderer.Log.First().Should().Be("render");
        renderer.Log.Count(entry => entry == "measure").Should().Be(node.Ports.Count);
        node.Ports.Should().OnlyContain(port => port.Initialized);
    }

    [Fact]
    public async Task AnInputEvent_ShouldRenderOnce()
    {
        // Arrange
        var (diagram, nodes) = Grid();
        diagram.PointerMove += (_, _) =>
        {
            foreach (var node in nodes.Take(5))
                node.SetPosition(node.Position.X + 7, node.Position.Y);
        };
        using var renderer = new CountingRenderer();
        await renderer.Mount(diagram);

        // Act
        var batches = await renderer.CountBatches(() => diagram.TriggerPointerMove(null, Pointer()));

        // Assert
        batches.Should().Be(1);
    }

    [Fact]
    public async Task OnResize_ShouldRenderOnce()
    {
        // Arrange
        var diagram = new BlazorDiagram();
        var node = diagram.Nodes.Add(new NodeModel(new Point(0, 0)) { Size = new Size(100, 60) });
        using var renderer = new CountingRenderer();
        await renderer.Mount(diagram);
        var nodeRenderer = renderer.Created<NodeRenderer>().Single(r => r.Node == node);

        // Act
        var batches = await renderer.CountBatches(() => nodeRenderer.OnResize(new Size(150, 90)));

        // Assert
        batches.Should().Be(1);
    }

    [Fact]
    public async Task NavigatorWidget_ShouldComputeItsViewOnce_WhenABatchMovesManyNodes()
    {
        // Arrange
        var (diagram, nodes) = Grid();
        using var renderer = new CountingRenderer();
        await renderer.Mount(diagram);
        var navigator = renderer.Created<NavigatorWidget>().Single();
        var before = navigator.ViewUpdates;

        // Act
        await renderer.CountBatches(() => diagram.Batch(() =>
        {
            foreach (var node in nodes.Take(20))
                node.SetPosition(node.Position.X + 7, node.Position.Y);
        }));

        // Assert
        (navigator.ViewUpdates - before).Should().Be(1);
    }

    [Fact]
    public async Task NavigatorWidget_ShouldComputeItsViewOnce_WhenAnInputEventMovesManyNodes()
    {
        // Arrange
        var (diagram, nodes) = Grid();
        diagram.PointerMove += (_, _) =>
        {
            foreach (var node in nodes.Take(20))
                node.SetPosition(node.Position.X + 7, node.Position.Y);
        };
        using var renderer = new CountingRenderer();
        await renderer.Mount(diagram);
        var navigator = renderer.Created<NavigatorWidget>().Single();
        var before = navigator.ViewUpdates;

        // Act
        await renderer.CountBatches(() => diagram.TriggerPointerMove(null, Pointer()));

        // Assert
        (navigator.ViewUpdates - before).Should().Be(1);
    }

    [Fact]
    public async Task ABatch_ShouldDrawEveryChange()
    {
        // Arrange
        using var ctx = new BunitContext();
        ctx.JSInterop.Mode = JSRuntimeMode.Loose;
        ctx.JSInterop.Setup<Rectangle>("FlowDiagrams.getBoundingClientRect", _ => true).SetResult(new Rectangle(0, 0, 800, 600));
        var (diagram, nodes) = Grid();
        var cut = ctx.Render<DiagramCanvas>(p => p.Add(c => c.BlazorDiagram, diagram));
        var removed = nodes[24];

        // Act
        await cut.InvokeAsync(() => diagram.Batch(() =>
        {
            nodes[0].SetPosition(1000, 2000);
            nodes[0].Title = "moved";
            diagram.Nodes.Remove(removed);
        }));

        // Assert
        var drawn = cut.Find($"[data-node-id='{nodes[0].Id}']");
        drawn.GetAttribute("style").Should().Be("top: 2000px; left: 1000px");
        drawn.TextContent.Should().Contain("moved");
        cut.FindAll($"[data-node-id='{removed.Id}']").Should().BeEmpty();
    }

    [Fact]
    public async Task TwoCanvases_ShouldEachRenderOnce()
    {
        // Arrange
        var (diagram, nodes) = Grid();
        using var first = new CountingRenderer();
        using var second = new CountingRenderer();
        await first.Mount(diagram);
        await second.Mount(diagram);
        var secondBefore = second.Batches;

        // Act
        var batches = await first.CountBatches(() => diagram.Batch(() => Apply(BulkEdit.MoveAll, diagram, nodes)));
        await second.Drain();

        // Assert
        batches.Should().Be(1);
        (second.Batches - secondBefore).Should().Be(1);
    }

    [Fact]
    public async Task AChangeFromAnotherThread_ShouldRender()
    {
        // Arrange
        var (diagram, nodes) = Grid();
        using var renderer = new CountingRenderer();
        await renderer.Mount(diagram);
        var before = renderer.Batches;

        // Act
        await Task.Run(() => nodes[0].Title = "x");
        await renderer.Drain();

        // Assert
        (renderer.Batches - before).Should().Be(1);
    }

    [Fact]
    public async Task AThrowingBatch_ShouldDrawWhatChangedAndKeepRendering()
    {
        // Arrange
        var (diagram, nodes) = Grid();
        using var renderer = new CountingRenderer();
        await renderer.Mount(diagram);
        Exception? caught = null;

        // Act
        var failed = await renderer.CountBatches(() => caught = Record.Exception(() => diagram.Batch(() =>
        {
            nodes[0].Title = "a";
            nodes[1].Title = "b";
            throw new InvalidOperationException("action");
        })));
        var later = await renderer.CountBatches(() => nodes[0].Title = "c");

        // Assert
        caught.Should().BeOfType<InvalidOperationException>();
        failed.Should().Be(1);
        later.Should().Be(1);
    }

    [Fact]
    public async Task AThrowingChangedHandler_ShouldDrawWhatChangedAndKeepRendering()
    {
        // Arrange
        var (diagram, nodes) = Grid();
        using var renderer = new CountingRenderer();
        await renderer.Mount(diagram);
        var throws = true;
        // Subscribed after the renderers, so they have heard of the change when it throws.
        nodes[0].Changed += (_, _) =>
        {
            if (throws)
                throw new InvalidOperationException("handler");
        };
        Exception? caught = null;

        // Act
        var failed = await renderer.CountBatches(() => caught = Record.Exception(() => nodes[0].Title = "a"));
        throws = false;
        var later = await renderer.CountBatches(() => nodes[0].Title = "b");

        // Assert
        caught.Should().BeOfType<InvalidOperationException>();
        failed.Should().Be(1);
        later.Should().Be(1);
    }

    [Fact]
    public async Task AnUnmountedCanvas_ShouldNotBeRendered()
    {
        // Arrange
        var (diagram, nodes) = Grid();
        var renderer = new CountingRenderer();
        await renderer.Mount(diagram);
        await renderer.Dispatcher.InvokeAsync(renderer.Dispose);
        var before = renderer.Batches;

        // Act
        nodes[0].Title = "x";
        await renderer.Drain();

        // Assert
        renderer.Batches.Should().Be(before);
    }

    [Fact]
    public async Task ACanvasUnmountedInsideABatch_ShouldNotBeRendered()
    {
        // Arrange
        var (diagram, nodes) = Grid();
        var renderer = new CountingRenderer();
        await renderer.Mount(diagram);
        var before = 0;

        // Act
        await renderer.Dispatcher.InvokeAsync(() => diagram.Batch(() =>
        {
            nodes[0].Title = "x";
            renderer.Dispose();
            before = renderer.Batches;
        }));
        await renderer.Drain();

        // Assert
        renderer.Batches.Should().Be(before);
    }

    [Fact]
    [Trait("Category", "Memory")]
    public async Task AnUnmountedCanvas_ShouldLeaveItsRenderQueueCollectable()
    {
        // Arrange
        var (diagram, _) = Grid();

        // Act
        var queue = await MountThenUnmount(diagram);

        // Assert
        Gc.IsCollected(queue).Should().BeTrue();
        GC.KeepAlive(diagram);
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static async Task<WeakReference> MountThenUnmount(BlazorDiagram diagram)
    {
        var renderer = new CountingRenderer();
        await renderer.Mount(diagram);
        var queue = new WeakReference(renderer.Created<RenderQueueRunner>().Single().Queue);
        await renderer.Dispatcher.InvokeAsync(renderer.Dispose);
        return queue;
    }

    /// <summary>A 5×5 grid of sized nodes with four ports each, every node linked to its right neighbour.</summary>
    private static (BlazorDiagram Diagram, List<NodeModel> Nodes) Grid()
    {
        var diagram = new BlazorDiagram();
        var nodes = new List<NodeModel>();
        for (var i = 0; i < 25; i++)
        {
            var node = diagram.Nodes.Add(new NodeModel(new Point(i % 5 * 200, i / 5 * 200)) { Size = new Size(100, 60) });
            foreach (var alignment in new[] { PortAlignment.Top, PortAlignment.Right, PortAlignment.Bottom, PortAlignment.Left })
                node.AddPort(alignment);
            nodes.Add(node);
        }

        for (var i = 0; i < nodes.Count; i++)
        {
            if (i % 5 < 4)
                diagram.Links.Add(new LinkModel(nodes[i].GetPort(PortAlignment.Right)!, nodes[i + 1].GetPort(PortAlignment.Left)!));
        }

        return (diagram, nodes);
    }

    private static void Apply(BulkEdit edit, BlazorDiagram diagram, List<NodeModel> nodes)
    {
        switch (edit)
        {
            case BulkEdit.RetitleAll:
                nodes.ForEach(n => n.Title = "x");
                break;
            case BulkEdit.MoveAll:
                nodes.ForEach(n => n.SetPosition(n.Position.X + 7, n.Position.Y));
                break;
            case BulkEdit.RemoveHalf:
                nodes.Take(12).ToList().ForEach(n => diagram.Nodes.Remove(n));
                break;
            case BulkEdit.AddTen:
                for (var i = 0; i < 10; i++)
                    diagram.Nodes.Add(new NodeModel(new Point(i * 200, 1200)) { Size = new Size(100, 60), ControlledSize = true });
                break;
        }
    }

    private static Flow.Diagrams.Core.Events.PointerEventArgs Pointer() =>
        new(10, 10, 0, 0, false, false, false, 1, 0, 0, 0, 0, 0, "mouse", true);
}
