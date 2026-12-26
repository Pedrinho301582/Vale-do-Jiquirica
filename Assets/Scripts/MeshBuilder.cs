using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace GemeoDigital
{
    /// <summary>
    /// Acumula triângulos com cor, normal e UV por vértice e gera meshes
    /// combinadas (chunks de até ~60 mil vértices, limite seguro mobile).
    /// v0.3: UV planar automático a partir da posição+normal (textura
    /// PBR assenta em qualquer caixa/parede sem UV manual) e UV
    /// explícito para ruas/terreno (u atravessa, v acompanha o traçado).
    /// Tangentes são recalculadas no fim (normal map precisa delas).
    /// </summary>
    public class MeshBuilder
    {
        private readonly List<Vector3> _verts = new List<Vector3>();
        private readonly List<Vector3> _normals = new List<Vector3>();
        private readonly List<Color> _colors = new List<Color>();
        private readonly List<Vector2> _uvs = new List<Vector2>();
        private readonly List<int> _tris = new List<int>();
        private readonly List<Mesh> _finished = new List<Mesh>();
        private const int MaxVertsPerMesh = 60000;

        /// <summary>Se &gt; 0, divide a geometria em células quadradas
        /// deste tamanho (metros) para o Unity descartar (culling) o que
        /// está longe/fora da tela. Essencial no celular.</summary>
        public float CellSize;

        /// <summary>UV planar: 1 tile de textura a cada 1/UvScale metros
        /// (0.25 = tile de 4 m, bom para reboco/asfalto).</summary>
        public float UvScale = 0.25f;

        private Dictionary<long, MeshBuilder> _cells;

        public int VertexCount
        {
            get
            {
                int total = _verts.Count;
                if (_cells != null)
                    foreach (KeyValuePair<long, MeshBuilder> p in _cells)
                        total += p.Value.VertexCount;
                return total;
            }
        }

        private Vector2 PlanarUv(Vector3 p, Vector3 normal)
        {
            float ax = Mathf.Abs(normal.x);
            float ay = Mathf.Abs(normal.y);
            float az = Mathf.Abs(normal.z);
            Vector2 uv;
            if (ay >= ax && ay >= az) uv = new Vector2(p.x, p.z);
            else if (ax >= az) uv = new Vector2(p.z, p.y);
            else uv = new Vector2(p.x, p.y);
            return uv * UvScale;
        }

        public void AddTriangle(Vector3 a, Vector3 b, Vector3 c,
                                Color color, Vector3 normal)
        {
            AddTriangleUv(a, b, c, color, normal,
                          PlanarUv(a, normal), PlanarUv(b, normal),
                          PlanarUv(c, normal));
        }

        public void AddTriangleUv(Vector3 a, Vector3 b, Vector3 c,
                                  Color color, Vector3 normal,
                                  Vector2 uvA, Vector2 uvB, Vector2 uvC)
        {
            AddTriangleShaded(a, b, c, color, color, color,
                              normal, normal, normal, uvA, uvB, uvC);
        }

        /// <summary>Triangulo com cor e normal por vertice (v0.5):
        /// terreno suave sem facetas de cor/luz entre celulas.</summary>
        public void AddTriangleShaded(Vector3 a, Vector3 b, Vector3 c,
                                      Color colorA, Color colorB, Color colorC,
                                      Vector3 normalA, Vector3 normalB,
                                      Vector3 normalC,
                                      Vector2 uvA, Vector2 uvB, Vector2 uvC)
        {
            if (CellSize > 0f)
            {
                Vector3 centroid = (a + b + c) / 3f;
                long cx = Mathf.FloorToInt(centroid.x / CellSize) + 10000;
                long cz = Mathf.FloorToInt(centroid.z / CellSize) + 10000;
                long key = cx * 100000L + cz;
                if (_cells == null) _cells = new Dictionary<long, MeshBuilder>();
                MeshBuilder cell;
                if (!_cells.TryGetValue(key, out cell))
                {
                    cell = new MeshBuilder { UvScale = UvScale };
                    _cells[key] = cell;
                }
                cell.AddTriangleShaded(a, b, c, colorA, colorB, colorC,
                                       normalA, normalB, normalC,
                                       uvA, uvB, uvC);
                return;
            }
            if (_verts.Count + 3 > MaxVertsPerMesh) Flush();
            int i = _verts.Count;
            _verts.Add(a); _verts.Add(b); _verts.Add(c);
            _normals.Add(normalA); _normals.Add(normalB); _normals.Add(normalC);
            _colors.Add(colorA); _colors.Add(colorB); _colors.Add(colorC);
            _uvs.Add(uvA); _uvs.Add(uvB); _uvs.Add(uvC);
            _tris.Add(i); _tris.Add(i + 1); _tris.Add(i + 2);
        }

        /// <summary>Quadrilatero a-b-c-d com cor/normal/UV por vertice.</summary>
        public void AddQuadShaded(Vector3 a, Vector3 b, Vector3 c, Vector3 d,
                                  Color colorA, Color colorB,
                                  Color colorC, Color colorD,
                                  Vector3 normalA, Vector3 normalB,
                                  Vector3 normalC, Vector3 normalD,
                                  Vector2 uvA, Vector2 uvB,
                                  Vector2 uvC, Vector2 uvD)
        {
            AddTriangleShaded(a, b, c, colorA, colorB, colorC,
                              normalA, normalB, normalC, uvA, uvB, uvC);
            AddTriangleShaded(a, c, d, colorA, colorC, colorD,
                              normalA, normalC, normalD, uvA, uvC, uvD);
        }

        /// <summary>Quadrilátero a-b-c-d (em ordem ao redor da forma).</summary>
        public void AddQuad(Vector3 a, Vector3 b, Vector3 c, Vector3 d,
                            Color color, Vector3 normal)
        {
            AddTriangle(a, b, c, color, normal);
            AddTriangle(a, c, d, color, normal);
        }

        public void AddQuadUv(Vector3 a, Vector3 b, Vector3 c, Vector3 d,
                              Color color, Vector3 normal,
                              Vector2 uvA, Vector2 uvB, Vector2 uvC, Vector2 uvD)
        {
            AddTriangleUv(a, b, c, color, normal, uvA, uvB, uvC);
            AddTriangleUv(a, c, d, color, normal, uvA, uvC, uvD);
        }

        /// <summary>Caixa alinhada aos eixos, centrada em "center".</summary>
        public void AddBox(Vector3 center, Vector3 size, Color color)
        {
            AddBox(center, size, color, color);
        }

        /// <summary>Caixa com cor de topo diferente das laterais.</summary>
        public void AddBox(Vector3 center, Vector3 size,
                           Color sideColor, Color topColor)
        {
            Vector3 h = size * 0.5f;
            Vector3 p000 = center + new Vector3(-h.x, -h.y, -h.z);
            Vector3 p100 = center + new Vector3( h.x, -h.y, -h.z);
            Vector3 p110 = center + new Vector3( h.x, -h.y,  h.z);
            Vector3 p010 = center + new Vector3(-h.x, -h.y,  h.z);
            Vector3 p001 = center + new Vector3(-h.x,  h.y, -h.z);
            Vector3 p101 = center + new Vector3( h.x,  h.y, -h.z);
            Vector3 p111 = center + new Vector3( h.x,  h.y,  h.z);
            Vector3 p011 = center + new Vector3(-h.x,  h.y,  h.z);

            AddQuad(p001, p011, p111, p101, topColor, Vector3.up);          // topo
            AddQuad(p100, p110, p010, p000, sideColor, Vector3.down);       // base
            AddQuad(p010, p110, p111, p011, sideColor, Vector3.forward);    // frente +Z
            AddQuad(p100, p000, p001, p101, sideColor, Vector3.back);       // trás -Z
            AddQuad(p110, p100, p101, p111, sideColor, Vector3.right);      // direita +X
            AddQuad(p000, p010, p011, p001, sideColor, Vector3.left);       // esquerda -X
        }

        /// <summary>
        /// Caixa com topo menor e deslocado (cabine de carro, telhado etc.).
        /// bottom/top são retângulos (centro + tamanho no plano XZ).
        /// </summary>
        public void AddTaperedBox(Vector3 bottomCenter, Vector2 bottomSize,
                                  Vector3 topCenter, Vector2 topSize, Color color)
        {
            Vector3 b0 = bottomCenter + new Vector3(-bottomSize.x / 2, 0, -bottomSize.y / 2);
            Vector3 b1 = bottomCenter + new Vector3( bottomSize.x / 2, 0, -bottomSize.y / 2);
            Vector3 b2 = bottomCenter + new Vector3( bottomSize.x / 2, 0,  bottomSize.y / 2);
            Vector3 b3 = bottomCenter + new Vector3(-bottomSize.x / 2, 0,  bottomSize.y / 2);
            Vector3 t0 = topCenter + new Vector3(-topSize.x / 2, 0, -topSize.y / 2);
            Vector3 t1 = topCenter + new Vector3( topSize.x / 2, 0, -topSize.y / 2);
            Vector3 t2 = topCenter + new Vector3( topSize.x / 2, 0,  topSize.y / 2);
            Vector3 t3 = topCenter + new Vector3(-topSize.x / 2, 0,  topSize.y / 2);

            AddQuad(t0, t3, t2, t1, color, Vector3.up);
            AddQuad(b3, b2, t2, t3, color, Vector3.forward);
            AddQuad(b1, b0, t0, t1, color, Vector3.back);
            AddQuad(b2, b1, t1, t2, color, Vector3.right);
            AddQuad(b0, b3, t3, t0, color, Vector3.left);
        }

        /// <summary>
        /// Caixa orientada (casa virada para a rua). right/forward são
        /// direções horizontais normalizadas; size = (largura, altura, fundo).
        /// A base fica em baseCenter.y e sobe size.y.
        /// </summary>
        public void AddOrientedBox(Vector3 baseCenter, Vector3 right,
                                   Vector3 forward, Vector3 size,
                                   Color sideColor, Color topColor)
        {
            Vector3 r = right * (size.x * 0.5f);
            Vector3 f = forward * (size.z * 0.5f);
            Vector3 up = Vector3.up * size.y;
            Vector3 b0 = baseCenter - r - f;
            Vector3 b1 = baseCenter + r - f;
            Vector3 b2 = baseCenter + r + f;
            Vector3 b3 = baseCenter - r + f;
            Vector3 t0 = b0 + up, t1 = b1 + up, t2 = b2 + up, t3 = b3 + up;

            AddQuad(t0, t3, t2, t1, topColor, Vector3.up);
            AddQuad(b3, b2, t2, t3, sideColor, forward);
            AddQuad(b1, b0, t0, t1, sideColor, -forward);
            AddQuad(b2, b1, t1, t2, sideColor * 0.92f, right);
            AddQuad(b0, b3, t3, t0, sideColor * 0.92f, -right);
        }

        /// <summary>Cilindro vertical (tronco, poste, caixa d'água).
        /// topRadius &lt; 0 = mesmo raio em cima (sem afunilar).</summary>
        public void AddCylinder(Vector3 baseCenter, float radius, float height,
                                int segments, Color color, float topRadius = -1f)
        {
            if (topRadius < 0f) topRadius = radius;
            Vector3 top = baseCenter + Vector3.up * height;
            for (int i = 0; i < segments; i++)
            {
                float a0 = i * Mathf.PI * 2f / segments;
                float a1 = (i + 1) * Mathf.PI * 2f / segments;
                Vector3 d0 = new Vector3(Mathf.Cos(a0), 0, Mathf.Sin(a0));
                Vector3 d1 = new Vector3(Mathf.Cos(a1), 0, Mathf.Sin(a1));
                Vector3 normal = (d0 + d1).normalized;
                AddQuad(baseCenter + d1 * radius, baseCenter + d0 * radius,
                        top + d0 * topRadius, top + d1 * topRadius,
                        color, normal);
                AddTriangle(top, top + d1 * topRadius, top + d0 * topRadius,
                            color, Vector3.up);
            }
        }

        /// <summary>Cone vertical (telhado de coreto, torre de igreja).</summary>
        public void AddCone(Vector3 baseCenter, float radius, float height,
                            int segments, Color color)
        {
            Vector3 apex = baseCenter + Vector3.up * height;
            for (int i = 0; i < segments; i++)
            {
                float a0 = i * Mathf.PI * 2f / segments;
                float a1 = (i + 1) * Mathf.PI * 2f / segments;
                Vector3 d0 = new Vector3(Mathf.Cos(a0), 0, Mathf.Sin(a0));
                Vector3 d1 = new Vector3(Mathf.Cos(a1), 0, Mathf.Sin(a1));
                Vector3 normal = ((d0 + d1) * 0.5f + Vector3.up * 0.6f).normalized;
                AddTriangle(baseCenter + d1 * radius,
                            baseCenter + d0 * radius, apex, color, normal);
            }
        }

        /// <summary>Viga/cilindro entre dois pontos (galho, fio, mastro,
        /// cumeeira, cano). segments baixo = barato.</summary>
        public void AddBeam(Vector3 a, Vector3 b, float radius,
                            Color color, int segments = 5)
        {
            Vector3 dir = b - a;
            if (dir.sqrMagnitude < 0.0001f) return;
            dir.Normalize();
            Vector3 helper = Mathf.Abs(dir.y) > 0.9f
                ? Vector3.right : Vector3.up;
            Vector3 u = Vector3.Cross(dir, helper).normalized;
            Vector3 v = Vector3.Cross(dir, u).normalized;
            for (int i = 0; i < segments; i++)
            {
                float a0 = i * Mathf.PI * 2f / segments;
                float a1 = (i + 1) * Mathf.PI * 2f / segments;
                Vector3 d0 = u * Mathf.Cos(a0) + v * Mathf.Sin(a0);
                Vector3 d1 = u * Mathf.Cos(a1) + v * Mathf.Sin(a1);
                AddQuad(a + d1 * radius, a + d0 * radius,
                        b + d0 * radius, b + d1 * radius,
                        color, (d0 + d1).normalized);
            }
        }

        /// <summary>Esfera simples (copas e detalhes arredondados).</summary>
        public void AddSphere(Vector3 center, float radius,
                              int segments, int rings, Color color)
        {
            AddSphereScaled(center, new Vector3(radius, radius, radius),
                            segments, rings, color);
        }

        /// <summary>Esfera achatada/esticada (copa de árvore em camadas).</summary>
        public void AddSphereScaled(Vector3 center, Vector3 radii,
                                    int segments, int rings, Color color)
        {
            for (int r = 0; r < rings; r++)
            {
                float phi0 = Mathf.PI * r / rings;
                float phi1 = Mathf.PI * (r + 1) / rings;
                for (int s = 0; s < segments; s++)
                {
                    float th0 = Mathf.PI * 2f * s / segments;
                    float th1 = Mathf.PI * 2f * (s + 1) / segments;
                    Vector3 p00 = SpherePoint(center, radii, phi0, th0);
                    Vector3 p01 = SpherePoint(center, radii, phi0, th1);
                    Vector3 p10 = SpherePoint(center, radii, phi1, th0);
                    Vector3 p11 = SpherePoint(center, radii, phi1, th1);
                    Vector3 n = ((p00 + p11) * 0.5f - center).normalized;
                    if (n.sqrMagnitude < 0.01f) n = Vector3.up;
                    AddQuad(p00, p01, p11, p10, color, n);
                }
            }
        }

        private static Vector3 SpherePoint(Vector3 c, Vector3 radii,
                                           float phi, float theta)
        {
            return c + new Vector3(
                radii.x * Mathf.Sin(phi) * Mathf.Cos(theta),
                radii.y * Mathf.Cos(phi),
                radii.z * Mathf.Sin(phi) * Mathf.Sin(theta));
        }

        /// <summary>Disco orientado (parabólica, janela redonda, praça).</summary>
        public void AddDisc(Vector3 center, Vector3 right, Vector3 forward,
                            float radius, int segments, Color color)
        {
            Vector3 normal = Vector3.Cross(forward, right).normalized;
            for (int i = 0; i < segments; i++)
            {
                float a0 = i * Mathf.PI * 2f / segments;
                float a1 = (i + 1) * Mathf.PI * 2f / segments;
                Vector3 p0 = center + (right * Mathf.Cos(a0) +
                                       forward * Mathf.Sin(a0)) * radius;
                Vector3 p1 = center + (right * Mathf.Cos(a1) +
                                       forward * Mathf.Sin(a1)) * radius;
                AddTriangle(center, p1, p0, color, normal);
            }
        }

        private void Flush()
        {
            if (_verts.Count == 0) return;
            var mesh = new Mesh();
            mesh.SetVertices(_verts);
            mesh.SetNormals(_normals);
            mesh.SetColors(_colors);
            mesh.SetUVs(0, _uvs);
            mesh.SetTriangles(_tris, 0);
            mesh.RecalculateTangents();
            mesh.RecalculateBounds();
            // Mesh estatica nunca e relida em CPU (25/12/2026):
            // libera a copia da RAM e fica so na GPU — duas
            // cidades detalhadas juntas cabem melhor nos 8 GB.
            mesh.UploadMeshData(true);
            _finished.Add(mesh);
            _verts.Clear(); _normals.Clear(); _colors.Clear();
            _uvs.Clear(); _tris.Clear();
        }

        /// <summary>Fecha e devolve todas as meshes geradas.</summary>
        public List<Mesh> Finish()
        {
            IEnumerator steps = FinishSteps();
            while (steps.MoveNext()) { }
            return _finished;
        }

        /// <summary>Fechamento fatiado (25/12/2026): uma celula
        /// espacial por passo. Antes, fechar um material inteiro
        /// (dezenas de celulas, cada uma com upload p/ GPU e
        /// RecalculateTangents) caia num frame so na viagem.
        /// Mesma ordem de meshes do Finish sincrono. O Flush de
        /// uma celula (ate 60 mil vertices) continua sendo uma
        /// chamada so — e o limite do passo.</summary>
        public IEnumerator FinishSteps()
        {
            Flush();
            yield return null;
            if (_cells != null)
                foreach (KeyValuePair<long, MeshBuilder> pair in _cells)
                {
                    _finished.AddRange(pair.Value.Finish());
                    yield return null;
                }
        }

        /// <summary>Cria GameObjects filhos com as meshes e o material.</summary>
        public void BuildInto(Transform parent, string name, Material material)
        {
            BuildInto(parent, name, material, false, true);
        }

        public void BuildInto(Transform parent, string name, Material material,
                              bool castShadows, bool receiveShadows)
        {
            IEnumerator steps = BuildIntoSteps(parent, name, material,
                                               castShadows,
                                               receiveShadows);
            while (steps.MoveNext()) { }
        }

        /// <summary>BuildInto fatiado: fechamento celula a celula
        /// e GameObjects em lotes. A raiz da cidade nasce
        /// desligada, entao nada parcial aparece na tela.</summary>
        public IEnumerator BuildIntoSteps(Transform parent, string name,
            Material material, bool castShadows, bool receiveShadows)
        {
            IEnumerator finishSteps = FinishSteps();
            while (finishSteps.MoveNext()) yield return null;
            List<Mesh> meshes = _finished;
            for (int i = 0; i < meshes.Count; i++)
            {
                if (i > 0 && i % 8 == 0) yield return null;
                var go = new GameObject(name + "_" + i);
                go.transform.SetParent(parent, false);
                var filter = go.AddComponent<MeshFilter>();
                filter.sharedMesh = meshes[i];
                var renderer = go.AddComponent<MeshRenderer>();
                renderer.sharedMaterial = material;
                renderer.shadowCastingMode = castShadows
                    ? UnityEngine.Rendering.ShadowCastingMode.On
                    : UnityEngine.Rendering.ShadowCastingMode.Off;
                renderer.receiveShadows = receiveShadows;
            }
        }
    }
}
