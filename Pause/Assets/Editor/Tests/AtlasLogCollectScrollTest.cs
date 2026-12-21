using NUnit.Framework;

public class AtlasLogCollectScrollTest
{
    [Test]
    public void ScrollTargetSitsJustUnderThePinnedHeader()
    {
        Assert.AreEqual(500f - 40f - AtlasLogPanel.GridInset, AtlasLogPanel.CardScrollY(500f, 40f, 2000f), .001f);
    }

    [Test]
    public void ScrollTargetStaysInsideTheList()
    {
        Assert.AreEqual(0f, AtlasLogPanel.CardScrollY(10f, 40f, 2000f), .001f);
        Assert.AreEqual(300f, AtlasLogPanel.CardScrollY(5000f, 40f, 300f), .001f);
        Assert.AreEqual(0f, AtlasLogPanel.CardScrollY(500f, 40f, 0f), .001f);
    }
}

public class AtlasLogGlideTest
{
    [Test]
    public void GlideTargetIsClampedToTheList()
    {
        Assert.AreEqual(100f, AtlasLogGlide.TargetY(100f, 0f, 500f), .001f);
        Assert.AreEqual(0f, AtlasLogGlide.TargetY(5f, 8f, 500f), .001f);
        Assert.AreEqual(500f, AtlasLogGlide.TargetY(900f, 0f, 500f), .001f);
    }
}
