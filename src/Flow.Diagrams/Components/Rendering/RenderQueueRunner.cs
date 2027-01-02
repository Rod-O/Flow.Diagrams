using Microsoft.AspNetCore.Components;

namespace Flow.Diagrams.Components.Rendering;

/// <summary>
/// Draws nothing. Its render runs the queue, and Blazor adds the renders requested during a render to the batch in
/// progress.
/// </summary>
internal sealed class RenderQueueRunner : IComponent, IDisposable
{
    private RenderHandle _handle;
    private RenderFragment _runQueue = null!;

    [Parameter] public RenderQueue Queue { get; set; } = null!;

    public void Attach(RenderHandle renderHandle)
    {
        _handle = renderHandle;
        _runQueue = _ => Queue.RenderAll();
    }

    public Task SetParametersAsync(ParameterView parameters)
    {
        parameters.SetParameterProperties(this);
        Queue.Runner = this;
        return Task.CompletedTask;
    }

    public void Run() => _handle.Dispatcher.InvokeAsync(() => _handle.Render(_runQueue));

    public void Dispose() => Queue.Runner = null;
}
