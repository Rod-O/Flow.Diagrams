using System.Runtime.ExceptionServices;
using BenchmarkDotNet.Attributes;
using Flow.Diagrams.Components;
using Flow.Diagrams.Components.Widgets;
using Flow.Diagrams.Core.Geometry;
using Flow.Diagrams.Core.Models;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Rendering;
using Microsoft.AspNetCore.Components.RenderTree;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.JSInterop;
using Microsoft.JSInterop.Infrastructure;

#pragma warning disable BL0006 // A renderer with no browser needs Blazor's internal renderer contract.

namespace Flow.Diagrams.Benchmarks;

/// <summary>
/// A bulk edit in one <c>Batch</c>, made outside a Blazor event with the canvas and its widgets mounted: the model
/// changes, the flush and the rendering up to the render batch, without a browser applying it.
/// </summary>
[MemoryDiagnoser]
public class RenderBatchBenchmarks
{
    private BlazorDiagram _diagram = null!;
    private NodeModel[] _nodes = null!;
    private CanvasRenderer _renderer = null!;
    private bool _other;

    [Params(200, 1000)] public int Nodes { get; set; }

    [GlobalSetup]
    public void Setup()
    {
        _diagram = new BlazorDiagram();
        _nodes = GridLayout.AddNodes(_diagram, Nodes);
        GridLayout.AddLinks(_diagram, _nodes);
        _renderer = new CanvasRenderer();
        _renderer.Mount(_diagram).GetAwaiter().GetResult();
    }

    [GlobalCleanup]
    public void Cleanup() => _renderer.Dispose();

    [Benchmark]
    public Task RetitleHalf()
    {
        _other = !_other;
        var title = _other ? "a" : "b";
        return _renderer.Run(() => _diagram.Batch(() =>
        {
            for (var i = 0; i < _nodes.Length / 2; i++)
                _nodes[i].Title = title;
        }));
    }

    [Benchmark]
    public Task MoveTwenty()
    {
        _other = !_other;
        var offset = _other ? 7 : -7;
        return _renderer.Run(() => _diagram.Batch(() =>
        {
            for (var i = 0; i < 20; i++)
                _nodes[i].SetPosition(_nodes[i].Position.X + offset, _nodes[i].Position.Y);
        }));
    }

    private sealed class CanvasRenderer() : Renderer(
        new ServiceCollection().AddSingleton<IJSRuntime, NoBrowser>().BuildServiceProvider(), NullLoggerFactory.Instance)
    {
        public override Dispatcher Dispatcher { get; } = Dispatcher.CreateDefault();

        public Task Mount(BlazorDiagram diagram) => Dispatcher.InvokeAsync(() =>
        {
            var host = InstantiateComponent(typeof(Host));
            return RenderRootComponentAsync(AssignRootComponentId(host),
                ParameterView.FromDictionary(new Dictionary<string, object?> { [nameof(Host.Diagram)] = diagram }));
        });

        public Task Run(Action action) => Dispatcher.InvokeAsync(action);

        protected override void HandleException(Exception exception) => ExceptionDispatchInfo.Capture(exception).Throw();

        protected override Task UpdateDisplayAsync(in RenderBatch renderBatch) => Task.CompletedTask;
    }

    private sealed class Host : ComponentBase
    {
        [Parameter] public BlazorDiagram Diagram { get; set; } = null!;

        protected override void BuildRenderTree(RenderTreeBuilder builder)
        {
            builder.OpenComponent<CascadingValue<BlazorDiagram>>(0);
            builder.AddAttribute(1, "Value", Diagram);
            builder.AddAttribute(2, "IsFixed", true);
            builder.AddAttribute(3, "ChildContent", (RenderFragment)(canvas =>
            {
                canvas.OpenComponent<DiagramCanvas>(0);
                canvas.AddAttribute(1, nameof(DiagramCanvas.Widgets), (RenderFragment)(widgets =>
                {
                    widgets.OpenComponent<NavigatorWidget>(0);
                    widgets.CloseComponent();
                    widgets.OpenComponent<GridWidget>(1);
                    widgets.CloseComponent();
                    widgets.OpenComponent<SelectionBoxWidget>(2);
                    widgets.CloseComponent();
                }));
                canvas.CloseComponent();
            }));
            builder.CloseComponent();
        }
    }

    /// <summary>Every call succeeds at once; measuring the canvas answers an 800×600 box.</summary>
    private sealed class NoBrowser : JSRuntime
    {
        protected override void BeginInvokeJS(long taskId, string identifier, string? argsJson,
            JSCallResultType resultType, long targetInstanceId)
        {
            var result = identifier == "FlowDiagrams.getBoundingClientRect"
                ? """{"left":0,"top":0,"right":800,"bottom":600}"""
                : "null";
            DotNetDispatcher.EndInvokeJS(this, $"[{taskId},true,{result}]");
        }

        protected override void EndInvokeDotNet(DotNetInvocationInfo invocationInfo,
            in DotNetInvocationResult invocationResult)
        {
        }
    }
}
