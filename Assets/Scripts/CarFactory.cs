using System.Collections.Generic;
using UnityEngine;

namespace GemeoDigital
{
    public enum CarType { Hatch, Sedan, Pickup, Suv, Van, Bus }

    /// <summary>Referências visuais de um carro (rodas que giram etc.).</summary>
    public class CarVisual : MonoBehaviour
    {
        public Transform[] Wheels;        // 4 rodas
        public Transform[] FrontWheels;   // 2 dianteiras (viram junto)
        public float WheelRadius;
        public bool IsStreetViewCar;
        // Materiais próprios (só carros em movimento): luz de freio e setas
        public Material BrakeMaterial;
        public Material IndicatorLeftMaterial;
        public Material IndicatorRightMaterial;

        public void SetBrake(bool on)
        {
            if (BrakeMaterial != null && BrakeMaterial.HasProperty("_EmissionAlways"))
                BrakeMaterial.SetFloat("_EmissionAlways", on ? 2.8f : 0.0f);
        }

        /// <summary>side: -1 esquerda, 0 desligado, 1 direita (pisca).</summary>
        public void SetIndicator(int side, bool lit)
        {
            if (IndicatorLeftMaterial != null &&
                IndicatorLeftMaterial.HasProperty("_EmissionAlways"))
                IndicatorLeftMaterial.SetFloat("_EmissionAlways",
                    side < 0 && lit ? 2.6f : 0.0f);
            if (IndicatorRightMaterial != null &&
                IndicatorRightMaterial.HasProperty("_EmissionAlways"))
                IndicatorRightMaterial.SetFloat("_EmissionAlways",
                    side > 0 && lit ? 2.6f : 0.0f);
        }
    }

    /// <summary>
    /// Carros procedurais detalhados, gerados em código (sem assets de
    /// terceiros e sem marcas/logos): carroceria com capô e porta-malas,
    /// cabine com vidros escuros, rodas com calotas que giram, faróis,
    /// lanternas, para-choques, espelhos e placas. Meshes são
    /// compartilhadas entre carros do mesmo tipo/cor (performance mobile).
    /// Frente do carro = +Z, chão em y=0, escala em metros.
    /// </summary>
    public static class CarFactory
    {
        private struct Dimensions
        {
            public float Length, Width, BeltY, RoofY, CabinZ, CabinLength, WheelRadius, WheelBase;
        }

        private static Dimensions Dims(CarType type)
        {
            switch (type)
            {
                case CarType.Hatch:
                    return new Dimensions { Length = 3.95f, Width = 1.72f, BeltY = 0.92f,
                        RoofY = 1.48f, CabinZ = -0.15f, CabinLength = 2.05f,
                        WheelRadius = 0.32f, WheelBase = 2.55f };
                case CarType.Sedan:
                    return new Dimensions { Length = 4.65f, Width = 1.78f, BeltY = 0.95f,
                        RoofY = 1.47f, CabinZ = -0.05f, CabinLength = 2.15f,
                        WheelRadius = 0.33f, WheelBase = 2.75f };
                case CarType.Pickup:
                    return new Dimensions { Length = 5.10f, Width = 1.85f, BeltY = 1.05f,
                        RoofY = 1.78f, CabinZ = 0.85f, CabinLength = 1.75f,
                        WheelRadius = 0.38f, WheelBase = 3.10f };
                case CarType.Suv:
                    return new Dimensions { Length = 4.55f, Width = 1.86f, BeltY = 1.08f,
                        RoofY = 1.72f, CabinZ = -0.20f, CabinLength = 2.55f,
                        WheelRadius = 0.37f, WheelBase = 2.70f };
                case CarType.Van:
                    return new Dimensions { Length = 5.00f, Width = 1.95f, BeltY = 1.15f,
                        RoofY = 1.98f, CabinZ = 0.10f, CabinLength = 3.60f,
                        WheelRadius = 0.36f, WheelBase = 3.20f };
                default: // Bus
                    return new Dimensions { Length = 10.50f, Width = 2.50f, BeltY = 1.30f,
                        RoofY = 3.05f, CabinZ = 0f, CabinLength = 9.60f,
                        WheelRadius = 0.48f, WheelBase = 6.20f };
            }
        }

        // Cores comuns nas ruas brasileiras
        public static readonly Color[] PaintColors =
        {
            new Color(0.95f, 0.95f, 0.94f), // branco
            new Color(0.78f, 0.79f, 0.80f), // prata
            new Color(0.45f, 0.46f, 0.48f), // cinza
            new Color(0.08f, 0.08f, 0.09f), // preto
            new Color(0.72f, 0.10f, 0.10f), // vermelho
            new Color(0.12f, 0.28f, 0.62f), // azul
            new Color(0.82f, 0.74f, 0.60f), // bege
            new Color(0.16f, 0.42f, 0.28f), // verde
            new Color(0.85f, 0.45f, 0.12f), // laranja
            new Color(0.35f, 0.55f, 0.75f), // azul claro
        };

        private static readonly Color DarkTrim = new Color(0.12f, 0.12f, 0.13f);
        private static readonly Color GlassColor = new Color(0.10f, 0.16f, 0.22f);
        private static readonly Color Headlight = new Color(1.00f, 0.96f, 0.78f);
        private static readonly Color Taillight = new Color(0.75f, 0.08f, 0.08f);
        private static readonly Color Plate = new Color(0.94f, 0.94f, 0.96f);
        private static readonly Color Tire = new Color(0.07f, 0.07f, 0.07f);
        private static readonly Color Hubcap = new Color(0.72f, 0.73f, 0.75f);

        private static readonly Dictionary<string, Mesh> MeshCache =
            new Dictionary<string, Mesh>();

        public static GameObject CreateCar(CarType type, int colorIndex, bool streetView,
                                          bool dynamicLights = true)
        {
            Color paint = streetView ? PaintColors[0]
                                     : PaintColors[Mathf.Abs(colorIndex) % PaintColors.Length];
            Dimensions d = Dims(type);

            var root = new GameObject(streetView ? "CarroStreetView" : "Carro_" + type);

            var body = new GameObject("Carroceria");
            body.transform.SetParent(root.transform, false);
            body.AddComponent<MeshFilter>().sharedMesh =
                GetBodyMesh(type, paint, streetView);
            MeshRenderer bodyRenderer = body.AddComponent<MeshRenderer>();
            bodyRenderer.sharedMaterial = MaterialFactory.CarPaint;
            bodyRenderer.shadowCastingMode =
                UnityEngine.Rendering.ShadowCastingMode.On;
            bodyRenderer.receiveShadow = true;

            var glass = new GameObject("Vidros");
            glass.transform.SetParent(root.transform, false);
            glass.AddComponent<MeshFilter>().sharedMesh = GetGlassMesh(type);
            glass.AddComponent<MeshRenderer>().sharedMaterial = MaterialFactory.Glass;

            Mesh wheelMesh = GetWheelMesh(d.WheelRadius);
            var visual = root.AddComponent<CarVisual>();
            visual.WheelRadius = d.WheelRadius;
            visual.IsStreetViewCar = streetView;
            visual.Wheels = new Transform[4];
            visual.FrontWheels = new Transform[2];

            float[] xs = { -1f, 1f, -1f, 1f };
            float[] zs = { 1f, 1f, -1f, -1f }; // dianteiras primeiro
            for (int i = 0; i < 4; i++)
            {
                var wheel = new GameObject("Roda_" + i);
                wheel.transform.SetParent(root.transform, false);
                wheel.transform.localPosition = new Vector3(
                    xs[i] * (d.Width * 0.5f - 0.10f), d.WheelRadius,
                    zs[i] * d.WheelBase * 0.5f);
                wheel.AddComponent<MeshFilter>().sharedMesh = wheelMesh;
                MeshRenderer wheelRenderer =
                    wheel.AddComponent<MeshRenderer>();
                wheelRenderer.sharedMaterial = MaterialFactory.Wheel;
                wheelRenderer.shadowCastingMode =
                    UnityEngine.Rendering.ShadowCastingMode.On;
                visual.Wheels[i] = wheel.transform;
                if (i < 2) visual.FrontWheels[i] = wheel.transform;
            }
            // Faróis/lanternas emissivos (acendem à noite pelo fator
            // global) + luz de freio/setas com material próprio
            var lights = new GameObject("Luzes");
            lights.transform.SetParent(root.transform, false);
            lights.AddComponent<MeshFilter>().sharedMesh = GetLightsMesh(type);
            MeshRenderer lightsRenderer = lights.AddComponent<MeshRenderer>();
            lightsRenderer.sharedMaterial = MaterialFactory.Emissive;
            lightsRenderer.shadowCastingMode =
                UnityEngine.Rendering.ShadowCastingMode.Off;

            if (dynamicLights)
            {
                visual.BrakeMaterial = MakeLightMaterial(
                    new Color(1.0f, 0.10f, 0.08f));
                visual.IndicatorLeftMaterial = MakeLightMaterial(
                    new Color(1.0f, 0.62f, 0.10f));
                visual.IndicatorRightMaterial = MakeLightMaterial(
                    new Color(1.0f, 0.62f, 0.10f));
                AddLightMesh(root, type, 0, visual.BrakeMaterial);
                AddLightMesh(root, type, -1, visual.IndicatorLeftMaterial);
                AddLightMesh(root, type, 1, visual.IndicatorRightMaterial);
            }
            return root;
        }

        private static Material MakeLightMaterial(Color tint)
        {
            // Clona o emissivo para controlar freio/seta por carro;
            // a emissão é somada ao fator de noite no shader.
            var mat = new Material(MaterialFactory.Emissive);
            if (mat.HasProperty("_Color")) mat.SetColor("_Color", tint);
            if (mat.HasProperty("_EmissionStrength"))
                mat.SetFloat("_EmissionStrength", 0f);
            if (mat.HasProperty("_EmissionAlways"))
                mat.SetFloat("_EmissionAlways", 0f);
            return mat;
        }

        /// <summary>which: 0 = freio (traseira), -1/+1 = seta esq/dir.</summary>
        private static void AddLightMesh(GameObject root, CarType type,
                                         int which, Material material)
        {
            Dimensions d = Dims(type);
            float halfL = d.Length * 0.5f;
            float halfW = d.Width * 0.5f;
            var b = new MeshBuilder();
            if (which == 0)
            {
                foreach (float sx in new[] { -1f, 1f })
                    b.AddBox(new Vector3(sx * halfW * 0.68f, d.BeltY - 0.16f,
                                         -halfL - 0.035f),
                             new Vector3(d.Width * 0.27f, 0.15f, 0.03f),
                             new Color(1f, 0.12f, 0.10f));
            }
            else
            {
                float x = which * halfW * 0.90f;
                b.AddBox(new Vector3(x, d.BeltY - 0.20f, halfL + 0.035f),
                         new Vector3(0.16f, 0.13f, 0.03f),
                         new Color(1f, 0.62f, 0.10f));
                b.AddBox(new Vector3(x, d.BeltY - 0.16f, -halfL - 0.035f),
                         new Vector3(0.16f, 0.13f, 0.03f),
                         new Color(1f, 0.62f, 0.10f));
            }
            var go = new GameObject(which == 0 ? "LuzFreio" : "Seta_" + which);
            go.transform.SetParent(root.transform, false);
            go.AddComponent<MeshFilter>().sharedMesh = b.Finish()[0];
            MeshRenderer renderer = go.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode =
                UnityEngine.Rendering.ShadowCastingMode.Off;
        }

        private static Mesh GetLightsMesh(CarType type)
        {
            string key = "lights_" + type;
            Mesh cached;
            if (MeshCache.TryGetValue(key, out cached)) return cached;
            Dimensions d = Dims(type);
            float halfL = d.Length * 0.5f;
            float halfW = d.Width * 0.5f;
            var b = new MeshBuilder();
            foreach (float sx in new[] { -1f, 1f })
            {
                // farol (branco quente) e lanterna (vermelha)
                b.AddBox(new Vector3(sx * halfW * 0.68f, d.BeltY - 0.20f,
                                     halfL + 0.02f),
                         new Vector3(d.Width * 0.25f, 0.14f, 0.03f),
                         new Color(1.0f, 0.94f, 0.72f));
                b.AddBox(new Vector3(sx * halfW * 0.68f, d.BeltY - 0.16f,
                                     -halfL - 0.02f),
                         new Vector3(d.Width * 0.25f, 0.13f, 0.03f),
                         new Color(0.85f, 0.12f, 0.10f));
            }
            Mesh mesh = b.Finish()[0];
            MeshCache[key] = mesh;
            return mesh;
        }

        // ---------------- carroceria ----------------

        private static Mesh GetBodyMesh(CarType type, Color paint, bool streetView)
        {
            string key = "body_" + type + "_" + paint + "_" + streetView;
            Mesh cached;
            if (MeshCache.TryGetValue(key, out cached)) return cached;

            Dimensions d = Dims(type);
            var b = new MeshBuilder();
            Color paintTop = paint * 1.06f;
            Color paintDark = paint * 0.88f;
            float halfL = d.Length * 0.5f;
            float halfW = d.Width * 0.5f;
            bool boxy = type == CarType.Van || type == CarType.Bus;

            // Corpo principal inferior
            float bodyBottom = d.WheelRadius * 0.55f;
            float bodyHeight = d.BeltY - bodyBottom;
            b.AddBox(new Vector3(0, bodyBottom + bodyHeight * 0.5f, 0),
                     new Vector3(d.Width, bodyHeight, d.Length * 0.97f),
                     paintDark, paintTop);

            if (!boxy)
            {
                // Capô inclinado na frente
                float hoodZ = halfL - d.Length * 0.16f;
                b.AddTaperedBox(
                    new Vector3(0, d.BeltY - 0.10f, hoodZ),
                    new Vector2(d.Width * 0.94f, d.Length * 0.30f),
                    new Vector3(0, d.BeltY + 0.02f, hoodZ - d.Length * 0.045f),
                    new Vector2(d.Width * 0.88f, d.Length * 0.20f), paint);

                // Porta-malas (sedã/hatch/SUV) ou caçamba (picape)
                if (type == CarType.Pickup)
                {
                    float bedZ = -halfL + d.Length * 0.21f;
                    float bedLen = d.Length * 0.40f;
                    b.AddBox(new Vector3(0, d.BeltY - 0.28f, bedZ),
                             new Vector3(d.Width * 0.92f, 0.08f, bedLen), DarkTrim); // fundo
                    b.AddBox(new Vector3(-halfW + 0.05f, d.BeltY - 0.05f, bedZ),
                             new Vector3(0.10f, 0.48f, bedLen), paint);
                    b.AddBox(new Vector3(halfW - 0.05f, d.BeltY - 0.05f, bedZ),
                             new Vector3(0.10f, 0.48f, bedLen), paint);
                    b.AddBox(new Vector3(0, d.BeltY - 0.05f, -halfL + 0.06f),
                             new Vector3(d.Width * 0.96f, 0.48f, 0.10f), paint); // tampa
                }
                else
                {
                    float trunkZ = -halfL + d.Length * 0.13f;
                    b.AddTaperedBox(
                        new Vector3(0, d.BeltY - 0.08f, trunkZ),
                        new Vector2(d.Width * 0.94f, d.Length * 0.24f),
                        new Vector3(0, d.BeltY + 0.04f, trunkZ + d.Length * 0.03f),
                        new Vector2(d.Width * 0.86f, d.Length * 0.16f), paint);
                }
            }
            else
            {
                // Van/ônibus: caixa alta única
                float cabinH = d.RoofY - d.BeltY;
                b.AddBox(new Vector3(0, d.BeltY + cabinH * 0.5f, d.CabinZ),
                         new Vector3(d.Width * 0.99f, cabinH, d.CabinLength),
                         paintDark, paintTop);
                if (type == CarType.Bus)
                {
                    // Faixa lateral colorida típica de ônibus urbano
                    Color stripe = new Color(0.10f, 0.45f, 0.75f);
                    b.AddBox(new Vector3(-halfW - 0.005f, 0.95f, 0),
                             new Vector3(0.02f, 0.35f, d.Length * 0.94f), stripe);
                    b.AddBox(new Vector3(halfW + 0.005f, 0.95f, 0),
                             new Vector3(0.02f, 0.35f, d.Length * 0.94f), stripe);
                }
            }

            // Cabine: teto + colunas (os vidros vão em mesh separada)
            if (!boxy)
            {
                float cabinTopZ = d.CabinZ - d.CabinLength * 0.05f;
                b.AddBox(new Vector3(0, d.RoofY - 0.03f, cabinTopZ),
                         new Vector3(d.Width * 0.80f, 0.07f, d.CabinLength * 0.74f),
                         paint, paintTop);
                // Colunas A e C
                float pillarH = d.RoofY - d.BeltY;
                float[] px = { -1f, 1f };
                foreach (float sx in px)
                {
                    b.AddBox(new Vector3(sx * halfW * 0.86f, d.BeltY + pillarH * 0.5f,
                                         d.CabinZ + d.CabinLength * 0.42f),
                             new Vector3(0.07f, pillarH, 0.10f), paint);
                    b.AddBox(new Vector3(sx * halfW * 0.86f, d.BeltY + pillarH * 0.5f,
                                         d.CabinZ - d.CabinLength * 0.44f),
                             new Vector3(0.07f, pillarH, 0.14f), paint);
                    // Espelhos retrovisores
                    b.AddBox(new Vector3(sx * (halfW + 0.09f), d.BeltY + 0.16f,
                                         d.CabinZ + d.CabinLength * 0.40f),
                             new Vector3(0.16f, 0.11f, 0.07f), paintDark);
                    // Maçanetas
                    b.AddBox(new Vector3(sx * (halfW + 0.005f), d.BeltY - 0.14f,
                                         d.CabinZ + d.CabinLength * 0.18f),
                             new Vector3(0.02f, 0.035f, 0.20f), DarkTrim);
                    b.AddBox(new Vector3(sx * (halfW + 0.005f), d.BeltY - 0.14f,
                                         d.CabinZ - d.CabinLength * 0.22f),
                             new Vector3(0.02f, 0.035f, 0.20f), DarkTrim);
                }
                if (type == CarType.Suv)
                {
                    // Rack de teto
                    foreach (float sx in px)
                        b.AddBox(new Vector3(sx * halfW * 0.55f, d.RoofY + 0.045f, cabinTopZ),
                                 new Vector3(0.05f, 0.05f, d.CabinLength * 0.66f), DarkTrim);
                }
            }

            // Para-choques, grade, faróis, lanternas, placas
            b.AddBox(new Vector3(0, 0.42f, halfL - 0.02f),
                     new Vector3(d.Width * 0.98f, 0.30f, 0.16f), paintDark);
            b.AddBox(new Vector3(0, 0.42f, -halfL + 0.02f),
                     new Vector3(d.Width * 0.98f, 0.30f, 0.16f), paintDark);
            b.AddBox(new Vector3(0, d.BeltY - 0.22f, halfL + 0.005f),
                     new Vector3(d.Width * 0.42f, 0.16f, 0.03f), DarkTrim); // grade
            foreach (float sx in new[] { -1f, 1f })
            {
                b.AddBox(new Vector3(sx * halfW * 0.68f, d.BeltY - 0.20f, halfL + 0.01f),
                         new Vector3(d.Width * 0.26f, 0.15f, 0.04f), Headlight);
                b.AddBox(new Vector3(sx * halfW * 0.68f, d.BeltY - 0.16f, -halfL - 0.01f),
                         new Vector3(d.Width * 0.26f, 0.14f, 0.04f), Taillight);
                // Caixas de roda escuras atrás dos pneus
                b.AddBox(new Vector3(sx * (halfW - 0.06f), d.WheelRadius,
                                     d.WheelBase * 0.5f),
                         new Vector3(0.14f, d.WheelRadius * 2.15f, d.WheelRadius * 2.3f),
                         DarkTrim);
                b.AddBox(new Vector3(sx * (halfW - 0.06f), d.WheelRadius,
                                     -d.WheelBase * 0.5f),
                         new Vector3(0.14f, d.WheelRadius * 2.15f, d.WheelRadius * 2.3f),
                         DarkTrim);
            }
            b.AddBox(new Vector3(0, 0.48f, halfL + 0.07f),
                     new Vector3(0.44f, 0.14f, 0.02f), Plate);
            b.AddBox(new Vector3(0, 0.55f, -halfL - 0.07f),
                     new Vector3(0.44f, 0.14f, 0.02f), Plate);

            if (streetView)
                AddStreetViewGear(b, d);

            List<Mesh> meshes = b.Finish();
            Mesh mesh = meshes[0];
            MeshCache[key] = mesh;
            return mesh;
        }

        /// <summary>Câmera 360° no teto, estilo carro do Street View
        /// (sem logo de marca nenhuma).</summary>
        private static void AddStreetViewGear(MeshBuilder b, Dimensions d)
        {
            // Mastro
            b.AddCylinder(new Vector3(0, d.RoofY, -0.1f), 0.045f, 0.55f, 8, DarkTrim);
            // Esfera da câmera com faixa de lentes
            Vector3 camCenter = new Vector3(0, d.RoofY + 0.72f, -0.1f);
            b.AddSphere(camCenter, 0.21f, 12, 7, new Color(0.92f, 0.92f, 0.94f));
            b.AddBox(camCenter, new Vector3(0.44f, 0.13f, 0.44f),
                     new Color(0.08f, 0.10f, 0.14f)); // faixa escura das lentes
            b.AddSphere(camCenter + Vector3.up * 0.16f, 0.09f, 10, 6,
                        new Color(0.85f, 0.20f, 0.18f)); // topo vermelho (GPS)
            // Faixas coloridas nas laterais (genéricas, sem marca)
            Color[] stripes =
            {
                new Color(0.15f, 0.45f, 0.85f), new Color(0.85f, 0.20f, 0.18f),
                new Color(0.95f, 0.75f, 0.15f), new Color(0.20f, 0.65f, 0.35f),
            };
            for (int i = 0; i < stripes.Length; i++)
            {
                float z = 0.9f - i * 0.55f;
                foreach (float sx in new[] { -1f, 1f })
                    b.AddBox(new Vector3(sx * (d.Width * 0.5f + 0.006f), 0.62f, z),
                             new Vector3(0.015f, 0.16f, 0.42f), stripes[i]);
            }
        }

        // ---------------- vidros ----------------

        private static Mesh GetGlassMesh(CarType type)
        {
            string key = "glass_" + type;
            Mesh cached;
            if (MeshCache.TryGetValue(key, out cached)) return cached;

            Dimensions d = Dims(type);
            var b = new MeshBuilder();
            bool boxy = type == CarType.Van || type == CarType.Bus;

            if (!boxy)
            {
                // Cabine de vidro afunilada (para-brisa inclinado)
                b.AddTaperedBox(
                    new Vector3(0, d.BeltY - 0.02f, d.CabinZ),
                    new Vector2(d.Width * 0.88f, d.CabinLength),
                    new Vector3(0, d.RoofY - 0.05f, d.CabinZ - d.CabinLength * 0.05f),
                    new Vector2(d.Width * 0.78f, d.CabinLength * 0.72f), GlassColor);
            }
            else
            {
                float halfW = d.Width * 0.5f;
                float glassY = d.BeltY + (d.RoofY - d.BeltY) * 0.55f;
                float glassH = (d.RoofY - d.BeltY) * 0.52f;
                // Para-brisa
                b.AddBox(new Vector3(0, glassY, d.CabinZ + d.CabinLength * 0.5f + 0.01f),
                         new Vector3(d.Width * 0.88f, glassH, 0.03f), GlassColor);
                // Janelas laterais em faixa
                foreach (float sx in new[] { -1f, 1f })
                    b.AddBox(new Vector3(sx * (halfW + 0.005f), glassY, d.CabinZ),
                             new Vector3(0.02f, glassH, d.CabinLength * 0.92f), GlassColor);
                // Vidro traseiro
                b.AddBox(new Vector3(0, glassY, d.CabinZ - d.CabinLength * 0.5f - 0.01f),
                         new Vector3(d.Width * 0.80f, glassH, 0.03f), GlassColor);
            }

            List<Mesh> meshes = b.Finish();
            MeshCache[key] = meshes[0];
            return meshes[0];
        }

        // ---------------- rodas ----------------

        private static Mesh GetWheelMesh(float radius)
        {
            string key = "wheel_" + radius.ToString("F2");
            Mesh cached;
            if (MeshCache.TryGetValue(key, out cached)) return cached;

            var b = new MeshBuilder();
            const int segments = 12;
            const float width = 0.22f;
            // Pneu (cilindro com eixo X)
            for (int i = 0; i < segments; i++)
            {
                float a0 = i * Mathf.PI * 2f / segments;
                float a1 = (i + 1) * Mathf.PI * 2f / segments;
                Vector3 p0 = new Vector3(-width / 2, Mathf.Cos(a0) * radius, Mathf.Sin(a0) * radius);
                Vector3 p1 = new Vector3( width / 2, Mathf.Cos(a0) * radius, Mathf.Sin(a0) * radius);
                Vector3 p2 = new Vector3( width / 2, Mathf.Cos(a1) * radius, Mathf.Sin(a1) * radius);
                Vector3 p3 = new Vector3(-width / 2, Mathf.Cos(a1) * radius, Mathf.Sin(a1) * radius);
                Vector3 normal = new Vector3(0,
                    Mathf.Cos((a0 + a1) / 2f), Mathf.Sin((a0 + a1) / 2f));
                b.AddQuad(p0, p1, p2, p3, Tire, normal);
            }
            // Calotas dos dois lados + miolo
            foreach (float sx in new[] { -1f, 1f })
            {
                float x = sx * (width / 2 + 0.005f);
                Vector3 center = new Vector3(x, 0, 0);
                for (int i = 0; i < segments; i++)
                {
                    float a0 = i * Mathf.PI * 2f / segments;
                    float a1 = (i + 1) * Mathf.PI * 2f / segments;
                    float r = radius * 0.58f;
                    Vector3 p0 = new Vector3(x, Mathf.Cos(a0) * r, Mathf.Sin(a0) * r);
                    Vector3 p1 = new Vector3(x, Mathf.Cos(a1) * r, Mathf.Sin(a1) * r);
                    b.AddTriangle(center, p0, p1, Hubcap, new Vector3(sx, 0, 0));
                }
                // Cinco "raios" escuros para enxergar a roda girando
                for (int s = 0; s < 5; s++)
                {
                    float a = s * Mathf.PI * 2f / 5f;
                    Vector3 spoke = new Vector3(x + sx * 0.006f,
                        Mathf.Cos(a) * radius * 0.34f, Mathf.Sin(a) * radius * 0.34f);
                    b.AddBox(spoke, new Vector3(0.012f, radius * 0.30f, radius * 0.16f),
                             DarkTrim);
                }
            }

            List<Mesh> meshes = b.Finish();
            MeshCache[key] = meshes[0];
            return meshes[0];
        }
    }
}
