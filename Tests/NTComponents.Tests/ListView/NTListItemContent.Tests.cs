using Microsoft.AspNetCore.Components;

namespace NTComponents.Tests.ListView;

public class NTListItemContent_Tests : BunitContext {
    [Theory]
    [InlineData(null, null, 1, false, false, "nt-list-item-supporting")]
    [InlineData(null, "Support", 1, true, false, "nt-list-item-supporting")]
    [InlineData("Over", null, 1, true, false, null)]
    [InlineData("Over", "Support", 1, false, true, "nt-list-item-supporting")]
    [InlineData(null, "Support", 2, false, true, "nt-list-item-supporting nt-list-item-supporting-lines-2")]
    [InlineData(null, "Support", 3, false, true, "nt-list-item-supporting nt-list-item-supporting-lines-3")]
    [InlineData(null, "Support", 9, false, true, "nt-list-item-supporting nt-list-item-supporting-lines-3")]
    [InlineData("Over", "Support", 3, false, true, "nt-list-item-supporting nt-list-item-supporting-lines-3")]
    [InlineData(null, "Support", 0, true, false, "nt-list-item-supporting")]
    [InlineData("  ", "  ", 3, false, false, null)]
    public void LineCount_DrivesHeightClassesAndSupportingClamp(string? overline, string? supporting, int maxLines, bool twoLine, bool threeLine, string? supportingClass) {
        var cut = Render<NTListItemContent>(p => p
            .Add(c => c.Headline, "Head")
            .Add(c => c.Overline, overline)
            .Add(c => c.SupportingText, supporting)
            .Add(c => c.SupportingTextMaxLines, maxLines));

        var root = cut.Find("div.nt-list-item-content");
        root.ClassList.Contains("nt-list-item-content-two-line").Should().Be(twoLine);
        root.ClassList.Contains("nt-list-item-content-three-line").Should().Be(threeLine);
        cut.Find(".nt-list-item-headline").TextContent.Should().Be("Head");
        cut.FindAll(".nt-list-item-supporting").SingleOrDefault()?.ClassName.Should().Be(supportingClass);
        if (supportingClass is null) {
            cut.FindAll(".nt-list-item-supporting").Should().BeEmpty();
        }
    }

    [Fact]
    public void WithoutSlots_RendersNeitherLeadingNorTrailingContainers() {
        var cut = Render<NTListItemContent>(p => p.Add(c => c.Headline, "Head"));

        cut.FindAll(".nt-list-item-leading").Should().BeEmpty();
        cut.FindAll(".nt-list-item-trailing").Should().BeEmpty();
    }

    [Fact]
    public void Slots_RenderTheLeadingAvatarAndTrailingText() {
        var cut = Render<NTListItemContent>(p => p
            .Add(c => c.Headline, "Head")
            .Add(c => c.LeadingAvatar, "AB")
            .Add(c => c.TrailingText, "$5"));

        cut.Find(".nt-list-item-leading .nt-list-item-avatar").TextContent.Should().Be("AB");
        cut.Find(".nt-list-item-trailing .nt-list-item-trailing-text").TextContent.Should().Be("$5");
        cut.FindAll(".nt-list-view-selection-control").Should().BeEmpty("only a selectable NTListView adds the selection control");
    }

    [Fact]
    public void Slots_RenderADecorativeLeadingImage() {
        var cut = Render<NTListItemContent>(p => p.Add(c => c.Headline, "Head").Add(c => c.LeadingImage, "/a.png"));

        var image = cut.Find(".nt-list-item-leading img");
        image.GetAttribute("src").Should().Be("/a.png");
        image.GetAttribute("alt").Should().BeEmpty();
    }

    [Theory]
    [InlineData("LeadingIcon", "LeadingAvatar")]
    [InlineData("LeadingImage", "Leading")]
    [InlineData("TrailingText", "TrailingIcon")]
    [InlineData("TrailingIcon", "Trailing")]
    public void TwoElementsInOneSlot_Throw(string first, string second) {
        var render = () => Render<NTListItemContent>(p => {
            p.Add(c => c.Headline, "Head");
            Set(p, first);
            Set(p, second);
        });

        render.Should().Throw<InvalidOperationException>().WithMessage("*shows one*");
    }

    [Fact]
    public void BlankTextDoesNotFillASlot() {
        var cut = Render<NTListItemContent>(p => p
            .Add(c => c.Headline, "Head")
            .Add(c => c.LeadingIcon, MaterialIcon.Mail)
            .Add(c => c.LeadingAvatar, " ")
            .Add(c => c.TrailingText, "")
            .Add(c => c.TrailingIcon, MaterialIcon.Lock));

        cut.Find(".nt-list-item-leading").Children.Should().ContainSingle();
        cut.Find(".nt-list-item-trailing").TextContent.Trim().Should().Be("lock");
    }

    private static void Set(ComponentParameterCollectionBuilder<NTListItemContent> parameters, string name) {
        RenderFragment fragment = builder => builder.AddContent(0, name);
        _ = name switch {
            "LeadingIcon" => parameters.Add(c => c.LeadingIcon, MaterialIcon.Mail),
            "LeadingAvatar" => parameters.Add(c => c.LeadingAvatar, "AB"),
            "LeadingImage" => parameters.Add(c => c.LeadingImage, "/a.png"),
            "Leading" => parameters.Add(c => c.Leading, fragment),
            "TrailingText" => parameters.Add(c => c.TrailingText, "$5"),
            "TrailingIcon" => parameters.Add(c => c.TrailingIcon, MaterialIcon.Lock),
            "Trailing" => parameters.Add(c => c.Trailing, fragment),
            _ => throw new ArgumentOutOfRangeException(nameof(name))
        };
    }
}
