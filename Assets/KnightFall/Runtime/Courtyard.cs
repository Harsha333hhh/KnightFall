using UnityEngine;
using UnityEngine.Rendering;

namespace KnightFall
{
    /// <summary>Greybox castle courtyard with sun, fog and torches. Art pass still to come.</summary>
    public static class Courtyard
    {
        public const float Half = 15f;

        public static Transform Build()
        {
            var root = new GameObject("Courtyard").transform;
            var stone = Visuals.Lit(new Color(.42f, .40f, .37f), 0, .15f);
            var dark = Visuals.Lit(new Color(.30f, .29f, .27f), 0, .1f);
            var wood = Visuals.Lit(new Color(.32f, .2f, .1f), 0, .25f);
            var red = Visuals.Lit(new Color(.45f, .04f, .04f), 0, .1f);

            Visuals.Shape(PrimitiveType.Cube, root, new Vector3(0, -.5f, 0), new Vector3(Half * 2 + 4, 1, Half * 2 + 4),
                Visuals.Lit(new Color(.36f, .31f, .24f), 0, .05f), true);

            for (int side = 0; side < 4; side++)
            {
                var wall = new GameObject("Wall").transform;
                wall.SetParent(root, false);
                wall.localRotation = Quaternion.Euler(0, side * 90, 0);
                Visuals.Shape(PrimitiveType.Cube, wall, new Vector3(0, 2.5f, Half + .75f), new Vector3(Half * 2, 5, 1.5f), stone, true);
                for (float x = -Half + 1; x < Half; x += 2)
                    Visuals.Shape(PrimitiveType.Cube, wall, new Vector3(x, 5.4f, Half + .75f), new Vector3(1, .8f, 1.5f), dark);
                Visuals.Shape(PrimitiveType.Cylinder, wall, new Vector3(Half + .5f, 3.8f, Half + .5f), new Vector3(4, 3.8f, 4), dark, true);
                Visuals.Shape(PrimitiveType.Cube, wall, new Vector3(-6, 3.2f, Half - .03f), new Vector3(1.4f, 2.4f, .06f), red);
                Visuals.Shape(PrimitiveType.Cube, wall, new Vector3(6, 3.2f, Half - .03f), new Vector3(1.4f, 2.4f, .06f), red);
                Torch(wall, new Vector3(0, 2.4f, Half - .2f), wood);
            }

            foreach (var p in new[] { new Vector3(-12, .5f, -11), new Vector3(-10.8f, .5f, -12), new Vector3(12, .5f, 10) })
                Visuals.Shape(PrimitiveType.Cube, root, p, Vector3.one, wood, true);

            var sun = new GameObject("Sun").AddComponent<Light>();
            sun.transform.SetParent(root, false);
            sun.type = LightType.Directional;
            sun.color = new Color(1, .91f, .76f);
            sun.intensity = 1.35f;
            sun.shadows = LightShadows.Soft;
            sun.transform.rotation = Quaternion.Euler(38, -35, 0);

            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color(.45f, .52f, .65f);
            RenderSettings.ambientEquatorColor = new Color(.36f, .34f, .32f);
            RenderSettings.ambientGroundColor = new Color(.15f, .13f, .1f);
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.ExponentialSquared;
            RenderSettings.fogColor = new Color(.55f, .6f, .68f);
            RenderSettings.fogDensity = 0.012f;
            return root;
        }

        static void Torch(Transform parent, Vector3 pos, Material wood)
        {
            Visuals.Shape(PrimitiveType.Cylinder, parent, pos, new Vector3(.1f, .3f, .1f), wood);
            var at = parent.TransformPoint(pos + Vector3.up * .4f);
            var flame = Effects.Aura(KnightFall.Core.EnchantmentType.Fire, parent, pos + Vector3.up * .4f, Vector3.one * .1f, 0.6f);
            var light = new GameObject("TorchLight").AddComponent<Light>();
            light.transform.SetParent(flame.transform, false);
            light.transform.position = at + parent.rotation * Vector3.back * .3f;
            light.color = new Color(1, .55f, .2f); light.range = 7; light.intensity = 2;
        }
    }
}
