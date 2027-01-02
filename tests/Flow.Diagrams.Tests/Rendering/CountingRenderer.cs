using System.Runtime.ExceptionServices;
using Flow.Diagrams.Tests.Memory;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.RenderTree;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.JSInterop;

#pragma warning disable BL0006 // RenderBatch is Blazor's internal contract, and the thing these tests count.

namespace Flow.Diagrams.Tests.Rendering;

/// <summary>A renderer with no browser that counts the render batches it would send to one.</summary>
internal sealed class CountingRenderer : Renderer
{
    private readonly RecordingActivator _activator;

    public CountingRenderer() : this(new RecordingActivator(), new InertJSRuntime())
    {
    }

    private CountingRenderer(RecordingActivator activator, InertJSRuntime js) : base(
        new ServiceCollection()
            .AddSingleton<IJSRuntime>(js)
            .AddSingleton<IComponentActivator>(activator)
            .BuildServiceProvider(),
        NullLoggerFactory.Instance)
    {
        _activator = activator;
        js.Invoked += identifier =>
        {
            if (identifier == "FlowDiagrams.getBoundingClientRect")
                Log.Add("measure");
        };
    }

    public int Batches { get; private set; }

    /// <summary>"render" for each batch and "measure" for each element measured, in the order they reached the browser.</summary>
    public List<string> Log { get; } = new();

    public override Dispatcher Dispatcher { get; } = Dispatcher.CreateDefault();

    public IEnumerable<T> Created<T>() => _activator.Components.OfType<T>();

    /// <summary>Renders a page holding the diagram's canvas with every built-in widget.</summary>
    public Task Mount(BlazorDiagram diagram) => Dispatcher.InvokeAsync(() =>
    {
        var host = InstantiateComponent(typeof(CanvasHost));
        return RenderRootComponentAsync(AssignRootComponentId(host),
            ParameterView.FromDictionary(new Dictionary<string, object?> { [nameof(CanvasHost.Diagram)] = diagram }));
    });

    /// <summary>Runs <paramref name="action"/> on the dispatcher, outside any Blazor event, and counts its batches.</summary>
    public async Task<int> CountBatches(Action action)
    {
        var before = Batches;
        await Dispatcher.InvokeAsync(action);
        await Drain();
        return Batches - before;
    }

    /// <summary>Waits for the work already posted to the dispatcher.</summary>
    public Task Drain() => Dispatcher.InvokeAsync(() => { });

    protected override void HandleException(Exception exception) => ExceptionDispatchInfo.Capture(exception).Throw();

    protected override Task UpdateDisplayAsync(in RenderBatch renderBatch)
    {
        Batches++;
        Log.Add("render");
        return Task.CompletedTask;
    }

    private sealed class RecordingActivator : IComponentActivator
    {
        public List<IComponent> Components { get; } = new();

        public IComponent CreateInstance(Type componentType)
        {
            var component = (IComponent)Activator.CreateInstance(componentType)!;
            Components.Add(component);
            return component;
        }
    }
}
