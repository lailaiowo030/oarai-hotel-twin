using UnityEngine;

namespace Oarai.Character
{
    /// <summary>Builds a simple jointed stand-in figure when no character model is assigned (keeps tests and new scenes working).</summary>
    public static class CharacterModelFactory
    {
        public static GameObject CreatePlaceholder(Transform parent)
        {
            var root = new GameObject("Model");
            root.transform.SetParent(parent, false);
            var mat = MakeMaterial(new Color(0.23f, 0.33f, 0.52f));
            var skin = MakeMaterial(new Color(0.93f, 0.79f, 0.68f));
            var hips = Joint("Hips", root.transform, new Vector3(0f, 0.92f, 0f));
            var spine = Joint("Spine", hips, new Vector3(0f, 0.08f, 0f));
            Part(PrimitiveType.Capsule, spine, new Vector3(0f, 0.28f, 0f), new Vector3(0.36f, 0.33f, 0.24f), mat);
            var head = Joint("Head", spine, new Vector3(0f, 0.62f, 0f));
            Part(PrimitiveType.Sphere, head, new Vector3(0f, 0.11f, 0f), new Vector3(0.2f, 0.23f, 0.21f), skin);
            foreach (var side in new[] { -1f, 1f })
            {
                string s = side < 0 ? ".L" : ".R";
                var arm = Joint("UpperArm" + s, spine, new Vector3(0.21f * side, 0.5f, 0f));
                Part(PrimitiveType.Capsule, arm, new Vector3(0f, -0.15f, 0f), new Vector3(0.09f, 0.16f, 0.09f), mat);
                var fore = Joint("LowerArm" + s, arm, new Vector3(0f, -0.3f, 0f));
                Part(PrimitiveType.Capsule, fore, new Vector3(0f, -0.14f, 0f), new Vector3(0.08f, 0.15f, 0.08f), skin);
                var leg = Joint("UpperLeg" + s, hips, new Vector3(0.09f * side, -0.02f, 0f));
                Part(PrimitiveType.Capsule, leg, new Vector3(0f, -0.22f, 0f), new Vector3(0.13f, 0.23f, 0.13f), mat);
                var shin = Joint("LowerLeg" + s, leg, new Vector3(0f, -0.44f, 0f));
                Part(PrimitiveType.Capsule, shin, new Vector3(0f, -0.21f, 0f), new Vector3(0.11f, 0.22f, 0.11f), mat);
            }
            return root;
        }

        static Transform Joint(string name, Transform parent, Vector3 localPos)
        {
            var t = new GameObject(name).transform;
            t.SetParent(parent, false);
            t.localPosition = localPos;
            return t;
        }

        static void Part(PrimitiveType type, Transform parent, Vector3 localPos, Vector3 scale, Material mat)
        {
            var go = GameObject.CreatePrimitive(type);
            var col = go.GetComponent<Collider>();
            if (col != null) { if (Application.isPlaying) Object.Destroy(col); else Object.DestroyImmediate(col); }
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localScale = scale;
            go.GetComponent<Renderer>().sharedMaterial = mat;
        }

        static Material MakeMaterial(Color c)
        {
            var shader = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Universal Render Pipeline/Simple Lit") ?? Shader.Find("Standard");
            if (shader == null) { Debug.LogWarning("[Oarai] No lit shader for the stand-in character (assign the Guest model)."); return null; }
            var m = new Material(shader) { color = c };
            if (m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", 0.25f);
            return m;
        }
    }
}
