using Flow.Diagrams.Components.Rendering;
using System;
using System.Text;
using Flow.Diagrams.Core.Geometry;
using Flow.Diagrams.Core.Models;
using Flow.Diagrams.Core.Models.Base;
using Flow.Diagrams.Extensions;
using Flow.Diagrams.Models;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Rendering;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.JSInterop;

namespace Flow.Diagrams.Components.Renderers;

/// <summary>
/// Draws one group: a wrapper element (<c>g</c> for an <see cref="Models.SvgGroupModel"/>, <c>div</c> otherwise) holding the widget
/// registered for the group's type, or <see cref="DefaultGroupWidget"/>. It forwards pointer events to the diagram, and
/// re-initializes the group's ports and links whenever the group's size changes. Renders nothing while the group is invisible.
/// </summary>
public class GroupRenderer : ComponentBase, IDisposable
{
    private bool _isSvg;
    private Size? _lastSize;
    private bool _shouldRender;

    /// <summary>The diagram this component belongs to; supplied as a cascading value.</summary>
    [CascadingParameter] public BlazorDiagram BlazorDiagram { get; set; } = null!;

    /// <summary>The group to draw; required.</summary>
    [Parameter] public GroupModel Group { get; set; } = null!;

    [CascadingParameter] private RenderQueue? Renders { get; set; }

    /// <inheritdoc />
    public void Dispose()
    {
        Group.Changed -= OnGroupChanged;
        Group.VisibilityChanged -= OnGroupChanged;
    }

    /// <inheritdoc />
    protected override void OnInitialized()
    {
        Group.Changed += OnGroupChanged;
        Group.VisibilityChanged += OnGroupChanged;
    }

    /// <inheritdoc />
    protected override void OnParametersSet()
    {
        base.OnParametersSet();

        _isSvg = Group is SvgGroupModel;
    }

    /// <summary>Renders only after the group or its visibility changed; any other cause of a render pass is skipped.</summary>
    protected override bool ShouldRender() => _shouldRender;

    /// <summary>When the group's size differs from the last one seen, re-initializes its ports and refreshes its links.</summary>
    protected override void OnAfterRender(bool firstRender)
    {
        try
        {
            if (Size.Zero.Equals(Group.Size))
                return;

            // Update the port positions (and links) when the size of the group changes
            // This will save us some JS trips as well as useless rerenders

            if (_lastSize == null || !_lastSize.Equals(Group.Size))
            {
                Group.ReinitializePorts();
                _lastSize = Group.Size;
            }
        }
        catch (Exception ex) when (ex is JSDisconnectedException || ex is OperationCanceledException)
        {
            // This exception is expected when the user navigates away from the page
            // and the component is disposed. It can be ignored
        }
    }

    private void OnGroupChanged(Model model, ModelChanges changes) => OnGroupChanged(model);

    private void OnGroupChanged(Model _)
    {
        _shouldRender = true;
        RequestRender();
    }

    private void RequestRender()
    {
        if (Renders?.TryAdd(this, StateHasChanged) != true)
            InvokeAsync(StateHasChanged);
    }

    private static string GenerateStyle(double top, double left, double width, double height)
    {
        return FormattableString.Invariant($"top: {top}px; left: {left}px; width: {width}px; height: {height}px");
    }

    /// <inheritdoc />
    protected override void BuildRenderTree(RenderTreeBuilder builder)
    {
        // Cleared here, not in ShouldRender: Blazor skips ShouldRender while a render is already queued.
        _shouldRender = false;

        if (!Group.Visible)
            return;
        
        var componentType = BlazorDiagram.GetComponent(Group) ?? typeof(DefaultGroupWidget);
        var classes = new StringBuilder("diagram-group")
            .AppendIf(" locked", Group.Locked)
            .AppendIf(" selected", Group.Selected)
            .AppendIf(" default", componentType == typeof(DefaultGroupWidget))
            .AppendIf(" " + Group.CssClass, !string.IsNullOrWhiteSpace(Group.CssClass));

        builder.OpenElement(0, _isSvg ? "g" : "div");
        builder.AddAttribute(1, "class", classes.ToString());
        builder.AddAttribute(2, "data-group-id", Group.Id);

        if (_isSvg)
            builder.AddAttribute(3, "transform",
                FormattableString.Invariant($"translate({Group.Position.X} {Group.Position.Y})"));
        else
            builder.AddAttribute(3, "style",
                GenerateStyle(Group.Position.Y, Group.Position.X, Group.Size!.Width, Group.Size.Height));

        builder.AddAttribute(4, "onpointerdown", EventCallback.Factory.Create<PointerEventArgs>(this, OnPointerDown));
        builder.AddEventStopPropagationAttribute(5, "onpointerdown", true);
        builder.AddAttribute(6, "onpointerup", EventCallback.Factory.Create<PointerEventArgs>(this, OnPointerUp));
        builder.AddEventStopPropagationAttribute(7, "onpointerup", true);
        builder.AddAttribute(8, "onmouseenter", EventCallback.Factory.Create<MouseEventArgs>(this, OnMouseEnter));
        builder.AddAttribute(9, "onmouseleave", EventCallback.Factory.Create<MouseEventArgs>(this, OnMouseLeave));

        if (_isSvg)
        {
            builder.OpenElement(10, "rect");
            builder.AddAttribute(11, "width", Group.Size!.Width);
            builder.AddAttribute(12, "height", Group.Size.Height);
            builder.AddAttribute(13, "fill", "none");
            builder.CloseElement();
        }

        builder.OpenComponent(14, componentType);
        builder.AddAttribute(15, "Group", Group);
        builder.CloseComponent();
        builder.CloseElement();
    }

    private void OnPointerDown(PointerEventArgs e)
    {
        BlazorDiagram.TriggerPointerDown(Group, e.ToCore());
    }

    private void OnPointerUp(PointerEventArgs e)
    {
        BlazorDiagram.TriggerPointerUp(Group, e.ToCore());
    }

    private void OnMouseEnter(MouseEventArgs e)
    {
        BlazorDiagram.TriggerPointerEnter(Group, e.ToCore());
    }

    private void OnMouseLeave(MouseEventArgs e)
    {
        BlazorDiagram.TriggerPointerLeave(Group, e.ToCore());
    }
}