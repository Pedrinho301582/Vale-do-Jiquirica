using System;
using System.Collections.Generic;
using UnityEngine;

namespace GemeoDigital
{
    /// <summary>
    /// Atlas de fachadas brasileiras gerado em código (v0.7).
    ///
    /// Por que existe: na v0.6 a parede era textura de reboco CC0
    /// multiplicada por uma cor chapada, com UV planar mundial — o
    /// olho lia "parede lisa colorida" de longe, sem sujeira, sem
    /// sombra de beiral, sem cortina, sem número, sem placa legível.
    /// Aqui cada fachada é desenhada uma única vez num atlas
    /// 2048x2048 (albedo) + normal map e roughness map 2048x2048
    /// derivados do mesmo desenho (esquadria em relevo reage ao sol,
    /// vidro reflete o céu, reboco fica fosco). Um material só para
    /// todas as fachadas = draw calls baixos; a geometria continua
    /// fundida nas células de culling do MeshBuilder.
    ///
    /// Layout do atlas (origem embaixo, células em pixels):
    ///   residencial 1 andar : 6 células 1024x256 (y 1280..2048)
    ///   comercial           : 4 células 1024x256 (y  768..1280)
    ///   residencial 2 andares: 4 células 512x512 (y  256..768)
    ///   parede lisa/muro    : 4 células 512x256 (y    0..256)
    /// A cor da parede vai assada na célula (porta, faixa, cortina e
    /// placa têm cor própria que não pode ser tingida pela cor do
    /// vértice); o CityBuilder varia só um tom neutro quente/frio
    /// por casa. As células "parede lisa" são neutras de propósito:
    /// recebem a cor do vértice (prédios reais do OSM, laterais,
    /// muros) e a sujeira/barrado viram sombra daquela cor.
    ///
    /// Desenho 100% procedural próprio (estilo genérico do interior
    /// baiano): nenhuma imagem do Google Street View, nenhum asset
    /// de outro jogo. Nomes das placas são genéricos inventados.
    /// </summary>
    public static class FacadeAtlas
    {
        public const int ResidentialCount = 6;
        public const int CommercialCount = 4;
        public const int TwoFloorCount = 4;
        public const int PlainCount = 4;

        private const int Size = 2048;
        private const float Inset = 2.5f / Size; // anti-sangramento

        private static Texture2D _albedo, _normal, _roughness;

        public static Texture2D Albedo
        {
            get { Ensure(); return _albedo; }
        }
        public static Texture2D NormalMap
        {
            get { Ensure(); return _normal; }
        }
        public static Texture2D RoughnessMap
        {
            get { Ensure(); return _roughness; }
        }

        // ---------- retângulos UV (u0, v0, u1, v1) ----------

        private static Vector4 CellUv(int x, int y, int w, int h)
        {
            return new Vector4(
                x / (float)Size + Inset, y / (float)Size + Inset,
                (x + w) / (float)Size - Inset, (y + h) / (float)Size - Inset);
        }

        private static void ResidentialCell(int v, out int x, out int y)
        {
            v = ((v % ResidentialCount) + ResidentialCount) % ResidentialCount;
            x = (v % 2) * 1024;
            y = 1280 + (v / 2) * 256;
        }

        private static void CommercialCell(int v, out int x, out int y)
        {
            v = ((v % CommercialCount) + CommercialCount) % CommercialCount;
            x = (v % 2) * 1024;
            y = 768 + (v / 2) * 256;
        }

        public static Vector4 UvResidential(int v)
        {
            int x, y; ResidentialCell(v, out x, out y);
            return CellUv(x, y, 1024, 256);
        }

        public static Vector4 UvCommercial(int v)
        {
            int x, y; CommercialCell(v, out x, out y);
            return CellUv(x, y, 1024, 256);
        }

        public static Vector4 UvTwoFloor(int v)
        {
            v = ((v % TwoFloorCount) + TwoFloorCount) % TwoFloorCount;
            return CellUv(v * 512, 256, 512, 512);
        }

        public static Vector4 UvPlain(int v)
        {
            v = ((v % PlainCount) + PlainCount) % PlainCount;
            return CellUv(v * 512, 0, 512, 256);
        }

        /// <summary>Faixa vertical de uma célula lisa (ex.: muro usa
        /// a parte de baixo, andar de cima usa acima do barrado).</summary>
        public static Vector4 UvPlainBand(int v, float vMin, float vMax)
        {
            v = ((v % PlainCount) + PlainCount) % PlainCount;
            int y0 = Mathf.RoundToInt(vMin * 256f);
            int y1 = Mathf.RoundToInt(vMax * 256f);
            return CellUv(v * 512, y0, 512, Mathf.Max(8, y1 - y0));
        }

        /// <summary>Recorte da janela desenhada numa célula
        /// residencial (painel para parede lateral/prédio real).</summary>
        public static Vector4 UvWindowPanel(int v)
        {
            Layout lay = LayoutResidential(v);
            int x, y; ResidentialCell(v, out x, out y);
            float cx = lay.WindowX[0];
            int px = x + Mathf.RoundToInt((cx - lay.WindowW * 0.62f) * 1024f);
            int pw = Mathf.RoundToInt(lay.WindowW * 1.24f * 1024f);
            int py = y + Mathf.RoundToInt(
                (lay.WindowY - lay.WindowH * 0.58f) * 256f);
            int ph = Mathf.RoundToInt(lay.WindowH * 1.16f * 256f);
            return CellUv(px, py, pw, ph);
        }

        /// <summary>Recorte da placa de uma célula comercial
        /// (placa perpendicular / faixa de POI).</summary>
        public static Vector4 UvSignBand(int v)
        {
            int x, y; CommercialCell(v, out x, out y);
            // Placa ocupa o topo da célula (fração 0.74..1.0).
            return CellUv(x + 8, y + 190, 1008, 62);
        }

        // ---------- paletas assadas nas células ----------

        private static readonly Color[] ResWall =
        {
            new Color(0.96f, 0.68f, 0.10f), // amarelo-ouro
            new Color(0.13f, 0.42f, 0.88f), // azul vivo
            new Color(0.16f, 0.62f, 0.34f), // verde
            new Color(0.95f, 0.46f, 0.54f), // rosa
            new Color(0.94f, 0.46f, 0.15f), // laranja
            new Color(0.93f, 0.85f, 0.68f), // bege quente
        };
        private static readonly Color[] ResAccent =
        {
            new Color(0.10f, 0.38f, 0.72f), new Color(0.97f, 0.80f, 0.16f),
            new Color(0.96f, 0.90f, 0.78f), new Color(0.14f, 0.55f, 0.62f),
            new Color(0.12f, 0.45f, 0.78f), new Color(0.72f, 0.24f, 0.18f),
        };
        private static readonly Color[] ComWall =
        {
            new Color(0.94f, 0.92f, 0.86f), new Color(0.90f, 0.94f, 0.90f),
            new Color(0.96f, 0.88f, 0.74f), new Color(0.92f, 0.90f, 0.94f),
        };
        private static readonly Color[] ComSign =
        {
            new Color(0.80f, 0.18f, 0.14f), new Color(0.08f, 0.55f, 0.30f),
            new Color(0.88f, 0.42f, 0.10f), new Color(0.10f, 0.36f, 0.78f),
        };
        private static readonly string[] ComName =
        {
            "MERCADINHO BOA PRACA", "FARMACIA SAUDE",
            "LANCHONETE DO VALE", "PADARIA PAO QUENTE",
        };
        private static readonly string[] ComSub =
        {
            "MERCEARIA - BEBIDAS - FRIOS",
            "MEDICAMENTOS E PERFUMARIA",
            "LANCHES - SUCOS - MARMITEX",
            "PAES - BOLOS - CAFE DA MANHA",
        };
        private static readonly Color[] TwoWall =
        {
            new Color(0.15f, 0.68f, 0.72f), // turquesa
            new Color(0.56f, 0.36f, 0.78f), // lilás
            new Color(0.96f, 0.72f, 0.58f), // salmão
            new Color(0.94f, 0.90f, 0.84f), // branco quente
        };
        private static readonly Color[] TwoAccent =
        {
            new Color(0.96f, 0.80f, 0.18f), new Color(0.95f, 0.90f, 0.80f),
            new Color(0.14f, 0.50f, 0.70f), new Color(0.80f, 0.22f, 0.18f),
        };

        public static Color WallColorResidential(int v)
        {
            return ResWall[((v % 6) + 6) % 6];
        }
        public static Color AccentColorResidential(int v)
        {
            return ResAccent[((v % 6) + 6) % 6];
        }
        public static Color WallColorCommercial(int v)
        {
            return ComWall[((v % 4) + 4) % 4];
        }
        public static Color SignColorCommercial(int v)
        {
            return ComSign[((v % 4) + 4) % 4];
        }
        public static Color WallColorTwoFloor(int v)
        {
            return TwoWall[((v % 4) + 4) % 4];
        }
        public static Color AccentColorTwoFloor(int v)
        {
            return TwoAccent[((v % 4) + 4) % 4];
        }

        // ---------- layout (frações da face, p/ alinhar o 3D) ----------
        // x: 0 = esquerda de quem olha da rua, 1 = direita.
        // y: 0 = base da parede (abaixo do chão), 1 = topo.
        // Casa térrea nominal: 8,6 m x 3,8 m (parede + 0,3 enterrado).
        // Dois andares nominal: 8,6 m x 6,65 m.

        public struct Layout
        {
            public float DoorX;        // centro da porta (fração x)
            public float DoorBottom;   // fração y do pé da porta
            public float DoorTop;      // fração y do topo da porta
            public float[] WindowX;    // centros das janelas do térreo
            public float[] UpperWindowX; // centros do andar de cima
            public float WindowY;      // centro y janela térreo
            public float UpperWindowY; // centro y janela de cima
            public float WindowW;      // largura fração x
            public float WindowH;      // altura fração y
            public bool HasGrade;
            public bool HasShutters;
        }

        public static Layout LayoutResidential(int v)
        {
            v = ((v % 6) + 6) % 6;
            var lay = new Layout
            {
                DoorBottom = 0.079f, DoorTop = 0.645f,
                WindowY = 0.539f, WindowW = 0.145f, WindowH = 0.355f,
                HasGrade = v % 2 == 0, HasShutters = v % 3 == 1,
                UpperWindowX = new float[0], UpperWindowY = 0f,
            };
            switch (v % 3)
            {
                case 0:
                    lay.DoorX = 0.74f;
                    lay.WindowX = new[] { 0.20f, 0.47f };
                    break;
                case 1:
                    lay.DoorX = 0.22f;
                    lay.WindowX = new[] { 0.52f, 0.80f };
                    break;
                default:
                    lay.DoorX = 0.50f;
                    lay.WindowX = new[] { 0.18f, 0.82f };
                    break;
            }
            return lay;
        }

        public static Layout LayoutTwoFloor(int v)
        {
            v = ((v % 4) + 4) % 4;
            var lay = new Layout
            {
                DoorBottom = 0.045f, DoorTop = 0.368f,
                WindowY = 0.308f, UpperWindowY = 0.735f,
                WindowW = 0.160f, WindowH = 0.203f,
                HasGrade = v % 2 == 1, HasShutters = false,
                UpperWindowX = new[] { 0.20f, 0.50f, 0.80f },
            };
            lay.DoorX = v % 2 == 0 ? 0.76f : 0.24f;
            lay.WindowX = v % 2 == 0
                ? new[] { 0.22f, 0.48f } : new[] { 0.52f, 0.78f };
            return lay;
        }

        /// <summary>Porta de vidro do comércio (fração x do centro).</summary>
        public static float CommercialDoorX(int v)
        {
            return ((v % 4) + 4) % 4 % 2 == 0 ? 0.80f : 0.20f;
        }

        // ================= desenho =================

        private class Canvas
        {
            public readonly Color32[] Px = new Color32[Size * Size];
            public readonly byte[] Height = new byte[Size * Size];
            public readonly byte[] Rough = new byte[Size * Size];

            // Sem inicialização: as células cobrem o atlas inteiro
            // e cada pixel é desenhado pela base da parede.
            public Canvas() { }
        }

        private static byte B(float v)
        {
            return v <= 0f ? (byte)0
                : v >= 1f ? (byte)255
                : (byte)(v * 255f + 0.5f);
        }

        private static Color32 C32(Color c)
        {
            return new Color32(B(c.r), B(c.g), B(c.b), 255);
        }

        // Tiles 256x256 pré-computados: amostrar é muito mais
        // barato que hashear cada pixel (geração < 1 s no celular).
        private static float[] _grainTile, _blotchTile;

        private static void EnsureTiles()
        {
            if (_grainTile != null) return;
            _grainTile = new float[256 * 256];
            _blotchTile = new float[256 * 256];
            for (int y = 0; y < 256; y++)
                for (int x = 0; x < 256; x++)
                {
                    uint n = (uint)(x * 374761393 + y * 668265263);
                    n = (n ^ (n >> 13)) * 1274126177u;
                    _grainTile[y * 256 + x] = ((n >> 24) & 255) / 255f;
                }
            // mancha larga: value noise suave assado no tile
            for (int y = 0; y < 256; y++)
                for (int x = 0; x < 256; x++)
                    _blotchTile[y * 256 + x] = BlotchRaw(x, y);
        }

        private static float Grain(int x, int y)
        {
            return _grainTile[((y & 255) << 8) | (x & 255)];
        }

        private static float BlotchRaw(int x, int y)
        {
            int bx = x >> 5, by = y >> 5;
            float fx = (x & 31) / 32f, fy = (y & 31) / 32f;
            fx = fx * fx * (3f - 2f * fx);
            fy = fy * fy * (3f - 2f * fy);
            float a = _grainTile[((by & 7) << 8) | (bx & 7)];
            float b = _grainTile[((by & 7) << 8) | ((bx + 1) & 7)];
            float c = _grainTile[(((by + 1) & 7) << 8) | (bx & 7)];
            float d = _grainTile[(((by + 1) & 7) << 8) | ((bx + 1) & 7)];
            return Mathf.Lerp(Mathf.Lerp(a, b, fx),
                              Mathf.Lerp(c, d, fx), fy);
        }

        /// <summary>Mancha larga amostrada do tile (seed desloca).</summary>
        private static float Blotch(int x, int y, int seed)
        {
            return _blotchTile[(((y + seed * 67) & 255) << 8) |
                               ((x + seed * 131) & 255)];
        }

        private static void Fill(Canvas cv, int x, int y, int w, int h,
                                 Color color, byte height, byte rough,
                                 float grainAmp = 0.05f, int blotchSeed = -1)
        {
            int x0 = Mathf.Max(0, x), y0 = Mathf.Max(0, y);
            int x1 = Mathf.Min(Size, x + w), y1 = Mathf.Min(Size, y + h);
            for (int py = y0; py < y1; py++)
            {
                int row = py * Size;
                for (int px = x0; px < x1; px++)
                {
                    float f = 1f + (Grain(px, py) - 0.5f) * 2f * grainAmp;
                    if (blotchSeed >= 0)
                        f *= 0.90f + Blotch(px, py, blotchSeed) * 0.20f;
                    int i = row + px;
                    cv.Px[i] = new Color32(B(color.r * f), B(color.g * f),
                                           B(color.b * f), 255);
                    cv.Height[i] = height;
                    cv.Rough[i] = rough;
                }
            }
        }

        private static void Blend(Canvas cv, int x, int y, int w, int h,
                                  Color color, float alpha)
        {
            int x0 = Mathf.Max(0, x), y0 = Mathf.Max(0, y);
            int x1 = Mathf.Min(Size, x + w), y1 = Mathf.Min(Size, y + h);
            for (int py = y0; py < y1; py++)
            {
                int row = py * Size;
                for (int px = x0; px < x1; px++)
                {
                    int i = row + px;
                    Color32 p = cv.Px[i];
                    float a = alpha * (0.75f + Grain(px, py) * 0.5f);
                    cv.Px[i] = new Color32(
                        B(Mathf.Lerp(p.r / 255f, color.r, a)),
                        B(Mathf.Lerp(p.g / 255f, color.g, a)),
                        B(Mathf.Lerp(p.b / 255f, color.b, a)), 255);
                }
            }
        }

        private static void GradientV(Canvas cv, int x, int y, int w, int h,
                                      Color bottom, Color top,
                                      byte height, byte rough,
                                      float grainAmp = 0.04f)
        {
            for (int py = 0; py < h; py++)
            {
                float t = h <= 1 ? 0f : py / (float)(h - 1);
                Fill(cv, x, y + py, w, 1, Color.Lerp(bottom, top, t),
                     height, rough, grainAmp);
            }
        }

        private static void Frame(Canvas cv, int x, int y, int w, int h,
                                  int t, Color color, byte height,
                                  byte rough)
        {
            Fill(cv, x, y, w, t, color, height, rough, 0.02f);
            Fill(cv, x, y + h - t, w, t, color, height, rough, 0.02f);
            Fill(cv, x, y, t, h, color, height, rough, 0.02f);
            Fill(cv, x + w - t, y, t, h, color, height, rough, 0.02f);
        }

        private static void Ellipse(Canvas cv, int cx, int cy, int rx,
                                    int ry, Color color, float alpha)
        {
            for (int py = cy - ry; py <= cy + ry; py++)
            {
                if (py < 0 || py >= Size) continue;
                float dy = (py - cy) / (float)Mathf.Max(1, ry);
                int span = Mathf.RoundToInt(rx * Mathf.Sqrt(
                    Mathf.Max(0f, 1f - dy * dy)));
                float a = alpha * (1f - Mathf.Abs(dy) * 0.55f);
                Blend(cv, cx - span, py, span * 2, 1, color, a);
            }
        }

        private static void Streak(Canvas cv, int x, int yTop, int len,
                                   int w, Color color, float alpha,
                                   System.Random rng)
        {
            for (int i = 0; i < len; i += 4)
            {
                float t = i / (float)len;
                int drift = Mathf.RoundToInt(
                    Mathf.Sin(i * 0.05f + x) * 2f);
                Blend(cv, x + drift, yTop - i - 4, w, 4, color,
                      alpha * (1f - t * 0.75f) *
                      (0.7f + (float)rng.NextDouble() * 0.5f));
            }
        }

        private static void Crack(Canvas cv, int x, int y, int len,
                                  System.Random rng)
        {
            int px = x, py = y;
            Color dark = new Color(0.16f, 0.14f, 0.12f);
            for (int i = 0; i < len; i++)
            {
                Blend(cv, px, py, 2, 3, dark, 0.55f);
                px += rng.Next(3) - 1;
                py -= 2 + rng.Next(3);
            }
        }

        // ---------- fonte mini 5x7 (placa/número) ----------

        private static readonly Dictionary<char, string[]> Font =
            BuildFont();

        private static Dictionary<char, string[]> BuildFont()
        {
            var f = new Dictionary<char, string[]>();
            f['A'] = new[] { ".###.", "#...#", "#...#", "#####", "#...#", "#...#", "#...#" };
            f['B'] = new[] { "####.", "#...#", "#...#", "####.", "#...#", "#...#", "####." };
            f['C'] = new[] { ".####", "#....", "#....", "#....", "#....", "#....", ".####" };
            f['D'] = new[] { "####.", "#...#", "#...#", "#...#", "#...#", "#...#", "####." };
            f['E'] = new[] { "#####", "#....", "#....", "####.", "#....", "#....", "#####" };
            f['F'] = new[] { "#####", "#....", "#....", "####.", "#....", "#....", "#...." };
            f['G'] = new[] { ".####", "#....", "#....", "#.###", "#...#", "#...#", ".###." };
            f['H'] = new[] { "#...#", "#...#", "#...#", "#####", "#...#", "#...#", "#...#" };
            f['I'] = new[] { "#####", "..#..", "..#..", "..#..", "..#..", "..#..", "#####" };
            f['J'] = new[] { "..###", "...#.", "...#.", "...#.", "...#.", "#..#.", ".##.." };
            f['K'] = new[] { "#...#", "#..#.", "#.#..", "##...", "#.#..", "#..#.", "#...#" };
            f['L'] = new[] { "#....", "#....", "#....", "#....", "#....", "#....", "#####" };
            f['M'] = new[] { "#...#", "##.##", "#.#.#", "#.#.#", "#...#", "#...#", "#...#" };
            f['N'] = new[] { "#...#", "##..#", "#.#.#", "#..##", "#...#", "#...#", "#...#" };
            f['O'] = new[] { ".###.", "#...#", "#...#", "#...#", "#...#", "#...#", ".###." };
            f['P'] = new[] { "####.", "#...#", "#...#", "####.", "#....", "#....", "#...." };
            f['Q'] = new[] { ".###.", "#...#", "#...#", "#...#", "#.#.#", "#..#.", ".##.#" };
            f['R'] = new[] { "####.", "#...#", "#...#", "####.", "#.#..", "#..#.", "#...#" };
            f['S'] = new[] { ".####", "#....", "#....", ".###.", "....#", "....#", "####." };
            f['T'] = new[] { "#####", "..#..", "..#..", "..#..", "..#..", "..#..", "..#.." };
            f['U'] = new[] { "#...#", "#...#", "#...#", "#...#", "#...#", "#...#", ".###." };
            f['V'] = new[] { "#...#", "#...#", "#...#", "#...#", "#...#", ".#.#.", "..#.." };
            f['W'] = new[] { "#...#", "#...#", "#...#", "#.#.#", "#.#.#", "##.##", "#...#" };
            f['X'] = new[] { "#...#", ".#.#.", "..#..", "..#..", "..#..", ".#.#.", "#...#" };
            f['Y'] = new[] { "#...#", "#...#", ".#.#.", "..#..", "..#..", "..#..", "..#.." };
            f['Z'] = new[] { "#####", "....#", "...#.", "..#..", ".#...", "#....", "#####" };
            f['0'] = new[] { ".###.", "#..##", "#.#.#", "##..#", "#...#", "#...#", ".###." };
            f['1'] = new[] { "..#..", ".##..", "..#..", "..#..", "..#..", "..#..", "#####" };
            f['2'] = new[] { ".###.", "#...#", "....#", "..##.", ".#...", "#....", "#####" };
            f['3'] = new[] { "#####", "...#.", "..#..", "...#.", "....#", "#...#", ".###." };
            f['4'] = new[] { "...#.", "..##.", ".#.#.", "#..#.", "#####", "...#.", "...#." };
            f['5'] = new[] { "#####", "#....", "####.", "....#", "....#", "#...#", ".###." };
            f['6'] = new[] { "..##.", ".#...", "#....", "####.", "#...#", "#...#", ".###." };
            f['7'] = new[] { "#####", "....#", "...#.", "..#..", "..#..", "..#..", "..#.." };
            f['8'] = new[] { ".###.", "#...#", "#...#", ".###.", "#...#", "#...#", ".###." };
            f['9'] = new[] { ".###.", "#...#", "#...#", ".####", "....#", "...#.", ".##.." };
            f['-'] = new[] { ".....", ".....", ".....", "#####", ".....", ".....", "....." };
            f['.'] = new[] { ".....", ".....", ".....", ".....", ".....", ".##..", ".##.." };
            f[' '] = new[] { ".....", ".....", ".....", ".....", ".....", ".....", "....." };
            return f;
        }

        private static int TextWidth(string text, int scale)
        {
            return text.Length * 6 * scale - scale;
        }

        /// <summary>Texto em caixa alta; y = base. Sombra opcional
        /// deslocada (letra de placa pintada).</summary>
        private static void DrawText(Canvas cv, int x, int y, int scale,
                                     Color color, string text,
                                     bool shadow = false)
        {
            if (shadow)
                DrawText(cv, x + scale, y - scale, scale,
                         new Color(0f, 0f, 0f), text, false);
            int cx = x;
            foreach (char raw in text.ToUpperInvariant())
            {
                char ch = raw;
                // acentos viram a letra base (placa pintada à mão)
                if ("ÁÀÂÃ".IndexOf(ch) >= 0) ch = 'A';
                else if ("ÉÊ".IndexOf(ch) >= 0) ch = 'E';
                else if ("Í".IndexOf(ch) >= 0) ch = 'I';
                else if ("ÓÔÕ".IndexOf(ch) >= 0) ch = 'O';
                else if ("Ú".IndexOf(ch) >= 0) ch = 'U';
                else if (ch == 'Ç') ch = 'C';
                string[] glyph;
                if (!Font.TryGetValue(ch, out glyph)) glyph = Font[' '];
                for (int row = 0; row < 7; row++)
                {
                    int gy = y + (6 - row) * scale;
                    string line = glyph[row];
                    for (int col = 0; col < 5; col++)
                        if (line[col] == '#')
                            Fill(cv, cx + col * scale, gy, scale, scale,
                                 color, 168, 110, 0.015f);
                }
                cx += 6 * scale;
            }
        }

        private static void DrawTextCentered(Canvas cv, int cx, int y,
                                             int scale, Color color,
                                             string text, bool shadow)
        {
            DrawText(cv, cx - TextWidth(text, scale) / 2, y, scale,
                     color, text, shadow);
        }

        // ---------- peças da fachada ----------

        private static readonly Color FrameCream =
            new Color(0.95f, 0.93f, 0.88f);
        private static readonly Color GlassDark =
            new Color(0.07f, 0.13f, 0.19f);
        private static readonly Color GlassSky =
            new Color(0.42f, 0.60f, 0.74f);
        private static readonly Color Grime =
            new Color(0.24f, 0.20f, 0.15f);
        private static readonly Color Algae =
            new Color(0.22f, 0.36f, 0.20f);

        /// <summary>Parede viva: gradiente, mancha, umidade na base,
        /// barrado, faixa no topo, remendo, trinca, poeira.</summary>
        private static void DrawWallBase(Canvas cv, int x, int y, int w,
                                         int h, Color wall, Color accent,
                                         int seed, bool barrado,
                                         bool topBand)
        {
            var rng = new System.Random(seed * 7919 + 13);
            // base: reboco com mancha larga + grão + gradiente
            // (sol desbota em cima, poeira escurece embaixo) numa
            // passada só, por velocidade de geração.
            for (int py = 0; py < h; py++)
            {
                float t = py / (float)h;
                float grad = 0.88f + t * 0.17f;
                int row = (y + py) * Size;
                for (int px = 0; px < w; px++)
                {
                    int gx = x + px;
                    float f = grad *
                        (1f + (Grain(gx, y + py) - 0.5f) * 0.09f) *
                        (0.93f + Blotch(gx, y + py, seed) * 0.14f);
                    int i = row + gx;
                    cv.Px[i] = new Color32(B(wall.r * f), B(wall.g * f),
                                           B(wall.b * f), 255);
                    cv.Height[i] = 128;
                    cv.Rough[i] = 238;
                }
            }
            // manchas de umidade/poeira
            for (int i = 0; i < 7; i++)
            {
                int ex = x + rng.Next(w);
                int ey = y + rng.Next(h / 2);
                Ellipse(cv, ex, ey, 30 + rng.Next(90), 12 + rng.Next(36),
                        rng.NextDouble() < 0.4 ? Algae : Grime,
                        0.07f + (float)rng.NextDouble() * 0.10f);
            }
            // escorrimento do topo (chuva)
            for (int i = 0; i < 5; i++)
                Streak(cv, x + rng.Next(w), y + h - 4,
                       h / 3 + rng.Next(h / 3), 3 + rng.Next(7),
                       Grime, 0.16f, rng);
            // remendo de reboco mais novo
            if (rng.NextDouble() < 0.75)
            {
                int rw = w / 6 + rng.Next(w / 5);
                int rh = h / 5 + rng.Next(h / 4);
                int rx = x + rng.Next(Mathf.Max(1, w - rw));
                int ry = y + h / 4 + rng.Next(Mathf.Max(1, h / 2));
                Fill(cv, rx, ry, rw, rh, wall * 1.10f, 133, 240,
                     0.06f, seed + 40);
                Frame(cv, rx, ry, rw, rh, 2, wall * 0.82f, 120, 240);
            }
            // tijolo aparente onde o reboco caiu
            if (rng.NextDouble() < 0.45)
            {
                int bw = 46 + rng.Next(60), bh = 26 + rng.Next(30);
                int bx = x + rng.Next(Mathf.Max(1, w - bw));
                int by = y + rng.Next(Mathf.Max(1, h / 3));
                Color brick = new Color(0.62f, 0.34f, 0.24f);
                Fill(cv, bx, by, bw, bh, brick, 118, 245, 0.08f);
                for (int row = 0; row < bh; row += 7)
                    Fill(cv, bx, by + row, bw, 2,
                         new Color(0.78f, 0.70f, 0.60f), 122, 245, 0.05f);
                for (int row = 0; row < bh / 7; row++)
                    for (int col = (row % 2) * 11; col < bw; col += 22)
                        Fill(cv, bx + col, by + row * 7, 2, 7,
                             new Color(0.78f, 0.70f, 0.60f), 122, 245,
                             0.05f);
                Frame(cv, bx - 2, by - 2, bw + 4, bh + 4, 3,
                      wall * 0.9f, 130, 240);
            }
            // trincas
            for (int i = 0; i < 3; i++)
                Crack(cv, x + rng.Next(w), y + h / 2 + rng.Next(h / 2),
                      14 + rng.Next(22), rng);
            // barrado (faixa escura lavável na base) + rodapé sujo
            if (barrado)
            {
                int bh = Mathf.RoundToInt(h * 0.27f);
                Color bar = Color.Lerp(wall, accent, 0.55f) * 0.78f;
                Fill(cv, x, y, w, bh, bar, 138, 242, 0.05f, seed + 9);
                Fill(cv, x, y + bh - 3, w, 3, bar * 1.22f, 146, 238,
                     0.03f);
                for (int i = 0; i < 9; i++)
                    Ellipse(cv, x + rng.Next(w), y + rng.Next(bh / 2 + 4),
                            18 + rng.Next(50), 6 + rng.Next(14),
                            rng.NextDouble() < 0.5 ? Algae : Grime, 0.20f);
                // respingo de lama na base
                for (int i = 0; i < 130; i++)
                    Blend(cv, x + rng.Next(w), y + rng.Next(16),
                          2 + rng.Next(5), 2, Grime, 0.35f);
            }
            // faixa de cor no topo + sombra do beiral
            if (topBand)
            {
                int bh = Mathf.Max(10, h / 14);
                Fill(cv, x, y + h - bh, w, bh, accent, 140, 232,
                     0.04f, seed + 3);
                Fill(cv, x, y + h - bh - 3, w, 3, accent * 0.8f, 132,
                     236, 0.03f);
            }
            for (int i = 0; i < 12; i++)
                Blend(cv, x, y + h - 12 + i, w, 1, Color.black,
                      0.30f * (i / 12f));
            // fundação enterrada (embaixo da linha do chão)
            Fill(cv, x, y, w, Mathf.Max(6, h / 16),
                 new Color(0.42f, 0.40f, 0.37f), 120, 248, 0.07f);
        }

        /// <summary>Janela completa: esquadria, vidro com reflexo,
        /// cortina, cruzeta, grade, soleira e escorrimento.</summary>
        private static void DrawWindow(Canvas cv, int cx, int cy, int w,
                                       int h, Color accent, int seed,
                                       bool grade, bool shutters)
        {
            var rng = new System.Random(seed * 104729 + 7);
            int x = cx - w / 2, y = cy - h / 2;
            // sombra de contato na parede
            Blend(cv, x - 5, y - 7, w + 10, h + 12, Color.black, 0.22f);
            // venezianas laterais
            if (shutters)
            {
                for (int s = -1; s <= 1; s += 2)
                {
                    int sx = s < 0 ? x - w / 3 - 4 : x + w + 4;
                    Fill(cv, sx, y, w / 3, h, accent, 150, 190, 0.04f);
                    for (int ly = y + 4; ly < y + h - 3; ly += 6)
                        Fill(cv, sx + 2, ly, w / 3 - 4, 2, accent * 0.68f,
                             142, 200, 0.03f);
                    Frame(cv, sx, y, w / 3, h, 3, accent * 0.82f, 158,
                          180);
                }
            }
            // esquadria saliente + vão escuro recuado
            Fill(cv, x, y, w, h, FrameCream, 178, 165, 0.025f);
            int inset = Mathf.Max(5, w / 16);
            Fill(cv, x + inset, y + inset, w - inset * 2, h - inset * 2,
                 new Color(0.10f, 0.10f, 0.11f), 96, 120, 0.02f);
            int gx = x + inset + 3, gy = y + inset + 3;
            int gw = w - (inset + 3) * 2, gh = h - (inset + 3) * 2;
            // vidro: céu em cima, interior escuro embaixo
            GradientV(cv, gx, gy, gw, gh, GlassDark, GlassSky, 88, 34,
                      0.015f);
            // cortina (metade da janela, dobras verticais)
            Color curtain = seed % 3 == 0
                ? new Color(0.94f, 0.90f, 0.82f)
                : seed % 3 == 1
                    ? Color.Lerp(accent, Color.white, 0.55f)
                    : new Color(0.88f, 0.78f, 0.66f);
            int cw = gw * (38 + rng.Next(25)) / 100;
            int cx0 = rng.NextDouble() < 0.5 ? gx : gx + gw - cw;
            for (int px = 0; px < cw; px++)
            {
                float fold = 0.82f + 0.18f *
                    Mathf.Sin(px * 0.55f + seed);
                Fill(cv, cx0 + px, gy, 1, gh, curtain * fold, 104, 225,
                     0.02f);
            }
            Blend(cv, cx0, gy + gh - 8, cw, 8, Color.black, 0.18f);
            // reflexo diagonal do céu no vidro livre
            for (int i = 0; i < gw; i += 3)
            {
                int ry = gy + gh - i / 2;
                if (ry > gy + 6)
                    Blend(cv, gx + i, ry - 16, 3, 16, Color.white, 0.16f);
            }
            // cruzeta + folha de correr
            Fill(cv, cx - 2, gy, 4, gh, FrameCream, 172, 160, 0.02f);
            Fill(cv, gx, cy - 2, gw, 4, FrameCream, 172, 160, 0.02f);
            Frame(cv, x + inset, y + inset, w - inset * 2,
                  h - inset * 2, 3, FrameCream * 0.92f, 170, 165);
            // grade de proteção com sombra deslocada
            if (grade)
            {
                Color bar = new Color(0.16f, 0.16f, 0.18f);
                for (int bx = x + 6; bx < x + w - 4; bx += 13)
                {
                    Blend(cv, bx + 3, y + 2, 3, h - 4, Color.black,
                          0.25f);
                    Fill(cv, bx, y + 3, 3, h - 6, bar, 196, 105, 0.02f);
                }
                Fill(cv, x + 3, cy - 2, w - 6, 4, bar, 196, 105, 0.02f);
                Fill(cv, x + 3, y + h - 9, w - 6, 4, bar, 196, 105,
                     0.02f);
            }
            // soleira + escorrimento embaixo
            Fill(cv, x - 6, y - 8, w + 12, 8,
                 new Color(0.88f, 0.86f, 0.81f), 186, 220, 0.04f);
            Fill(cv, x - 6, y - 10, w + 12, 2,
                 new Color(0.55f, 0.53f, 0.49f), 150, 235, 0.04f);
            Streak(cv, cx - w / 4, y - 10, 26 + rng.Next(30), 5,
                   Grime, 0.20f, rng);
            Streak(cv, cx + w / 5, y - 10, 18 + rng.Next(24), 4,
                   Grime, 0.16f, rng);
        }

        /// <summary>Porta com batente, almofadas, maçaneta, número.</summary>
        private static void DrawDoor(Canvas cv, int cx, int yBottom,
                                     int w, int h, Color doorColor,
                                     int number, int seed)
        {
            int x = cx - w / 2;
            Blend(cv, x - 5, yBottom - 4, w + 10, h + 8, Color.black,
                  0.22f);
            Fill(cv, x - 5, yBottom, w + 10, h + 6, FrameCream, 176,
                 170, 0.025f);
            GradientV(cv, x, yBottom, w, h, doorColor * 0.82f,
                      doorColor * 1.05f, 118, 118, 0.03f);
            // almofadas (moldura em relevo)
            Frame(cv, x + 9, yBottom + h / 2 + 8, w - 18, h / 2 - 22,
                  4, doorColor * 0.72f, 132, 125);
            Frame(cv, x + 9, yBottom + 12, w - 18, h / 2 - 26,
                  4, doorColor * 0.72f, 132, 125);
            // postigo com grade no topo
            int pw = w / 2, ph = h / 6;
            Fill(cv, cx - pw / 2, yBottom + h - ph - 14, pw, ph,
                 GlassDark, 92, 40, 0.02f);
            for (int bx = cx - pw / 2 + 4; bx < cx + pw / 2 - 2; bx += 9)
                Fill(cv, bx, yBottom + h - ph - 14, 3, ph,
                     new Color(0.16f, 0.16f, 0.18f), 190, 105, 0.02f);
            // maçaneta + fechadura + chute na base
            Fill(cv, x + w - 16, yBottom + h / 2 - 3, 9, 6,
                 new Color(0.82f, 0.72f, 0.34f), 200, 60, 0.02f);
            Blend(cv, x + 3, yBottom + 2, w - 6, 12, Color.black, 0.20f);
            // placa do número ao lado da porta
            int nx = x + w + 12, ny = yBottom + h - 42;
            Fill(cv, nx, ny, 60, 34, new Color(0.10f, 0.30f, 0.66f),
                 168, 90, 0.02f);
            Frame(cv, nx, ny, 60, 34, 3, Color.white, 176, 90);
            string num = number.ToString();
            DrawTextCentered(cv, nx + 30, ny + 10, 2, Color.white, num,
                             false);
            // tapete/degrau sombra
            Blend(cv, x - 8, yBottom - 6, w + 16, 6, Color.black, 0.28f);
        }

        private static void DrawResidential(Canvas cv, int v)
        {
            int x, y; ResidentialCell(v, out x, out y);
            const int w = 1024, h = 256;
            Color wall = ResWall[v], accent = ResAccent[v];
            DrawWallBase(cv, x, y, w, h, wall, accent, 100 + v,
                         true, true);
            Layout lay = LayoutResidential(v);
            int doorCx = x + Mathf.RoundToInt(lay.DoorX * w);
            int doorY = y + Mathf.RoundToInt(lay.DoorBottom * h);
            int doorH = Mathf.RoundToInt((lay.DoorTop - lay.DoorBottom) * h);
            Color door = v % 3 == 0 ? accent
                : v % 3 == 1 ? new Color(0.42f, 0.26f, 0.15f)
                : new Color(0.20f, 0.20f, 0.22f);
            DrawDoor(cv, doorCx, doorY, 104, doorH, door,
                     47 + v * 83, 200 + v);
            int winW = Mathf.RoundToInt(lay.WindowW * w);
            int winH = Mathf.RoundToInt(lay.WindowH * h);
            int winY = y + Mathf.RoundToInt(lay.WindowY * h);
            foreach (float fx in lay.WindowX)
                DrawWindow(cv, x + Mathf.RoundToInt(fx * w), winY,
                           winW, winH, accent, 300 + v * 17 +
                           Mathf.RoundToInt(fx * 100f),
                           lay.HasGrade, lay.HasShutters);
            // medidor de luz + caixa de correio desenhados
            int mx = x + (lay.DoorX > 0.5f ? 36 : w - 76);
            Fill(cv, mx, y + 96, 40, 54, new Color(0.86f, 0.85f, 0.82f),
                 170, 150, 0.03f);
            Fill(cv, mx + 8, y + 122, 24, 18, GlassDark, 150, 60, 0.02f);
            Frame(cv, mx, y + 96, 40, 54, 3,
                  new Color(0.55f, 0.54f, 0.52f), 176, 150);
        }

        private static void DrawTwoFloor(Canvas cv, int v)
        {
            int x = v * 512, y = 256;
            const int w = 512, h = 512;
            Color wall = TwoWall[v], accent = TwoAccent[v];
            DrawWallBase(cv, x, y, w, h, wall, accent, 400 + v,
                         true, true);
            // faixa entre andares
            int bandY = y + Mathf.RoundToInt(h * 0.505f);
            Fill(cv, x, bandY, w, 16, accent, 150, 200, 0.04f);
            Blend(cv, x, bandY - 8, w, 8, Color.black, 0.20f);
            Layout lay = LayoutTwoFloor(v);
            int doorCx = x + Mathf.RoundToInt(lay.DoorX * w);
            int doorY = y + Mathf.RoundToInt(lay.DoorBottom * h);
            int doorH = Mathf.RoundToInt((lay.DoorTop - lay.DoorBottom) * h);
            DrawDoor(cv, doorCx, doorY, 58, doorH,
                     v % 2 == 0 ? accent : new Color(0.36f, 0.22f, 0.13f),
                     112 + v * 67, 500 + v);
            int winW = Mathf.RoundToInt(lay.WindowW * w);
            int winH = Mathf.RoundToInt(lay.WindowH * h);
            foreach (float fx in lay.WindowX)
                DrawWindow(cv, x + Mathf.RoundToInt(fx * w),
                           y + Mathf.RoundToInt(lay.WindowY * h),
                           winW, winH, accent, 600 + v * 31 +
                           Mathf.RoundToInt(fx * 100f), lay.HasGrade,
                           false);
            foreach (float fx in lay.UpperWindowX)
                DrawWindow(cv, x + Mathf.RoundToInt(fx * w),
                           y + Mathf.RoundToInt(lay.UpperWindowY * h),
                           winW, winH, accent, 700 + v * 31 +
                           Mathf.RoundToInt(fx * 100f), false, v == 2);
        }

        private static void DrawCommercial(Canvas cv, int v)
        {
            int x, y; CommercialCell(v, out x, out y);
            const int w = 1024, h = 256;
            Color wall = ComWall[v], sign = ComSign[v];
            var rng = new System.Random(900 + v * 37);
            DrawWallBase(cv, x, y, w, h, wall, sign, 800 + v,
                         false, false);
            // ---- placa (topo da célula) ----
            int signY = y + 190, signH = 66;
            GradientV(cv, x + 6, signY, w - 12, signH, sign * 0.82f,
                      sign * 1.08f, 164, 92, 0.02f);
            Fill(cv, x + 6, signY, w - 12, 7, Color.white, 172, 90,
                 0.02f);
            Frame(cv, x + 6, signY, w - 12, signH, 4, sign * 0.66f,
                  170, 95);
            int scale = TextWidth(ComName[v], 5) > w - 160 ? 4 : 5;
            DrawTextCentered(cv, x + w / 2, signY + 26, scale,
                             Color.white, ComName[v], true);
            DrawTextCentered(cv, x + w / 2, signY + 9, 2,
                             new Color(1f, 0.94f, 0.78f), ComSub[v],
                             false);
            // sombra da placa sobre a vitrine
            Blend(cv, x, signY - 12, w, 12, Color.black, 0.30f);

            // ---- vitrine + porta de vidro ----
            bool doorRight = CommercialDoorX(v) > 0.5f;
            int shopY = y + 18, shopH = 160;
            int doorW = 150;
            int doorX = doorRight ? x + w - doorW - 26 : x + 26;
            int vitX = doorRight ? x + 26 : x + doorW + 52;
            int vitW = w - doorW - 104;
            // vão escuro do interior
            Fill(cv, vitX - 6, shopY - 6, vitW + 12, shopH + 12,
                 FrameCream, 176, 165, 0.025f);
            GradientV(cv, vitX, shopY, vitW, shopH,
                      new Color(0.13f, 0.11f, 0.09f),
                      new Color(0.30f, 0.27f, 0.22f), 86, 150, 0.02f);
            // prateleiras com mercadoria colorida
            Color[] goods =
            {
                new Color(0.88f, 0.30f, 0.20f), new Color(0.20f, 0.55f, 0.85f),
                new Color(0.95f, 0.75f, 0.20f), new Color(0.25f, 0.70f, 0.35f),
                new Color(0.92f, 0.55f, 0.15f), new Color(0.90f, 0.88f, 0.84f),
                new Color(0.65f, 0.30f, 0.70f), new Color(0.85f, 0.45f, 0.55f),
            };
            for (int shelf = 0; shelf < 3; shelf++)
            {
                int sy = shopY + 26 + shelf * 46;
                Fill(cv, vitX + 10, sy - 5, vitW - 20, 5,
                     new Color(0.62f, 0.58f, 0.52f), 120, 200, 0.03f);
                for (int px = vitX + 14; px < vitX + vitW - 34;
                     px += 24 + rng.Next(14))
                {
                    int gw = 15 + rng.Next(13);
                    int gh = 24 + rng.Next(15);
                    Color g = goods[rng.Next(goods.Length)];
                    Fill(cv, px, sy, gw, gh, g * 0.82f, 108, 170, 0.05f);
                    Fill(cv, px, sy + gh - 7, gw, 7,
                         Color.Lerp(g, Color.white, 0.55f), 112, 160,
                         0.03f);
                }
            }
            // freezer / balcão na frente da vitrine
            int frW = vitW / 3;
            Fill(cv, vitX + vitW - frW - 12, shopY + 4, frW, 52,
                 new Color(0.90f, 0.92f, 0.94f), 130, 90, 0.02f);
            Fill(cv, vitX + vitW - frW - 4, shopY + 34, frW - 16, 16,
                 GlassSky, 96, 35, 0.02f);
            Blend(cv, vitX, shopY, vitW, shopH,
                  new Color(0.16f, 0.26f, 0.36f), 0.14f);
            // vidro por cima de tudo: reflexo + cartazes de preço
            for (int i = 0; i < vitW; i += 4)
            {
                int ry = shopY + shopH - i / 3;
                if (ry > shopY + 30)
                    Blend(cv, vitX + i, ry - 26, 4, 26, Color.white,
                          0.13f);
            }
            for (int i = 0; i < 3; i++)
            {
                int px = vitX + 30 + i * (vitW / 3);
                Fill(cv, px, shopY + shopH - 52, 56, 40,
                     new Color(0.97f, 0.94f, 0.80f), 140, 200, 0.02f);
                DrawTextCentered(cv, px + 28, shopY + shopH - 34, 2,
                                 new Color(0.78f, 0.16f, 0.12f),
                                 "OFERTA", false);
                Fill(cv, px + 8, shopY + shopH - 46, 40, 4,
                     new Color(0.30f, 0.28f, 0.26f), 142, 200, 0.02f);
            }
            // montantes da vitrine
            for (int i = 0; i <= 4; i++)
                Fill(cv, vitX + i * vitW / 4 - 3, shopY, 6, shopH,
                     FrameCream, 178, 160, 0.02f);

            // porta de vidro com puxador e placa ABERTO
            Fill(cv, doorX - 6, shopY - 6, doorW + 12, shopH + 12,
                 FrameCream, 176, 165, 0.025f);
            GradientV(cv, doorX, shopY, doorW, shopH, GlassDark,
                      GlassSky, 88, 32, 0.015f);
            Blend(cv, doorX + 12, shopY + 20, 34, shopH - 50,
                  Color.white, 0.14f);
            Fill(cv, doorX + (doorRight ? 14 : doorW - 22),
                 shopY + 62, 8, 52, new Color(0.78f, 0.79f, 0.81f),
                 196, 55, 0.02f);
            Fill(cv, doorX + doorW / 2 - 44, shopY + shopH - 40, 88, 26,
                 new Color(0.10f, 0.55f, 0.28f), 150, 120, 0.02f);
            DrawTextCentered(cv, doorX + doorW / 2,
                             shopY + shopH - 33, 2, Color.white,
                             "ABERTO", false);
            // barrado + sujeira na base do comércio
            Fill(cv, x, y, w, 16, sign * 0.75f, 140, 235, 0.05f);
            for (int i = 0; i < 90; i++)
                Blend(cv, x + rng.Next(w), y + rng.Next(14),
                      2 + rng.Next(5), 2, Grime, 0.32f);
        }

        private static void DrawPlain(Canvas cv, int v)
        {
            int x = v * 512, y = 0;
            const int w = 512, h = 256;
            // neutro: a cor vem do vértice
            Color wall = new Color(0.96f, 0.95f, 0.93f);
            Color accent = new Color(0.52f, 0.52f, 0.52f);
            DrawWallBase(cv, x, y, w, h, wall, accent, 1100 + v,
                         true, v != 3);
            var rng = new System.Random(1200 + v * 53);
            if (v == 1)
            {
                // faixa de azulejo (grade clara; o tom vem do vértice)
                int ty = y + 96, th = 58;
                Fill(cv, x, ty, w, th, new Color(0.82f, 0.86f, 0.88f),
                     150, 70, 0.015f);
                for (int gx = x; gx < x + w; gx += 26)
                    Fill(cv, gx, ty, 2, th, new Color(0.55f, 0.58f, 0.60f),
                         140, 120, 0.02f);
                for (int gy = ty; gy < ty + th; gy += 19)
                    Fill(cv, x, gy, w, 2, new Color(0.55f, 0.58f, 0.60f),
                         140, 120, 0.02f);
                Blend(cv, x, ty - 7, w, 7, Color.black, 0.16f);
            }
            else if (v == 2)
            {
                // pichação/grafite discreto no muro
                Color[] spray =
                {
                    new Color(0.55f, 0.55f, 0.58f),
                    new Color(0.40f, 0.40f, 0.44f),
                    new Color(0.68f, 0.68f, 0.70f),
                };
                for (int s = 0; s < 3; s++)
                {
                    int sx = x + 40 + rng.Next(w - 220);
                    int sy = y + 84 + rng.Next(70);
                    for (int i = 0; i < 90; i++)
                    {
                        int px = sx + i * 2;
                        int py = sy + Mathf.RoundToInt(
                            Mathf.Sin(i * 0.16f + s * 2f) * 16f +
                            Mathf.Sin(i * 0.045f) * 10f);
                        Blend(cv, px, py, 5, 5, spray[s], 0.5f);
                    }
                }
            }
            else if (v == 3)
            {
                // muro sem faixa: chapim claro + umidade forte
                Fill(cv, x, y + h - 14, w, 14,
                     new Color(0.90f, 0.88f, 0.84f), 168, 220, 0.04f);
                for (int i = 0; i < 8; i++)
                    Streak(cv, x + rng.Next(w), y + h - 16,
                           60 + rng.Next(90), 4 + rng.Next(8),
                           Algae, 0.20f, rng);
            }
        }

        // ---------- geração das texturas ----------

        private static void Ensure()
        {
            if (_albedo != null) return;
            EnsureTiles();
            var cv = new Canvas();
            for (int v = 0; v < ResidentialCount; v++)
                DrawResidential(cv, v);
            for (int v = 0; v < CommercialCount; v++)
                DrawCommercial(cv, v);
            for (int v = 0; v < TwoFloorCount; v++)
                DrawTwoFloor(cv, v);
            for (int v = 0; v < PlainCount; v++)
                DrawPlain(cv, v);

            _albedo = new Texture2D(Size, Size, TextureFormat.RGBA32,
                                    true, false);
            _albedo.name = "FachadasAtlas";
            _albedo.SetPixels32(cv.Px);
            _albedo.wrapMode = TextureWrapMode.Clamp;
            _albedo.filterMode = FilterMode.Trilinear;
            _albedo.anisoLevel = 16;
            _albedo.mipMapBias = -0.2f;
            _albedo.Apply(true, true);

            // normal + roughness em resolução cheia (2048²): relevo
            // da esquadria/grade nítido de perto (ordem do João:
            // gráfico máximo, sem economizar).
            const int half = Size;
            var npx = new Color32[half * half];
            var rpx = new Color32[half * half];
            byte[] height = cv.Height;
            byte[] roughArr = cv.Rough;
            for (int py = 0; py < half; py++)
            {
                int row = py * Size;
                int rowUp = (py < Size - 1 ? py + 1 : py) * Size;
                int rowDn = (py > 0 ? py - 1 : py) * Size;
                for (int px = 0; px < half; px++)
                {
                    int xl = px > 0 ? px - 1 : px;
                    int xr = px < Size - 1 ? px + 1 : px;
                    float dx = (height[row + xr] - height[row + xl])
                               / 255f * 2.4f;
                    float dy = (height[rowUp + px] - height[rowDn + px])
                               / 255f * 2.4f;
                    float inv = 1f / Mathf.Sqrt(dx * dx + dy * dy + 1f);
                    int i = row + px;
                    npx[i] = new Color32(
                        B(-dx * inv * 0.5f + 0.5f),
                        B(-dy * inv * 0.5f + 0.5f),
                        B(inv * 0.5f + 0.5f), 255);
                    byte rough = roughArr[i];
                    rpx[i] = new Color32(rough, rough, rough, 255);
                }
            }
            _normal = new Texture2D(half, half, TextureFormat.RGBA32,
                                    true, true);
            _normal.name = "FachadasNormal";
            _normal.SetPixels32(npx);
            _normal.wrapMode = TextureWrapMode.Clamp;
            _normal.filterMode = FilterMode.Trilinear;
            _normal.anisoLevel = 8;
            _normal.Apply(true, true);

            _roughness = new Texture2D(half, half,
                                       TextureFormat.RGBA32, true, true);
            _roughness.name = "FachadasRoughness";
            _roughness.SetPixels32(rpx);
            _roughness.wrapMode = TextureWrapMode.Clamp;
            _roughness.filterMode = FilterMode.Trilinear;
            _roughness.anisoLevel = 8;
            _roughness.Apply(true, true);
        }

    }
}
