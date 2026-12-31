using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Forms;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.JSInterop;
using System.Linq.Expressions;

namespace NTComponents.FuzzTests.Support;

/// <summary>Renders a form input once, so a fuzz target can call its parser for every input without rendering again.</summary>
internal static class RenderedInput {
    private static readonly HtmlRenderer _renderer = new(new ServiceCollection().AddSingleton<IJSRuntime, NoJSRuntime>().BuildServiceProvider(), NullLoggerFactory.Instance);

    public static TInput Create<TInput, TValue>(Dictionary<string, object?> parameters) where TInput : InputBase<TValue> {
        TValue? value = default;
        TInput? input = null;
        Expression<Func<TValue?>> valueExpression = () => value;
        RenderFragment fragment = builder => {
            builder.OpenComponent<TInput>(0);
            builder.AddMultipleAttributes(1, parameters!);
            builder.AddAttribute(2, "ValueExpression", valueExpression);
            builder.AddComponentReferenceCapture(3, component => input = (TInput)component);
            builder.CloseComponent();
        };

        _renderer.Dispatcher.InvokeAsync(() => _renderer.RenderComponentAsync<FragmentHost>(ParameterView.FromDictionary(new Dictionary<string, object?> { ["ChildContent"] = fragment }))).GetAwaiter().GetResult();
        return input!;
    }

    private sealed class FragmentHost : ComponentBase {
        [Parameter]
        public RenderFragment? ChildContent { get; set; }

        protected override void BuildRenderTree(Microsoft.AspNetCore.Components.Rendering.RenderTreeBuilder builder) => ChildContent!(builder);
    }
}
