using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Forms;

namespace NTComponents.PropertyTests.Support;

/// <summary>A model with one property, and a form component rendered with it bound both ways.</summary>
internal sealed class BoundField<TComponent, TValue> : IDisposable where TComponent : InputBase<TValue> {
    private readonly BunitContext _context = new();

    public BoundField(TValue value, Action<ComponentParameterCollectionBuilder<TComponent>>? configure = null) {
        Value = value;
        _context.JSInterop.Mode = JSRuntimeMode.Loose;
        _context.SetRendererInfo(new RendererInfo("Server", true));
        Cut = _context.Render<TComponent>(parameters => {
            parameters
                .Add(component => component.Value, Value)
                .Add(component => component.ValueChanged, EventCallback.Factory.Create<TValue>(this, changed => Value = changed))
                .Add(component => component.ValueExpression, () => Value);
            configure?.Invoke(parameters);
        });
    }

    public IRenderedComponent<TComponent> Cut { get; }

    public TValue Value { get; private set; }

    public void Dispose() => _context.Dispose();
}
