using Microsoft.AspNetCore.Components;

namespace NTComponents.Tests.GridView;

public class NTGridItemContent_Tests : BunitContext {
    [Fact]
    public void Slots_RenderMediaTextAndActionsInOrder() {
        RenderFragment actions = builder => builder.AddMarkupContent(0, "<button>Share</button>");
        var cut = Render<NTGridItemContent>(p => p
            .Add(c => c.Headline, "Lake")
            .Add(c => c.Subhead, "North coast")
            .Add(c => c.SupportingText, "Clear water")
            .Add(c => c.Image, "/lake.jpg")
            .Add(c => c.Actions, actions));

        var root = cut.Find("div.nt-grid-item-content");
        root.Children.Select(child => child.ClassName).Should().Equal("nt-grid-item-image", "nt-grid-item-text", "nt-grid-item-actions");
        cut.Find(".nt-grid-item-text").Children.Select(child => child.ClassName).Should().Equal("nt-grid-item-titles", "nt-grid-item-supporting nt-grid-item-supporting-lines-2");
        cut.FindAll(".nt-grid-item-header").Should().BeEmpty("without a thumbnail the media opens the card and the headline follows it");
        root.ClassList.Should().NotContain("nt-grid-item-content-media-end");
        var image = cut.Find("img.nt-grid-item-image");
        image.GetAttribute("src").Should().Be("/lake.jpg");
        image.GetAttribute("alt").Should().BeEmpty();
        cut.Find(".nt-grid-item-headline").TextContent.Should().Be("Lake");
        cut.Find(".nt-grid-item-subhead").TextContent.Should().Be("North coast");
        cut.Find(".nt-grid-item-actions button").TextContent.Should().Be("Share");
        cut.FindAll(".nt-grid-item-selection-control").Should().BeEmpty("only a selectable NTGridView adds the selection control");
    }

    [Theory]
    [InlineData(1, "nt-grid-item-supporting nt-grid-item-supporting-lines-1")]
    [InlineData(2, "nt-grid-item-supporting nt-grid-item-supporting-lines-2")]
    [InlineData(9, "nt-grid-item-supporting nt-grid-item-supporting-lines-3")]
    [InlineData(0, "nt-grid-item-supporting nt-grid-item-supporting-lines-1")]
    public void SupportingTextMaxLines_ClampsBetweenOneAndThree(int maxLines, string expectedClass) {
        var cut = Render<NTGridItemContent>(p => p.Add(c => c.Headline, "Lake").Add(c => c.SupportingText, "Text").Add(c => c.SupportingTextMaxLines, maxLines));

        cut.Find(".nt-grid-item-supporting").ClassName.Should().Be(expectedClass);
    }

    [Fact]
    public void BlankOptionalSlots_RenderNothing() {
        var cut = Render<NTGridItemContent>(p => p.Add(c => c.Headline, "Lake").Add(c => c.Subhead, " ").Add(c => c.Image, ""));

        cut.Find("div.nt-grid-item-content").Children.Select(child => child.ClassName).Should().Equal("nt-grid-item-text");
        cut.FindAll(".nt-grid-item-subhead").Should().BeEmpty();
    }

    [Fact]
    public void Thumbnail_OpensTheCardWithAHeaderAboveTheMedia() {
        RenderFragment actions = builder => builder.AddMarkupContent(0, "<button>Save</button>");
        var cut = Render<NTGridItemContent>(p => p
            .Add(c => c.Headline, "Lake")
            .Add(c => c.Subhead, "North coast")
            .Add(c => c.SupportingText, "Clear water")
            .Add(c => c.LeadingAvatar, "NC")
            .Add(c => c.Image, "/lake.jpg")
            .Add(c => c.Actions, actions));

        cut.Find("div.nt-grid-item-content").Children.Select(child => child.ClassName).Should().Equal("nt-grid-item-header", "nt-grid-item-image", "nt-grid-item-text", "nt-grid-item-actions");
        cut.Find(".nt-grid-item-header").Children.Select(child => child.ClassName).Should().Equal("nt-grid-item-leading", "nt-grid-item-titles");
        var avatar = cut.Find(".nt-grid-item-leading > .nt-grid-item-avatar");
        avatar.TextContent.Should().Be("NC");
        avatar.GetAttribute("aria-hidden").Should().Be("true");
        cut.Find(".nt-grid-item-titles").Children.Select(child => child.ClassName).Should().Equal("nt-grid-item-headline", "nt-grid-item-subhead");
        cut.Find(".nt-grid-item-text").Children.Select(child => child.ClassName).Should().Equal("nt-grid-item-supporting nt-grid-item-supporting-lines-2");
    }

    [Fact]
    public void Thumbnail_WithoutSupportingContent_LeavesOutTheTextBlock() {
        var cut = Render<NTGridItemContent>(p => p.Add(c => c.Headline, "Lake").Add(c => c.LeadingAvatar, "NC"));
        var photo = Render<NTGridItemContent>(p => p.Add(c => c.Headline, "Lake").Add(c => c.LeadingAvatar, "NC").Add(c => c.Image, "/lake.jpg"));

        cut.Find("div.nt-grid-item-content").Children.Select(child => child.ClassName).Should().Equal("nt-grid-item-header");
        cut.Find("div.nt-grid-item-content").ClassList.Should().NotContain("nt-grid-item-content-media-end");
        photo.Find("div.nt-grid-item-content").ClassList.Should().Contain("nt-grid-item-content-media-end", "media that ends the card runs to its bottom edge");
    }

    [Fact]
    public void Header_RendersEachLeadingKind() {
        RenderFragment logo = builder => builder.AddMarkupContent(0, "<b class=\"logo\">L</b>");

        var icon = Render<NTGridItemContent>(p => p.Add(c => c.Headline, "Lake").Add(c => c.LeadingIcon, MaterialIcon.Water));
        var image = Render<NTGridItemContent>(p => p.Add(c => c.Headline, "Lake").Add(c => c.LeadingImage, "/me.png"));
        var custom = Render<NTGridItemContent>(p => p.Add(c => c.Headline, "Lake").Add(c => c.Leading, logo));
        var none = Render<NTGridItemContent>(p => p.Add(c => c.Headline, "Lake").Add(c => c.LeadingAvatar, " "));

        icon.Find(".nt-grid-item-leading").TextContent.Should().Contain("water");
        var avatarImage = image.Find(".nt-grid-item-leading > img.nt-grid-item-avatar-image");
        avatarImage.GetAttribute("src").Should().Be("/me.png");
        avatarImage.GetAttribute("alt").Should().BeEmpty();
        custom.Find(".nt-grid-item-leading > .logo").TextContent.Should().Be("L");
        none.FindAll(".nt-grid-item-leading").Should().BeEmpty();
    }

    [Fact]
    public void Trailing_EndsTheHeaderOrTheHeadlineRow() {
        RenderFragment trailing = builder => builder.AddMarkupContent(0, "<button class=\"more\">More</button>");
        var header = Render<NTGridItemContent>(p => p.Add(c => c.Headline, "Lake").Add(c => c.LeadingAvatar, "NC").Add(c => c.Trailing, trailing));
        var plain = Render<NTGridItemContent>(p => p.Add(c => c.Headline, "Lake").Add(c => c.SupportingText, "Clear water").Add(c => c.Trailing, trailing));

        header.Find(".nt-grid-item-header").Children.Select(child => child.ClassName).Should().Equal("nt-grid-item-leading", "nt-grid-item-titles", "nt-grid-item-trailing");
        header.Find(".nt-grid-item-trailing > button.more").TextContent.Should().Be("More");
        plain.Find(".nt-grid-item-text").Children.Select(child => child.ClassName).Should().Equal("nt-grid-item-title-row", "nt-grid-item-supporting nt-grid-item-supporting-lines-2");
        plain.Find(".nt-grid-item-title-row").Children.Select(child => child.ClassName).Should().Equal("nt-grid-item-titles", "nt-grid-item-trailing");
    }

    [Fact]
    public void Trailing_InASelectableGrid_Throws() {
        RenderFragment trailing = builder => builder.AddMarkupContent(0, "<button>More</button>");

        var render = () => Render<CascadingValue<NTViewItemSelection>>(p => p
            .Add(c => c.Value, new NTViewItemSelection(Multiple: true, Selected: false))
            .AddChildContent<NTGridItemContent>(card => card.Add(c => c.Headline, "Lake").Add(c => c.Trailing, trailing)));

        render.Should().Throw<InvalidOperationException>().WithMessage("*selection control*ShowSelectionControl*");
    }

    [Fact]
    public void TwoLeadingElements_Throw() {
        var render = () => Render<NTGridItemContent>(p => p.Add(c => c.Headline, "Lake").Add(c => c.LeadingAvatar, "NC").Add(c => c.LeadingImage, "/me.png"));

        render.Should().Throw<InvalidOperationException>().WithMessage("*one leading element*");
    }

    [Fact]
    public void ImageAndMediaTogether_Throw() {
        RenderFragment media = builder => builder.AddContent(0, "video");

        var render = () => Render<NTGridItemContent>(p => p.Add(c => c.Headline, "Lake").Add(c => c.Image, "/lake.jpg").Add(c => c.Media, media));

        render.Should().Throw<InvalidOperationException>().WithMessage("*one media element*");
    }
}
