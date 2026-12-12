using System.Collections.Immutable;
using Microsoft.CodeAnalysis;

namespace NTComponents.Analyzers.Tests;

public sealed class NTItemsViewRules_Tests {
    private const string Items = "builder.AddComponentParameter(1, \"Items\", Array.Empty<string>());";

    private static Task<ImmutableArray<Diagnostic>> AnalyzeListAsync(params string[] parameters) => AnalyzerHarness.AnalyzeBuildAsync($$"""
        builder.OpenComponent<NTListView<string>>(0);
        {{string.Join(Environment.NewLine, parameters)}}
        builder.CloseComponent();
        """);

    [Fact]
    public async Task Reports_Both_Sources() {
        var diagnostics = await AnalyzeListAsync(Items, "builder.AddComponentParameter(2, \"ItemsProvider\", new object());");

        Assert.Equal(["NTC1114"], diagnostics.Ids());
    }

    [Fact]
    public async Task DoesNotReport_A_Missing_Or_Null_Source() {
        var diagnostics = await AnalyzeListAsync("builder.AddComponentParameter(1, \"Items\", null);");

        Assert.Empty(diagnostics);
    }

    [Fact]
    public async Task Reports_Virtualized_Pagination() {
        var diagnostics = await AnalyzeListAsync(Items, "builder.AddComponentParameter(3, \"Virtualize\", true);", "builder.AddComponentParameter(4, \"ShowPagination\", true);");

        Assert.Equal(["NTC1115"], diagnostics.Ids());
    }

    [Theory]
    [InlineData("Single")]
    [InlineData("Multiple")]
    public async Task Reports_A_Selectable_List_Without_A_Label(string mode) {
        var diagnostics = await AnalyzeListAsync(Items, $"builder.AddComponentParameter(5, \"SelectionMode\", NTViewSelectionMode.{mode});");

        Assert.Equal(["NTC1116"], diagnostics.Ids());
    }

    [Fact]
    public async Task DoesNotReport_A_Labeled_Selectable_List_Or_A_Plain_List() {
        var labeled = await AnalyzeListAsync(Items, "builder.AddComponentParameter(5, \"SelectionMode\", NTViewSelectionMode.Single);", "builder.AddComponentParameter(6, \"AriaLabel\", \"Choose a color\");");
        var plain = await AnalyzeListAsync(Items);

        Assert.Empty(labeled);
        Assert.Empty(plain);
    }

    private static Task<ImmutableArray<Diagnostic>> AnalyzeItemContentAsync(params string[] parameters) => AnalyzerHarness.AnalyzeBuildAsync($$"""
        builder.OpenComponent<NTListItemContent>(0);
        {{string.Join(Environment.NewLine, parameters)}}
        builder.CloseComponent();
        """);

    private static Task<ImmutableArray<Diagnostic>> AnalyzeItemInListAsync(string listParameters, string itemParameter) => AnalyzerHarness.AnalyzeBuildAsync($$"""
        builder.OpenComponent<NTListView<string>>(0);
        builder.AddComponentParameter(1, "Items", Array.Empty<string>());
        builder.AddComponentParameter(2, "AriaLabel", "Choose one");
        {{listParameters}}
        builder.AddAttribute(5, "ChildContent", (RenderFragment<NTViewItemContext<string>>)(context => item => {
            item.OpenComponent<NTListItemContent>(6);
            item.AddComponentParameter(7, "Headline", context.Item);
            {{itemParameter}}
            item.CloseComponent();
        }));
        builder.CloseComponent();
        """);

    [Theory]
    [InlineData("\"\"")]
    [InlineData("\"  \"")]
    public async Task Reports_An_Empty_Headline(string headline) {
        var diagnostics = await AnalyzeItemContentAsync($"builder.AddComponentParameter(1, \"Headline\", {headline});");

        Assert.Equal(["NTC1117"], diagnostics.Ids());
    }

    [Fact]
    public async Task DoesNotReport_A_Headline_Or_A_Missing_One() {
        var named = await AnalyzeItemContentAsync("builder.AddComponentParameter(1, \"Headline\", \"Inbox\");");
        var bound = await AnalyzeItemContentAsync("builder.AddComponentParameter(1, \"Headline\", DateTime.Now.ToString());");
        var missing = await AnalyzeItemContentAsync();

        Assert.Empty(named);
        Assert.Empty(bound);
        Assert.Empty(missing);
    }

    [Theory]
    [InlineData("\"LeadingIcon\", MaterialIcon.Mail", "\"LeadingAvatar\", \"AB\"")]
    [InlineData("\"LeadingImage\", \"/a.png\"", "\"Leading\", (RenderFragment)(b => { })")]
    [InlineData("\"TrailingText\", \"2m\"", "\"TrailingIcon\", MaterialIcon.Mail")]
    [InlineData("\"TrailingIcon\", MaterialIcon.Mail", "\"Trailing\", (RenderFragment)(b => { })")]
    public async Task Reports_Two_Elements_In_One_Slot(string first, string second) {
        var diagnostics = await AnalyzeItemContentAsync(
            "builder.AddComponentParameter(1, \"Headline\", \"Inbox\");",
            $"builder.AddComponentParameter(2, {first});",
            $"builder.AddComponentParameter(3, {second});");

        Assert.Equal(["NTC1118"], diagnostics.Ids());
        Assert.StartsWith("NTListItemContent shows one", diagnostics.Single().GetMessage());
    }

    [Fact]
    public async Task Reports_Two_Leading_Elements_In_A_Card_Header() {
        var crowded = await AnalyzeComponentAsync("NTGridItemContent",
            "builder.AddComponentParameter(1, \"Headline\", \"Lake\");",
            "builder.AddComponentParameter(2, \"LeadingAvatar\", \"AB\");",
            "builder.AddComponentParameter(3, \"LeadingImage\", \"/a.png\");");
        var single = await AnalyzeComponentAsync("NTGridItemContent",
            "builder.AddComponentParameter(1, \"Headline\", \"Lake\");",
            "builder.AddComponentParameter(2, \"LeadingIcon\", MaterialIcon.Mail);",
            "builder.AddComponentParameter(3, \"LeadingAvatar\", \"\");");

        Assert.Equal(["NTC1118"], crowded.Ids());
        Assert.Equal("NTGridItemContent shows one leading element; set only one of LeadingIcon, LeadingAvatar, LeadingImage, Leading", crowded.Single().GetMessage());
        Assert.Empty(single);
    }

    [Fact]
    public async Task DoesNotReport_One_Element_Per_Slot_Or_A_Blank_Second_One() {
        var diagnostics = await AnalyzeItemContentAsync(
            "builder.AddComponentParameter(1, \"Headline\", \"Inbox\");",
            "builder.AddComponentParameter(2, \"LeadingIcon\", MaterialIcon.Mail);",
            "builder.AddComponentParameter(3, \"LeadingAvatar\", \"\");",
            "builder.AddComponentParameter(4, \"TrailingText\", \"2m\");",
            "builder.AddComponentParameter(5, \"TrailingIcon\", null);");

        Assert.Empty(diagnostics);
    }

    [Theory]
    [InlineData("Single")]
    [InlineData("Multiple")]
    public async Task Reports_Trailing_Content_In_A_Selectable_List(string mode) {
        var diagnostics = await AnalyzeItemInListAsync($"builder.AddComponentParameter(3, \"SelectionMode\", NTViewSelectionMode.{mode});", "item.AddComponentParameter(8, \"TrailingText\", \"2m\");");

        Assert.Equal(["NTC1119"], diagnostics.Ids());
        Assert.StartsWith("In a selectable NTListView", diagnostics.Single().GetMessage());
    }

    [Theory]
    [InlineData("builder.AddComponentParameter(3, \"SelectionMode\", NTViewSelectionMode.Multiple);", true)]
    [InlineData("builder.AddComponentParameter(3, \"SelectionMode\", NTViewSelectionMode.Single); builder.AddComponentParameter(4, \"ShowSelectionControl\", false);", false)]
    [InlineData("", false)]
    public async Task Reports_Trailing_Content_In_A_Selectable_Grid(string gridParameters, bool reported) {
        var diagnostics = await AnalyzerHarness.AnalyzeBuildAsync($$"""
            builder.OpenComponent<NTGridView<string>>(0);
            builder.AddComponentParameter(1, "Items", Array.Empty<string>());
            builder.AddComponentParameter(2, "AriaLabel", "Choose photos");
            {{gridParameters}}
            builder.AddAttribute(5, "ChildContent", (RenderFragment<NTViewItemContext<string>>)(context => item => {
                item.OpenComponent<NTGridItemContent>(6);
                item.AddComponentParameter(7, "Headline", context.Item);
                item.AddComponentParameter(8, "Trailing", (RenderFragment)(b => { }));
                item.CloseComponent();
            }));
            builder.CloseComponent();
            """);

        if (reported) {
            Assert.Equal(["NTC1119"], diagnostics.Ids());
            Assert.Equal("In a selectable NTGridView the selection control takes the trailing slot; remove Trailing or set the NTGridView's ShowSelectionControl to false", diagnostics.Single().GetMessage());
        }
        else {
            Assert.Empty(diagnostics);
        }
    }

    [Theory]
    [InlineData("builder.AddComponentParameter(3, \"SelectionMode\", NTViewSelectionMode.Single); builder.AddComponentParameter(4, \"ShowSelectionControl\", false);")]
    [InlineData("builder.AddComponentParameter(3, \"SelectionMode\", NTViewSelectionMode.None);")]
    [InlineData("")]
    public async Task DoesNotReport_Trailing_Content_Without_A_Selection_Control(string listParameters) {
        var diagnostics = await AnalyzeItemInListAsync(listParameters, "item.AddComponentParameter(8, \"TrailingText\", \"2m\");");

        Assert.Empty(diagnostics);
    }

    private static Task<ImmutableArray<Diagnostic>> AnalyzeComponentAsync(string component, params string[] parameters) => AnalyzerHarness.AnalyzeBuildAsync($$"""
        builder.OpenComponent<{{component}}>(0);
        {{string.Join(Environment.NewLine, parameters)}}
        builder.CloseComponent();
        """);

    [Fact]
    public async Task Reports_Both_Sources_And_A_Missing_Label_On_A_Grid() {
        var sources = await AnalyzeComponentAsync("NTGridView<string>", Items, "builder.AddComponentParameter(2, \"ItemsProvider\", new object());");
        var unlabeled = await AnalyzeComponentAsync("NTGridView<string>", Items, "builder.AddComponentParameter(5, \"SelectionMode\", NTViewSelectionMode.Multiple);");

        Assert.Equal(["NTC1114"], sources.Ids());
        Assert.Contains("NTGridView", sources.Single().GetMessage());
        Assert.Equal(["NTC1116"], unlabeled.Ids());
    }

    [Fact]
    public async Task DoesNotReport_A_Labeled_Selectable_Grid() {
        var diagnostics = await AnalyzeComponentAsync("NTGridView<string>", Items, "builder.AddComponentParameter(5, \"SelectionMode\", NTViewSelectionMode.Single);", "builder.AddComponentParameter(6, \"AriaLabel\", \"Choose photos\");");

        Assert.Empty(diagnostics);
    }

    [Fact]
    public async Task Reports_An_Empty_Card_Headline() {
        var diagnostics = await AnalyzeComponentAsync("NTGridItemContent", "builder.AddComponentParameter(1, \"Headline\", \" \");");

        Assert.Equal(["NTC1117"], diagnostics.Ids());
        Assert.Contains("card", diagnostics.Single().GetMessage());
    }

    [Fact]
    public async Task Reports_Image_And_Media_Together() {
        var diagnostics = await AnalyzeComponentAsync("NTGridItemContent",
            "builder.AddComponentParameter(1, \"Headline\", \"Lake\");",
            "builder.AddComponentParameter(2, \"Image\", \"/lake.jpg\");",
            "builder.AddComponentParameter(3, \"Media\", (RenderFragment)(b => { }));");

        Assert.Equal(["NTC1120"], diagnostics.Ids());
    }

    [Fact]
    public async Task DoesNotReport_One_Media_Element_Or_A_Blank_Image() {
        var image = await AnalyzeComponentAsync("NTGridItemContent", "builder.AddComponentParameter(1, \"Headline\", \"Lake\");", "builder.AddComponentParameter(2, \"Image\", \"/lake.jpg\");");
        var blank = await AnalyzeComponentAsync("NTGridItemContent",
            "builder.AddComponentParameter(1, \"Headline\", \"Lake\");",
            "builder.AddComponentParameter(2, \"Image\", \"\");",
            "builder.AddComponentParameter(3, \"Media\", (RenderFragment)(b => { }));");

        Assert.Empty(image);
        Assert.Empty(blank);
    }
}
