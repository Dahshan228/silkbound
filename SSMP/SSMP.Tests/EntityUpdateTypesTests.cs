using SSMP.Networking.Packet.Data;
using Xunit;

namespace SSMP.Tests;

public class EntityUpdateTypesTests {
    [Fact]
    public void HoldsWhatWasAdded() {
        var types = new EntityUpdateTypes();
        types.Add(EntityUpdateType.Position);
        types.Add(EntityUpdateType.Depth);
        types.Add(EntityUpdateType.Depth);
        Assert.Equal(2, types.Count);
        Assert.True(types.Contains(EntityUpdateType.Position) && types.Contains(EntityUpdateType.Depth));
        Assert.False(types.Contains(EntityUpdateType.Scale));
        types.Remove(EntityUpdateType.Position);
        types.Remove(EntityUpdateType.Scale);
        Assert.False(types.Contains(EntityUpdateType.Position));
        types.Clear();
        Assert.Equal(0, types.Count);
    }
}
