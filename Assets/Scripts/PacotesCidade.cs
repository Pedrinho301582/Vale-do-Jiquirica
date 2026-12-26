using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using UnityEngine;
using UnityEngine.Networking;

namespace GemeoDigital
{
    [Serializable]
    public class PacoteItem
    {
        public string arquivo;
        public string slot;
        public string tipo;
        public long bytes;
        public string sha256;
        public string fonte;
        public string uso;
        public string cores; // modelos: "nome:r,g,b;..." do MTL
    }

    [Serializable]
    public class PacoteManifesto
    {
        public string cidade;
        public string versao;
        public long bytes;
        public List<PacoteItem> itens;
    }

    /// <summary>
    /// Pacotes de detalhe por cidade (25/12/2026, ordem do João:
    /// mínimo 2 GB no Android só de detalhe real, sem enchimento).
    /// A loja aceita base até 0,5 GB + pacotes até 1,5 GB cada, então
    /// o detalhe mora dividido em StreamingAssets/Pacotes/&lt;Cidade&gt;/
    /// (na loja: Play Asset Delivery / On Demand Resources com os
    /// mesmos arquivos; fora da loja, o InstaladorPacotes baixa os
    /// zips na primeira abertura para persistentDataPath) e o jogo
    /// CARREGA de verdade na entrada da
    /// cidade:
    /// - texturas CC0 4096/2048 (slots principais + rodovia,
    ///   acostamento, mato regional e variantes plaster2/tiles2/
    ///   concrete2/cobble2) substituem os slots da base;
    /// - céu panorâmico CC0 da cidade (skybox por hora, Bootstrap);
    /// - modelos originais OBJ 1:1 (árvores de 8 espécies do Vale +
    ///   mobiliário de praça) colocados no mundo em PlaceModels,
    ///   assentados no relevo e fora da planta dos prédios;
    /// - ambientes originais por camada (centro/bairro/chuva/noite/
    ///   praça/escola/rio/feira/pássaros/ônibus) em streaming;
    /// - grade longa da emissora própria no dial 96,5 (23 programas
    ///   de 600 s por cidade): a playlist fica registrada e cada
    ///   programa carrega sob demanda em streaming (PhoneHud), sem
    ///   estourar a RAM do Moto G60.
    /// Sem pacote (arquivo faltando), o jogo segue com a base — nunca
    /// trava a viagem. Uma cidade por vez na memória: ao trocar,
    /// texturas/clipes/modelos do pacote anterior são destruídos.
    /// </summary>
    public static class PacotesCidade
    {
        public static string LoadedSlug { get; private set; }
        public static long LoadedBytes { get; private set; }
        public static Texture2D SkyTexture { get; private set; }

        private static readonly List<Texture2D> _textures =
            new List<Texture2D>();
        private static readonly Dictionary<string, AudioClip> _ambience =
            new Dictionary<string, AudioClip>();
        private static readonly List<PacoteItem> _radio =
            new List<PacoteItem>();
        private static readonly List<Mesh> _modelMeshes =
            new List<Mesh>();
        private static readonly List<string> _modelSlots =
            new List<string>();
        private static GameObject _modelRoot;
        private static AudioClip _radioClip;
        private static int _radioClipIndex = -1;

        public static int RadioCount { get { return _radio.Count; } }
        public static int ModelCount { get { return _modelMeshes.Count; } }

        public static AudioClip Ambience(string slot)
        {
            AudioClip clip;
            return _ambience.TryGetValue(slot, out clip) ? clip : null;
        }

        /// <summary>Compatibilidade: ambiente do centro do pacote.</summary>
        public static AudioClip CityAmbience
        {
            get { return Ambience("amb_centro"); }
        }

        public static string RadioSlot(int index)
        {
            if (index < 0 || index >= _radio.Count) return null;
            return _radio[index].slot;
        }

        /// <summary>Primeiro programa da grade para o período da hora
        /// real da Bahia (manhã/tarde/noite; especial entra na
        /// sequência depois).</summary>
        public static int RadioStartIndex(float hour)
        {
            string periodo = hour >= 5f && hour < 12f ? "manha"
                : hour >= 12f && hour < 19f ? "tarde" : "noite";
            for (int i = 0; i < _radio.Count; i++)
                if (_radio[i].slot.StartsWith("radio965_" + periodo))
                    return i;
            return 0;
        }

        private static string Url(string relative)
        {
            // Base + pacotes: o detalhe instalado na primeira
            // abertura mora em persistentDataPath; StreamingAssets
            // fica como reserva (editor com a fonte completa e
            // futura entrega pela loja com os mesmos arquivos).
            string instalado = Path.Combine(
                InstaladorPacotes.RaizInstalacao,
                relative.TrimStart('/'));
            if (File.Exists(instalado))
                return InstaladorPacotes.UrlArquivoLocal(instalado);
            string path = Application.streamingAssetsPath + relative;
            return path.Contains("://") ? path : "file://" + path;
        }

        public static IEnumerator Load(string slug)
        {
            if (slug == LoadedSlug) yield break;
            string manifestoJson = null;
            using (UnityWebRequest req = UnityWebRequest.Get(
                       Url("/Pacotes/" + slug + "/manifesto.json")))
            {
                yield return req.SendWebRequest();
                if (req.result == UnityWebRequest.Result.Success)
                    manifestoJson = req.downloadHandler.text;
            }
            if (manifestoJson == null)
            {
                Debug.LogWarning("[GemeoDigital] Pacote de " + slug +
                    " não encontrado; seguindo com a base.");
                yield break;
            }
            PacoteManifesto manifesto = null;
            try
            {
                manifesto = JsonUtility.FromJson<PacoteManifesto>(
                    manifestoJson);
            }
            catch (Exception e)
            {
                Debug.LogWarning("[GemeoDigital] Manifesto do pacote " +
                    slug + " inválido: " + e.Message);
            }
            if (manifesto == null || manifesto.itens == null)
                yield break;

            Unload();
            foreach (PacoteItem item in manifesto.itens)
            {
                string url = Url("/Pacotes/" + slug + "/" +
                                 item.arquivo);
                if (item.tipo == "textura" || item.tipo == "ceu")
                {
                    using (UnityWebRequest req =
                           UnityWebRequestTexture.GetTexture(url))
                    {
                        yield return req.SendWebRequest();
                        if (req.result ==
                            UnityWebRequest.Result.Success)
                        {
                            Texture2D tex = DownloadHandlerTexture
                                .GetContent(req);
                            if (tex != null)
                            {
                                tex.name = "Pacote_" + slug + "_" +
                                           item.slot;
                                _textures.Add(tex);
                                if (item.tipo == "ceu")
                                {
                                    tex.wrapMode =
                                        TextureWrapMode.Clamp;
                                    SkyTexture = tex;
                                }
                                else
                                    MaterialFactory.ApplyPackTexture(
                                        item.slot, tex);
                            }
                        }
                    }
                }
                else if (item.tipo == "audio" &&
                         item.slot.StartsWith("amb_"))
                {
                    using (UnityWebRequest req =
                           UnityWebRequestMultimedia.GetAudioClip(
                               url, AudioType.OGGVORBIS))
                    {
                        // Streaming do disco: ambiente longo sem
                        // decodificar inteiro na RAM.
                        DownloadHandlerAudioClip handler =
                            req.downloadHandler as
                                DownloadHandlerAudioClip;
                        if (handler != null) handler.streamAudio = true;
                        yield return req.SendWebRequest();
                        if (req.result ==
                            UnityWebRequest.Result.Success)
                        {
                            AudioClip clip = DownloadHandlerAudioClip
                                .GetContent(req);
                            if (clip != null)
                            {
                                clip.name = "Pacote_" + slug + "_" +
                                            item.slot;
                                _ambience[item.slot] = clip;
                            }
                        }
                    }
                }
                else if (item.tipo == "audio" &&
                         item.slot.StartsWith("radio965_"))
                {
                    // Grade longa: só registra na playlist; o
                    // programa carrega sob demanda em streaming
                    // quando o rádio chega nele (LoadRadioClip).
                    _radio.Add(item);
                }
                else if (item.tipo == "modelo" &&
                         item.arquivo.EndsWith(".obj"))
                {
                    using (UnityWebRequest req =
                           UnityWebRequest.Get(url))
                    {
                        yield return req.SendWebRequest();
                        if (req.result ==
                            UnityWebRequest.Result.Success)
                        {
                            Mesh mesh = ParseObj(
                                req.downloadHandler.text,
                                ParseCores(item.cores));
                            if (mesh != null)
                            {
                                mesh.name = "Pacote_" + slug + "_" +
                                            item.slot;
                                _modelMeshes.Add(mesh);
                                _modelSlots.Add(item.slot);
                            }
                        }
                    }
                }
                yield return null; // um item por frame, sem engasgo
            }
            LoadedSlug = slug;
            LoadedBytes = manifesto.bytes;
            AudioVale audio = UnityEngine.Object
                .FindFirstObjectByType<AudioVale>();
            if (audio != null)
                foreach (KeyValuePair<string, AudioClip> pair
                         in _ambience)
                    audio.SetPackAmbience(pair.Key, pair.Value);
            Debug.Log(string.Format(
                "[GemeoDigital] Pacote de detalhe de {0} carregado: " +
                "{1} itens, {2} bytes (texturas + céu + {3} modelos + " +
                "ambientes + grade 96,5 com {4} programas).",
                slug, manifesto.itens.Count, manifesto.bytes,
                _modelMeshes.Count, _radio.Count));
        }

        /// <summary>Carrega um programa da grade 96,5 sob demanda, em
        /// streaming; o programa anterior é destruído. O callback
        /// recebe o clipe (ou null se o arquivo faltar).</summary>
        public static IEnumerator LoadRadioClip(
            int index, Action<AudioClip> done)
        {
            if (index < 0 || index >= _radio.Count)
            {
                if (done != null) done(null);
                yield break;
            }
            if (_radioClip != null && _radioClipIndex == index)
            {
                if (done != null) done(_radioClip);
                yield break;
            }
            string url = Url("/Pacotes/" + LoadedSlug + "/" +
                             _radio[index].arquivo);
            AudioClip clip = null;
            using (UnityWebRequest req =
                   UnityWebRequestMultimedia.GetAudioClip(
                       url, AudioType.OGGVORBIS))
            {
                DownloadHandlerAudioClip handler =
                    req.downloadHandler as DownloadHandlerAudioClip;
                if (handler != null) handler.streamAudio = true;
                yield return req.SendWebRequest();
                if (req.result == UnityWebRequest.Result.Success)
                    clip = DownloadHandlerAudioClip.GetContent(req);
            }
            if (clip != null)
            {
                clip.name = "Pacote_" + LoadedSlug + "_" +
                            _radio[index].slot;
                if (_radioClip != null)
                    UnityEngine.Object.Destroy(_radioClip);
                _radioClip = clip;
                _radioClipIndex = index;
            }
            if (done != null) done(clip);
        }

        /// <summary>Coloca os modelos do pacote no mundo, ao redor do
        /// centro da cidade (praça/centro e margens): assentados no
        /// relevo real (TerrainHeight.Sample), fora da planta dos
        /// prédios, posição determinística por cidade. Chamado pelo
        /// Bootstrap depois que a cidade constrói (colisão pronta).
        /// </summary>
        public static void PlaceModels(Vector3 center)
        {
            if (_modelMeshes.Count == 0 || LoadedSlug == null) return;
            if (_modelRoot != null)
                UnityEngine.Object.Destroy(_modelRoot);
            _modelRoot = new GameObject("ModelosPacote_" + LoadedSlug);
            int seed = 20261225;
            foreach (char c in LoadedSlug) seed = seed * 31 + c;
            System.Random rng = new System.Random(seed);
            Material mat = MaterialFactory.Plain;
            int placed = 0;
            for (int m = 0; m < _modelMeshes.Count; m++)
            {
                string slot = _modelSlots[m];
                bool tree = slot.StartsWith("arvore_");
                bool shrub = slot.StartsWith("arbusto_");
                int instances = tree ? 2 : shrub ? 3
                    : slot.StartsWith("ponto_") ? 1 : 2;
                for (int k = 0; k < instances; k++)
                {
                    Vector3 pos = Vector3.zero;
                    bool ok = false;
                    for (int attempt = 0; attempt < 10 && !ok; attempt++)
                    {
                        float radius = tree
                            ? 45f + (float)rng.NextDouble() * 335f
                            : 16f + (float)rng.NextDouble() * 54f;
                        float angle = (float)rng.NextDouble() *
                                      Mathf.PI * 2f;
                        float x = center.x + Mathf.Cos(angle) * radius;
                        float z = center.z + Mathf.Sin(angle) * radius;
                        float y = TerrainHeight.Sample(x, z);
                        if (TerrainHeight.Slope(x, z) > 0.45f) continue;
                        if (CollisionWorld.IsInsideBuilding(x, z, y))
                            continue;
                        pos = new Vector3(x, y - 0.05f, z);
                        ok = true;
                    }
                    if (!ok) continue;
                    GameObject go = new GameObject(slot);
                    go.transform.SetParent(_modelRoot.transform, false);
                    go.transform.position = pos;
                    go.transform.rotation = Quaternion.Euler(
                        0f, (float)rng.NextDouble() * 360f, 0f);
                    float scale = tree
                        ? 0.55f + (float)rng.NextDouble() * 0.25f
                        : 0.9f + (float)rng.NextDouble() * 0.2f;
                    go.transform.localScale =
                        new Vector3(scale, scale, scale);
                    MeshFilter filter = go.AddComponent<MeshFilter>();
                    filter.sharedMesh = _modelMeshes[m];
                    MeshRenderer renderer =
                        go.AddComponent<MeshRenderer>();
                    renderer.sharedMaterial = mat;
                    renderer.shadowCastingMode = UnityEngine.Rendering
                        .ShadowCastingMode.On;
                    renderer.receiveShadows = true;
                    placed++;
                }
            }
            Debug.Log(string.Format(
                "[GemeoDigital] Modelos do pacote de {0} colocados: " +
                "{1} instâncias de {2} modelos.", LoadedSlug, placed,
                _modelMeshes.Count));
        }

        // ---------- OBJ/MTL originais do jogo (metros 1:1) ----------

        /// <summary>Cores do modelo vindas do manifesto
        /// ("tronco:0.32,0.24,0.17;folha:..."), sem arquivo MTL
        /// repetido no pacote.</summary>
        private static Dictionary<string, Color> ParseCores(
            string cores)
        {
            Dictionary<string, Color> palette =
                new Dictionary<string, Color>();
            if (string.IsNullOrEmpty(cores)) return palette;
            foreach (string parte in cores.Split(';'))
            {
                int sep = parte.IndexOf(':');
                if (sep < 0) continue;
                string[] p = parte.Substring(sep + 1).Split(',');
                if (p.Length >= 3)
                    palette[parte.Substring(0, sep)] = new Color(
                        ParseFloat(p[0]), ParseFloat(p[1]),
                        ParseFloat(p[2]));
            }
            return palette;
        }

        private static float ParseFloat(string s)
        {
            float v;
            return float.TryParse(s, NumberStyles.Float,
                CultureInfo.InvariantCulture, out v) ? v : 0f;
        }

        /// <summary>OBJ simples do jogo (v/usemtl/f, sem UV): cor por
        /// vértice vinda do MTL, material Plain do Vale.</summary>
        private static Mesh ParseObj(
            string text, Dictionary<string, Color> palette)
        {
            List<Vector3> verts = new List<Vector3>();
            List<int> tris = new List<int>();
            List<Color> colors = new List<Color>();
            Color current = new Color(0.6f, 0.6f, 0.6f);
            // cor por vértice conforme o material da face: vértice
            // compartilhado entre materiais fica com a última cor
            // (nos modelos do jogo cada parte tem vértices próprios).
            foreach (string raw in text.Split('\n'))
            {
                if (raw.Length < 2) continue;
                if (raw[0] == 'v' && raw[1] == ' ')
                {
                    string[] p = raw.Split(
                        new[] { ' ' },
                        StringSplitOptions.RemoveEmptyEntries);
                    if (p.Length >= 4)
                    {
                        verts.Add(new Vector3(ParseFloat(p[1]),
                            ParseFloat(p[2]), ParseFloat(p[3])));
                        colors.Add(current);
                    }
                }
                else if (raw.StartsWith("usemtl "))
                {
                    string name = raw.Substring(7).Trim();
                    Color c;
                    if (palette != null &&
                        palette.TryGetValue(name, out c))
                        current = c;
                }
                else if (raw[0] == 'f' && raw[1] == ' ')
                {
                    string[] p = raw.Split(
                        new[] { ' ' },
                        StringSplitOptions.RemoveEmptyEntries);
                    int[] idx = new int[p.Length - 1];
                    for (int i = 1; i < p.Length; i++)
                    {
                        string token = p[i];
                        int slash = token.IndexOf('/');
                        if (slash >= 0)
                            token = token.Substring(0, slash);
                        int v;
                        idx[i - 1] = int.TryParse(token, out v)
                            ? v - 1 : -1;
                        if (idx[i - 1] >= 0 && idx[i - 1] < colors.Count)
                            colors[idx[i - 1]] = current;
                    }
                    for (int i = 1; i + 1 < idx.Length; i++)
                    {
                        if (idx[0] < 0 || idx[i] < 0 || idx[i + 1] < 0)
                            continue;
                        tris.Add(idx[0]);
                        tris.Add(idx[i]);
                        tris.Add(idx[i + 1]);
                    }
                }
            }
            if (verts.Count == 0 || tris.Count == 0) return null;
            Mesh mesh = new Mesh();
            if (verts.Count > 65535)
                mesh.indexFormat = UnityEngine.Rendering
                    .IndexFormat.UInt32;
            mesh.SetVertices(verts);
            mesh.SetColors(colors);
            mesh.SetTriangles(tris, 0);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            return mesh;
        }

        public static void Unload()
        {
            if (_modelRoot != null)
            {
                UnityEngine.Object.Destroy(_modelRoot);
                _modelRoot = null;
            }
            foreach (Mesh mesh in _modelMeshes)
                if (mesh != null) UnityEngine.Object.Destroy(mesh);
            _modelMeshes.Clear();
            _modelSlots.Clear();
            foreach (Texture2D tex in _textures)
                if (tex != null) UnityEngine.Object.Destroy(tex);
            _textures.Clear();
            foreach (AudioClip clip in _ambience.Values)
                if (clip != null) UnityEngine.Object.Destroy(clip);
            _ambience.Clear();
            if (_radioClip != null)
                UnityEngine.Object.Destroy(_radioClip);
            _radioClip = null;
            _radioClipIndex = -1;
            _radio.Clear();
            MaterialFactory.ClearPackTextures();
            SkyTexture = null;
            LoadedSlug = null;
            LoadedBytes = 0;
        }
    }
}
