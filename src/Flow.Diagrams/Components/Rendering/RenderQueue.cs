using Microsoft.AspNetCore.Components;

namespace Flow.Diagrams.Components.Rendering;

/// <summary>
/// The renders one canvas owes while its diagram is settling. When the turn ends the runner performs them all inside
/// one render, so they reach the browser in one batch.
/// </summary>
internal sealed class RenderQueue : IDisposable
{
    private readonly BlazorDiagram _diagram;
    // Models can change on a thread other than the renderer's.
    private readonly object _gate = new();
    private List<Action> _pending = new();
    private HashSet<ComponentBase> _queued = new();

    public RenderQueue(BlazorDiagram diagram)
    {
        _diagram = diagram;
        diagram.Changes.Settled += OnSettled;
    }

    /// <summary>The mounted runner, set by the runner itself.</summary>
    public RenderQueueRunner? Runner { get; set; }

    /// <summary>
    /// Queues <paramref name="render"/>, once per <paramref name="component"/> and turn. Returns <c>false</c> when
    /// the caller must render itself: no runner is mounted or the diagram is not settling.
    /// </summary>
    public bool TryAdd(ComponentBase component, Action render, bool first = false)
    {
        if (Runner is null || !_diagram.Changes.IsSettling)
            return false;

        lock (_gate)
        {
            if (_queued.Add(component))
                _pending.Insert(first ? 0 : _pending.Count, render);
        }

        return true;
    }

    public void RenderAll()
    {
        List<Action> renders;
        lock (_gate)
        {
            renders = _pending;
            _pending = new();
            _queued = new();
        }

        foreach (var render in renders)
            render();
    }

    public void Dispose()
    {
        _diagram.Changes.Settled -= OnSettled;
        Runner = null;
        lock (_gate)
        {
            _pending = new();
            _queued = new();
        }
    }

    private void OnSettled()
    {
        lock (_gate)
        {
            if (_pending.Count == 0)
                return;
        }

        Runner?.Run();
    }
}
