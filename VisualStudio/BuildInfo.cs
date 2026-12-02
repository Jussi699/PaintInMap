namespace PaintInMap
{
    /// <summary>Build metadata for Paint in Map mod</summary>
    public static class BuildInfo
    {
        #region Mandatory
        /// <summary>Machine-readable mod name (no special characters or spaces)</summary>
        public const string Name = "PaintInMap";
        /// <summary>Mod author</summary>
        public const string Author = "Jusssi699";
        /// <summary>Current version (SemVer)</summary>
        public const string Version = "1.0.1";
        /// <summary>Display name shown in ModSettings GUI</summary>
        public const string GUIName = "Paint in Map";
        /// <summary>Minimum MelonLoader version required</summary>
        public const string MelonLoaderVersion = "0.6.1";
        #endregion

        #region Optional
        /// <summary>Mod description</summary>
        public const string Description = "Draw on the map like in MS Paint! Requires charcoal to use.";
        /// <summary>Company</summary>
        public const string? Company = null;
        /// <summary>Download link</summary>
        public const string? DownloadLink = "https://github.com/Jussi699/PaintInMap/releases/latest";
        /// <summary>Copyright</summary>
        public const string Copyright = "Copyright © 2026";
        /// <summary>Trademark</summary>
        public const string? Trademark = null;
        /// <summary>Product name</summary>
        public const string Product = "PaintInMap";
        /// <summary>Culture</summary>
        public const string? Culture = null;
        /// <summary>Mod priority</summary>
        public const int Priority = 0;
        #endregion
    }
}
