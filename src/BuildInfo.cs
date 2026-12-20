namespace StickKeyboard
{
    internal static class BuildInfo
    {
#if COMBINED
        public const string AppName = "VR Stick Keyboards";
        public const string Binary = "VRStickKeyboards.exe";
        public const string Id = "vrstickkeyboards-110-pre1";
#else
        public const string Binary = "VRGODAN.exe";
        public const string AppName = "VR GODAN";
        public const string Id = "vrgodan-110-pre1";
#endif
    }
}



