using Microsoft.VisualStudio.TestTools.UnitTesting;
using Wallflow.Core;

namespace Wallflow.Core.Tests;

[TestClass]
public sealed class MonitorTopologyFooterTests
{
    private const double FooterHeight = 42; // 24px label plus up to 18px of monitor chrome.

    [TestMethod]
    public void Two_stacked_monitor_cards_keep_both_names_clear()
    {
        AssertCardsFit(Arrange(Item("top", 0, 0), Item("bottom", 0, 1080)));
    }

    [TestMethod]
    public void Stack_beside_a_tall_monitor_keeps_labels_out_of_the_lower_screen()
    {
        AssertCardsFit(Arrange(Item("top", 0, 0), Item("bottom", 0, 1080),
            Item("tall", 1920, 0, 1920, 2160)));
    }

    [TestMethod]
    public void Three_stacked_cards_can_expand_the_canvas_without_shrinking_the_labels()
    {
        var result = Arrange(Item("top", 0, 0), Item("middle", 0, 1080), Item("bottom", 0, 2160));

        AssertCardsFit(result);
        Assert.IsTrue(result.ContentHeight + 16 > 181);
        Assert.IsTrue(result.Placements.All(item => item.Height >= 80 - 1e-7));
    }

    [TestMethod]
    public void Ordinary_three_monitor_row_retains_its_existing_positions_and_sizes()
    {
        var items = new[] { Item("left", 0, 0), Item("middle", 1920, 0), Item("right", 3840, 0) };
        var previous = MonitorTopologyLayout.Calculate(items, 500, 139, 8, 16);
        var result = Arrange(items);

        AssertCardsFit(result);
        for (var index = 0; index < items.Length; index++)
        {
            Assert.AreEqual(previous.Placements[index].X, result.Placements[index].X, 1e-7);
            Assert.AreEqual(previous.Placements[index].Y, result.Placements[index].Y, 1e-7);
            Assert.AreEqual(previous.Placements[index].Width, result.Placements[index].Width, 1e-7);
            Assert.AreEqual(previous.Placements[index].Height, result.Placements[index].Height, 1e-7);
        }
    }

    [TestMethod]
    public void Hidden_names_remove_label_spacing_without_shrinking_monitor_images()
    {
        var items = new[] { Item("top", 0, 0), Item("bottom", 0, 1080) };
        var shown = Arrange(items);
        var hidden = MonitorTopologyLayout.CalculateWithFooters(items, 500, 181, 8, 16, 18);

        AssertCardsFit(hidden, 18);
        Assert.AreEqual(48, shown.ContentHeight - hidden.ContentHeight, 1e-7);
        for (var index = 0; index < items.Length; index++)
        {
            Assert.AreEqual(shown.Placements[index].Width, hidden.Placements[index].Width, 1e-7);
            Assert.AreEqual(shown.Placements[index].Height, hidden.Placements[index].Height, 1e-7);
        }
    }

    private static MonitorTopologyResult Arrange(params MonitorTopologyItem[] items)
        => MonitorTopologyLayout.CalculateWithFooters(items, 500, 181, 8, 16, FooterHeight);

    private static MonitorTopologyItem Item(string key, double x, double y, double width = 1920, double height = 1080)
        => new(key, x, y, width, height,
            new(DisplayShellStyle.StandardFlat, DisplayOrientation.Landscape, width / height, null,
                PhysicalSizeConfidence.Unavailable, DisplayStyleSource.Automatic, null, false));

    private static void AssertCardsFit(MonitorTopologyResult result, double footerHeight = FooterHeight)
    {
        var canvasHeight = Math.Max(181, result.ContentHeight + 16);
        foreach (var card in result.Placements)
        {
            Assert.IsTrue(card.X >= 0 && card.Y >= 0);
            Assert.IsTrue(card.X + card.Width <= 500 + 1e-7);
            Assert.IsTrue(card.Y + card.Height + footerHeight <= canvasHeight + 1e-7);
        }
        for (var first = 0; first < result.Placements.Count; first++)
        for (var second = first + 1; second < result.Placements.Count; second++)
        {
            var a = result.Placements[first];
            var b = result.Placements[second];
            var overlaps = a.X < b.X + b.Width - 1e-7 && b.X < a.X + a.Width - 1e-7 &&
                a.Y < b.Y + b.Height + footerHeight - 1e-7 && b.Y < a.Y + a.Height + footerHeight - 1e-7;
            Assert.IsFalse(overlaps, $"The full card for {a.Key} overlaps {b.Key}.");
        }
    }
}
