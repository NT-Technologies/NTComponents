using Microsoft.CodeAnalysis;

namespace NTComponents.Analyzers;

/// <summary>
/// Rules for NTListView, NTGridView, and their item content components, mirroring the checks the components throw for, the listbox
/// labeling requirement, and the Material 3 headline requirement.
/// </summary>
internal static class NTItemsViewRules {
    private static readonly string[] _leadingParameters = ["LeadingIcon", "LeadingAvatar", "LeadingImage", "Leading"];
    private static readonly string[] _trailingParameters = ["TrailingText", "TrailingIcon", "Trailing"];

    public static readonly DiagnosticDescriptor DuplicateSource = new(
        "NTC1114",
        "NTListView and NTGridView take one item source",
        "{0} requires either Items or ItemsProvider, not both",
        RuleCategory.Usage,
        DiagnosticSeverity.Warning,
        isEnabledByDefault: true,
        helpLinkUri: RuleCategory.HelpUri + "#ntc1114");

    public static readonly DiagnosticDescriptor VirtualizedPagination = new(
        "NTC1115",
        "NTListView cannot combine virtualization and pagination",
        "NTListView does not support using Virtualize and ShowPagination together",
        RuleCategory.Usage,
        DiagnosticSeverity.Warning,
        isEnabledByDefault: true,
        helpLinkUri: RuleCategory.HelpUri + "#ntc1115");

    public static readonly DiagnosticDescriptor SelectableWithoutLabel = new(
        "NTC1116",
        "A selectable NTListView or NTGridView needs an AriaLabel",
        "A selectable {0} renders a listbox, which needs an AriaLabel that describes the selection",
        RuleCategory.Accessibility,
        DiagnosticSeverity.Info,
        isEnabledByDefault: true,
        helpLinkUri: RuleCategory.HelpUri + "#ntc1116");

    public static readonly DiagnosticDescriptor EmptyHeadline = new(
        "NTC1117",
        "List and grid item content needs headline text",
        "Material 3 requires a headline on every {1}; give {0} a non-empty Headline",
        RuleCategory.Accessibility,
        DiagnosticSeverity.Warning,
        isEnabledByDefault: true,
        helpLinkUri: RuleCategory.HelpUri + "#ntc1117");

    public static readonly DiagnosticDescriptor CrowdedSlot = new(
        "NTC1118",
        "Item content shows one element per slot",
        "{0} shows one {1} element; set only one of {2}",
        RuleCategory.Usage,
        DiagnosticSeverity.Warning,
        isEnabledByDefault: true,
        helpLinkUri: RuleCategory.HelpUri + "#ntc1118");

    public static readonly DiagnosticDescriptor TrailingInSelectableList = new(
        "NTC1119",
        "A selectable view uses the trailing slot for its selection control",
        "In a selectable {0} the selection control takes the trailing slot; remove {1} or set the {0}'s ShowSelectionControl to false",
        RuleCategory.Usage,
        DiagnosticSeverity.Warning,
        isEnabledByDefault: true,
        helpLinkUri: RuleCategory.HelpUri + "#ntc1119");

    public static readonly DiagnosticDescriptor CrowdedMedia = new(
        "NTC1120",
        "NTGridItemContent shows one media element",
        "NTGridItemContent shows one media element; set Image or Media, not both",
        RuleCategory.Usage,
        DiagnosticSeverity.Warning,
        isEnabledByDefault: true,
        helpLinkUri: RuleCategory.HelpUri + "#ntc1120");

    public static void Register(ComponentRuleRegistry registry) {
        registry.Describe(DuplicateSource, VirtualizedPagination, SelectableWithoutLabel, EmptyHeadline, CrowdedSlot, TrailingInSelectableList, CrowdedMedia);
        registry.On("NTComponents.NTListView`1", context => AnalyzeView(context, "NTListView"));
        registry.On("NTComponents.NTGridView`1", context => AnalyzeView(context, "NTGridView"));
        registry.On("NTComponents.NTListItemContent", AnalyzeItemContent);
        registry.On("NTComponents.NTGridItemContent", AnalyzeGridItemContent);
    }

    private static void AnalyzeView(ComponentContext context, string component) {
        var frame = context.Frame;
        if (frame.HasNonNull("Items") && frame.HasNonNull("ItemsProvider")) {
            context.Report(DuplicateSource, frame.LocationOf("ItemsProvider"), component);
        }

        if (frame.GetBool("Virtualize") == true && frame.GetBool("ShowPagination") == true) {
            context.Report(VirtualizedPagination, frame.LocationOf("ShowPagination"));
        }

        if (frame.GetEnumName("SelectionMode", "None") is "Single" or "Multiple" && frame.GetStringState("AriaLabel") == StringState.Empty) {
            context.Report(SelectableWithoutLabel, frame.LocationOf("SelectionMode"), component);
        }
    }

    private static void AnalyzeItemContent(ComponentContext context) {
        var frame = context.Frame;
        ReportEmptyHeadline(context, "NTListItemContent", "list item");

        ReportCrowdedSlot(context, "NTListItemContent", "leading", _leadingParameters);
        ReportCrowdedSlot(context, "NTListItemContent", "trailing", _trailingParameters);

        ReportTrailingInSelectableView(context, _trailingParameters.FirstOrDefault(name => IsSet(frame, name)), "NTComponents.NTListView`1", "NTListView");
    }

    private static void AnalyzeGridItemContent(ComponentContext context) {
        ReportEmptyHeadline(context, "NTGridItemContent", "card");
        ReportCrowdedSlot(context, "NTGridItemContent", "leading", _leadingParameters);
        ReportTrailingInSelectableView(context, context.Frame.HasNonNull("Trailing") ? "Trailing" : null, "NTComponents.NTGridView`1", "NTGridView");
        if (IsSet(context.Frame, "Image") && context.Frame.HasNonNull("Media")) {
            context.Report(CrowdedMedia, context.Frame.LocationOf("Media"));
        }
    }

    // Headline is EditorRequired, so leaving it out is already a Razor warning; this catches an empty or blank literal.
    private static void ReportEmptyHeadline(ComponentContext context, string component, string item) {
        if (context.Frame.Has("Headline") && context.Frame.GetStringState("Headline") == StringState.Empty) {
            context.Report(EmptyHeadline, context.Frame.LocationOf("Headline"), component, item);
        }
    }

    private static void ReportTrailingInSelectableView(ComponentContext context, string? trailing, string viewMetadataName, string view) {
        var frame = context.Frame;
        var owner = trailing is null ? null : frame.Ancestors().FirstOrDefault(ancestor => ancestor.MetadataName == viewMetadataName);
        if (owner is not null
            && owner.GetEnumName("SelectionMode", "None") is "Single" or "Multiple"
            && owner.GetBool("ShowSelectionControl", defaultValue: true) == true) {
            context.Report(TrailingInSelectableList, frame.LocationOf(trailing!), view, trailing!);
        }
    }

    private static void ReportCrowdedSlot(ComponentContext context, string component, string slot, string[] parameters) {
        var set = parameters.Where(name => IsSet(context.Frame, name)).ToArray();
        if (set.Length > 1) {
            context.Report(CrowdedSlot, context.Frame.LocationOf(set[1]), component, slot, string.Join(", ", parameters));
        }
    }

    // A blank string literal renders nothing, so it doesn't fill the slot; any other non-null value might.
    private static bool IsSet(ComponentFrame frame, string name) => frame.HasNonNull(name) && frame.GetStringState(name) != StringState.Empty;
}
