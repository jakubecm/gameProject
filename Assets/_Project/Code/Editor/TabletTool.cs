using System.IO;
using ColdShutdown.Runtime;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

namespace ColdShutdown.Editor
{
    /// <summary>
    /// Turns the service tablet model (<see cref="Prop.ServiceTablet"/>) into a working tablet: a world-space canvas laid over its
    /// screen and the <see cref="ServiceTablet"/> component with the desktop theme. Run by Create Preview Scene after the models;
    /// the run director gets the prefab from <see cref="MainSceneTool"/>.
    /// </summary>
    public static class TabletTool
    {
        /// <summary>The name of the model's screen part.</summary>
        public const string ScreenName = "Tablet_Screen";

        // How far in front of the screen's surface the canvas floats (metres).
        private const float ScreenOffset = 0.0006f;

        /// <summary>Wires the prop prefab. Returns false, with the reason logged, if the model or the theme is missing.</summary>
        public static bool BuildTabletPrefab()
        {
            string path = Props.PathOf(Prop.ServiceTablet);
            if (!File.Exists(path))
            {
                Debug.LogError($"{path} is missing. Run Tools/Cold Shutdown/Create Preview Scene first (it makes the models).");
                return false;
            }

            var theme = TerminalTool.LoadOrCreateTheme();
            var root = PrefabUtility.LoadPrefabContents(path);
            try
            {
                var old = root.transform.Find("Screen");
                if (old != null) Object.DestroyImmediate(old.gameObject);

                var canvasObject = new GameObject("Screen", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
                canvasObject.transform.SetParent(root.transform, false);
                canvasObject.transform.localPosition = new Vector3(0f, 0f, ScreenOffset);
                // A canvas is seen correctly from its back (CLAUDE.md, Terminals): the viewer is on +Z, so it turns around.
                canvasObject.transform.localRotation = Quaternion.Euler(0f, 180f, 0f);
                float scale = HeldTablet.ScreenWidth / Desktop.Width;
                canvasObject.transform.localScale = new Vector3(scale, scale, scale);
                ((RectTransform)canvasObject.transform).sizeDelta = new Vector2(Desktop.Width, Desktop.Height);

                var canvas = canvasObject.GetComponent<Canvas>();
                canvas.renderMode = RenderMode.WorldSpace;
                var scaler = canvasObject.GetComponent<CanvasScaler>();
                scaler.uiScaleMode = CanvasScaler.ScaleMode.ConstantPixelSize;
                scaler.dynamicPixelsPerUnit = 2f;

                var tablet = root.GetComponent<ServiceTablet>();
                if (tablet == null) tablet = root.AddComponent<ServiceTablet>();
                var serialized = new SerializedObject(tablet);
                serialized.FindProperty("screen").objectReferenceValue = canvas;
                serialized.FindProperty("theme").objectReferenceValue = theme;
                serialized.ApplyModifiedPropertiesWithoutUndo();

                PrefabUtility.SaveAsPrefabAsset(root, path);
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(root);
            }
            return true;
        }
    }
}
