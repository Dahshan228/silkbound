using System;
using SSMP.Internals;
using Xunit;

// (0.3.41, issue #11) Sea of Sorrow's Seafarer crest was missing: FromInternal threw, so its slashes and its crest change
// were never sent. Every crest type maps both ways, and a crest this build doesn't know is shown as the Hunter crest.
public class CrestTypeTests {
    [Fact]
    public void EveryCrestMapsBothWaysAndAnUnknownOneIsTheHunter() {
        foreach (CrestType crest in Enum.GetValues(typeof(CrestType))) {
            Assert.Equal(crest, CrestTypeExt.FromInternal(crest.ToInternal()));
        }
        Assert.Equal(CrestType.Seafarer, CrestTypeExt.FromInternal("Seafarer"));
        Assert.Equal(CrestType.SeafarerV2, CrestTypeExt.FromInternal("Seafarer_v2"));
        Assert.Equal(CrestType.Hunter, CrestTypeExt.FromInternal("Some_Future_Crest"));
    }
}
