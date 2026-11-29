namespace TriGlyph.Core
{
    /// <summary>
    /// How often a cached shared-memory view must be dropped and re-mapped.
    /// AIDA64 can tear down and recreate its section while we hold a view of the
    /// old one; re-mapping on a cadence re-binds to whatever exists now instead
    /// of serving a stale snapshot as a fresh reading.
    /// </summary>
    public static class SharedMemoryCadence
    {
        /// <summary>Reads after which the mapping is dropped and re-established.</summary>
        public const int ReadsPerMap = 64;

        public static bool ShouldDrop(int readsSinceMap) =>
            readsSinceMap > 0 && readsSinceMap % ReadsPerMap == 0;
    }
}