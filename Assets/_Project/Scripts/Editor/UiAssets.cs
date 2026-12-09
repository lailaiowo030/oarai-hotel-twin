using System.IO;
using UnityEditor;
using UnityEngine;
using UnityEngine.UIElements;

namespace Oarai.EditorTools
{
    /// <summary>
    /// The UI Toolkit assets the interface needs at run time: a runtime theme (.tss) and the Panel Settings that use it.
    /// The panels themselves are built in code (UIRoot), so there are no UXML files to keep in sync.
    /// </summary>
    public static class UiAssets
    {
        [MenuItem("Oarai/Setup/5 Create UI Assets", priority = 5)]
        public static void CreateAll()
        {
            OaraiPaths.EnsureFolder(OaraiPaths.UiFolder);

            if (!File.Exists(OaraiPaths.Theme))
            {
                File.WriteAllText(OaraiPaths.Theme, "@import url(\"unity-theme://default\");\n");
                AssetDatabase.ImportAsset(OaraiPaths.Theme, ImportAssetOptions.ForceSynchronousImport);
            }
            var theme = AssetDatabase.LoadAssetAtPath<ThemeStyleSheet>(OaraiPaths.Theme);
            if (theme == null) Debug.LogWarning("[Oarai] The runtime theme did not import as a ThemeStyleSheet; the UI uses the built-in look.");

            var panel = AssetDatabase.LoadAssetAtPath<PanelSettings>(OaraiPaths.PanelSettings);
            if (panel == null)
            {
                panel = ScriptableObject.CreateInstance<PanelSettings>();
                AssetDatabase.CreateAsset(panel, OaraiPaths.PanelSettings);
            }
            panel.themeStyleSheet = theme;
            panel.scaleMode = PanelScaleMode.ScaleWithScreenSize;
            panel.referenceResolution = new Vector2Int(1920, 1080);
            panel.screenMatchMode = PanelScreenMatchMode.MatchWidthOrHeight;
            panel.match = 0.5f;
            panel.sortingOrder = 10;
            panel.clearColor = false;
            EditorUtility.SetDirty(panel);
            AssetDatabase.SaveAssets();
            Debug.Log("[Oarai] UI assets ready.");
        }
    }
}
