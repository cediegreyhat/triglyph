using TriGlyph.Core;
using Xunit;

namespace TriGlyph.Tests
{
    /// <summary>
    /// A shared-memory mapping that is cached forever pins a section that AIDA64
    /// may have torn down and recreated - the old view then serves a stale
    /// snapshot as a fresh reading. Dropping on a cadence re-binds.
    /// </summary>
    public class SharedMemoryCadenceTests
    {
        [Fact]
        public void No_remap_before_the_interval()
        {
            Assert.False(SharedMemoryCadence.ShouldDrop(1));
            Assert.False(SharedMemoryCadence.ShouldDrop(SharedMemoryCadence.ReadsPerMap - 1));
        }

        [Fact]
        public void Remaps_at_the_interval()
        {
            Assert.True(SharedMemoryCadence.ShouldDrop(SharedMemoryCadence.ReadsPerMap));
        }

        [Fact]
        public void Keeps_remapping_on_every_later_cycle()
        {
            Assert.True(SharedMemoryCadence.ShouldDrop(SharedMemoryCadence.ReadsPerMap * 2));
            Assert.True(SharedMemoryCadence.ShouldDrop(SharedMemoryCadence.ReadsPerMap * 9));
        }

        [Fact]
        public void Never_remaps_on_a_read_count_of_zero()
        {
            Assert.False(SharedMemoryCadence.ShouldDrop(0));
            Assert.False(SharedMemoryCadence.ShouldDrop(-3));
        }
    }
}