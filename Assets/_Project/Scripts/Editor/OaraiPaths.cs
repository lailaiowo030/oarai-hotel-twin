namespace Oarai.EditorTools
{
    /// <summary>Where the setup tools put generated assets.</summary>
    public static class OaraiPaths
    {
        public const string Root = "Assets/_Project";
        public const string Settings = Root + "/Settings";
        public const string Urp = Settings + "/URP";
        public const string Volumes = Settings + "/Volumes";
        public const string Scenes = Root + "/Scenes";
        public const string Prefabs = Root + "/Prefabs";
        public const string HotelPrefabs = Prefabs + "/Hotel";
        public const string Materials = Root + "/Art/Materials";
        public const string Textures = Root + "/Art/Textures";
        public const string ShaderGraphs = Root + "/Art/Shaders/Graphs";
        public const string Hlsl = Root + "/Art/Shaders/HLSL";
        public const string HotelModels = Root + "/Art/Models/Hotel";
        public const string HotelData = Root + "/Data/Hotel";
        public const string Input = Root + "/Input/OaraiControls.inputactions";
        public const string UiFolder = Root + "/UI";
        public const string PanelSettings = UiFolder + "/OaraiPanelSettings.asset";
        public const string Theme = UiFolder + "/OaraiRuntimeTheme.tss";
        public const string HotelConfig = HotelData + "/HotelConfiguration.asset";
        public const string HotelJson = HotelData + "/hotel_data.json";

        public const string BootstrapScene = Scenes + "/Bootstrap.unity";
        public const string HotelWorldScene = Scenes + "/HotelWorld.unity";
        public const string DevTestScene = Scenes + "/DevTest.unity";

        public static readonly string[] QualityNames = { "Low", "Medium", "High", "Ultra" };

        public static void EnsureFolder(string path)
        {
            path = path.Replace('\\', '/').TrimEnd('/');
            if (UnityEditor.AssetDatabase.IsValidFolder(path)) return;
            int slash = path.LastIndexOf('/');
            var parent = path.Substring(0, slash);
            EnsureFolder(parent);
            UnityEditor.AssetDatabase.CreateFolder(parent, path.Substring(slash + 1));
        }
    }
}
