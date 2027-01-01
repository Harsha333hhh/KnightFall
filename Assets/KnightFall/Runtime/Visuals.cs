using System.Collections.Generic;
using UnityEngine;

namespace KnightFall
{
    /// <summary>Materials and meshes built in code.</summary>
    public static class Visuals
    {
        static Material litBase, particleBase;
        static readonly Dictionary<string, Material> cache = new Dictionary<string, Material>();

        // The build script saves these under Resources so their shaders are not stripped.
        static Material LitBase => litBase ? litBase : litBase =
            Resources.Load<Material>("KFLit") ?? new Material(Shader.Find("Universal Render Pipeline/Lit"));
        public static Material ParticleMaterial => particleBase ? particleBase : particleBase =
            Resources.Load<Material>("KFParticle") ?? new Material(Shader.Find("Universal Render Pipeline/Particles/Unlit"));

        public static Material Lit(Color c, float metallic = 0, float smoothness = 0.2f, float glow = 0)
        {
            string key = $"{c}{metallic}{smoothness}{glow}";
            if (cache.TryGetValue(key, out var m) && m) return m;
            m = new Material(LitBase);
            m.SetColor("_BaseColor", c);
            m.SetFloat("_Metallic", metallic);
            m.SetFloat("_Smoothness", smoothness);
            if (glow > 0) { m.EnableKeyword("_EMISSION"); m.SetColor("_EmissionColor", c * glow); }
            return cache[key] = m;
        }

        public static GameObject Shape(PrimitiveType type, Transform parent, Vector3 pos, Vector3 scale,
            Material mat, bool collide = false)
        {
            var go = GameObject.CreatePrimitive(type);
            if (!collide) Object.DestroyImmediate(go.GetComponent<Collider>());
            go.transform.SetParent(parent, false);
            go.transform.localPosition = pos;
            go.transform.localScale = scale;
            go.GetComponent<Renderer>().sharedMaterial = mat;
            return go;
        }

        /// <summary>Longsword: tapered diamond-section blade, crossguard, grip, pommel. Points along +Z.</summary>
        public static GameObject Longsword(Transform parent, float reach, Color glowColor, bool enchanted)
        {
            var root = new GameObject("Longsword");
            root.transform.SetParent(parent, false);
            var steel = enchanted ? Lit(glowColor, 0.6f, 0.8f, 2.5f) : Lit(new Color(0.72f, 0.74f, 0.78f), 0.95f, 0.75f);

            var blade = new GameObject("Blade", typeof(MeshFilter), typeof(MeshRenderer));
            blade.transform.SetParent(root.transform, false);
            blade.GetComponent<MeshFilter>().sharedMesh = BladeMesh(0.14f, reach);
            blade.GetComponent<Renderer>().sharedMaterial = steel;

            var iron = Lit(new Color(0.25f, 0.24f, 0.23f), 0.9f, 0.5f);
            Shape(PrimitiveType.Cube, root.transform, new Vector3(0, 0, 0.13f), new Vector3(0.24f, 0.035f, 0.035f), iron);
            Shape(PrimitiveType.Cylinder, root.transform, Vector3.zero, new Vector3(0.035f, 0.12f, 0.035f),
                Lit(new Color(0.18f, 0.09f, 0.04f))).transform.localRotation = Quaternion.Euler(90, 0, 0);
            Shape(PrimitiveType.Sphere, root.transform, new Vector3(0, 0, -0.14f), Vector3.one * 0.065f, iron);
            return root;
        }

        static Mesh BladeMesh(float start, float end)
        {
            const float w = 0.028f, t = 0.007f;
            float shoulder = end - 0.14f;
            Vector3[] a = { new Vector3(-w, 0, start), new Vector3(0, t, start), new Vector3(w, 0, start), new Vector3(0, -t, start) };
            Vector3[] b = { new Vector3(-w * .7f, 0, shoulder), new Vector3(0, t * .8f, shoulder), new Vector3(w * .7f, 0, shoulder), new Vector3(0, -t * .8f, shoulder) };
            var tip = new Vector3(0, 0, end);
            var v = new List<Vector3>(); var tris = new List<int>();
            void Tri(Vector3 p, Vector3 q, Vector3 r)
            {
                int n = v.Count; v.Add(p); v.Add(q); v.Add(r);
                tris.Add(n); tris.Add(n + 1); tris.Add(n + 2);
            }
            for (int i = 0; i < 4; i++)
            {
                int j = (i + 1) % 4;
                Tri(a[i], a[j], b[j]); Tri(a[i], b[j], b[i]); Tri(b[i], b[j], tip);
            }
            var mesh = new Mesh { name = "LongswordBlade" };
            mesh.SetVertices(v); mesh.SetTriangles(tris, 0);
            mesh.RecalculateNormals(); mesh.RecalculateBounds();
            return mesh;
        }
    }
}
