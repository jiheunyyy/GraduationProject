namespace ArHunt
{
    /// <summary>
    /// The engine's fonts and shaders, by the name Unity finds them under: a path below a Resources folder, or a
    /// shader's own name. Each name is written here once; a renamed file is fixed here.
    /// </summary>
    public static class EngineResources
    {
        public const string BodyFont = "Fonts/Maplestory-Light",
            HeadingFont = "Fonts/Maplestory-Bold",
            NumberFont = "Fonts/NotoSansCJKkr-Regular";

        public const string HandForegroundShader = "Shaders/HandForegroundDepth",
            BurrowClipShader = "BurrowClippedLit";

        public const string ContactShadowShader = "ArHunt/ContactShadow",
            ShadowReceiverShader = "ArHunt/ShadowReceiver",
            BiomeGroundShader = "ArHunt/BiomeGround",
            LitShader = "Universal Render Pipeline/Lit",
            UnlitShader = "Universal Render Pipeline/Unlit";
    }
}
