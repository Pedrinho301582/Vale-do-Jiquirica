using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Networking;

namespace GemeoDigital
{
    /// <summary>
    /// Som ambiente do Vale (25/12/2026): subconjunto leve da
    /// biblioteca de assets, áudios originais do jogo em OGG
    /// comprimido mono (Resources/AudioVale), misturados pelo
    /// lugar e pela hora real da Bahia — centro da cidade perto
    /// do centro, bairro/feira, passarinhos de manhã, grilos à
    /// noite, chuva quando chove no jogo e interior do ônibus
    /// rodando na rodovia. A emissora própria do dial 96.5 mora
    /// no celular do jogo (PhoneHud, tecla F9 liga/desliga);
    /// nenhum áudio, nome ou voz de emissora real é usado.
    /// Volumes sobem/descem devagar (crossfade), sem clique.
    /// </summary>
    public class AudioVale : MonoBehaviour
    {
        private class Layer
        {
            public AudioSource Source;
            public float Target;
            public float MaxVolume;
        }

        private Layer _city, _neighborhood, _birds, _crickets,
                      _rain, _busRoad, _fair, _praca, _escola, _rio;
        private float _timer;
        // Camadas ja assumidas pelo pacote da cidade: o ambiente da
        // base que chega depois nao pode atropelar o da cidade.
        private readonly HashSet<Layer> _packLayers =
            new HashSet<Layer>();

        private Layer MakeLayer(string clipName, float maxVolume)
        {
            var layer = new Layer { MaxVolume = maxVolume };
            AudioClip clip = Resources.Load<AudioClip>(
                "AudioVale/" + clipName);
            if (clip == null) return layer;
            layer.Source = gameObject.AddComponent<AudioSource>();
            layer.Source.clip = clip;
            layer.Source.loop = true;
            layer.Source.playOnAwake = false;
            layer.Source.volume = 0f;
            layer.Source.spatialBlend = 0f;
            layer.Source.Play();
            return layer;
        }

        private void Awake()
        {
            _city = MakeLayer("amb_cidade", 0.20f);
            _neighborhood = MakeLayer("amb_bairro", 0.16f);
            _birds = MakeLayer("amb_passaros", 0.18f);
            _crickets = MakeLayer("amb_grilos", 0.16f);
            _rain = MakeLayer("amb_chuva", 0.30f);
            _busRoad = MakeLayer("amb_onibus_rodovia", 0.22f);
            _fair = MakeLayer("amb_feira", 0.14f);
            // Camadas que só o pacote da cidade alimenta (praça,
            // escola, rio): sem pacote ficam mudas, sem custo.
            _praca = new Layer { MaxVolume = 0.14f };
            _escola = new Layer { MaxVolume = 0.12f };
            _rio = new Layer { MaxVolume = 0.16f };
        }

        /// <summary>Ambiente do centro vindo do pacote da cidade
        /// (PacotesCidade).</summary>
        public void SetCityAmbience(AudioClip clip)
        {
            SetPackAmbience("amb_centro", clip);
        }

        /// <summary>Camada de ambiente do pacote da cidade (leva
        /// 2 GB): centro, bairro, feira, praça, escola, rio, noite,
        /// chuva, pássaros e ônibus/estrada trocam para o áudio
        /// original daquela cidade, em streaming, sem parar as
        /// outras camadas.</summary>
        public void SetPackAmbience(string slot, AudioClip clip)
        {
            if (clip == null) return;
            Layer layer = null;
            switch (slot)
            {
                case "amb_centro": layer = _city; break;
                case "amb_bairro": layer = _neighborhood; break;
                case "amb_feira": layer = _fair; break;
                case "amb_praca": layer = _praca; break;
                case "amb_escola": layer = _escola; break;
                case "amb_rio": layer = _rio; break;
                case "amb_noite": layer = _crickets; break;
                case "amb_chuva":
                case "amb_chuva_telhado": layer = _rain; break;
                case "amb_passaros": layer = _birds; break;
                case "amb_onibus":
                case "amb_estrada": layer = _busRoad; break;
            }
            if (layer == null) return;
            _packLayers.Add(layer);
            if (layer.Source == null)
            {
                layer.Source = gameObject.AddComponent<AudioSource>();
                layer.Source.loop = true;
                layer.Source.playOnAwake = false;
                layer.Source.volume = 0f;
                layer.Source.spatialBlend = 0f;
            }
            layer.Source.clip = clip;
            if (!layer.Source.isPlaying) layer.Source.Play();
        }

        /// <summary>Ambientes compartilhados da base: na rota
        /// base + pacotes eles chegam distribuidos nos pacotes e
        /// moram em BaseDetalhe/AudioVale depois da instalacao.
        /// Carrega em streaming, camada a camada, sem atropelar
        /// camada que o pacote da cidade ja assumiu.</summary>
        public void CarregarBaseDetalhe()
        {
            StartCoroutine(CarregarBaseDetalheRoutine());
        }

        private IEnumerator CarregarBaseDetalheRoutine()
        {
            var itens = new[]
            {
                new KeyValuePair<string, Layer>("amb_cidade", _city),
                new KeyValuePair<string, Layer>(
                    "amb_bairro", _neighborhood),
                new KeyValuePair<string, Layer>(
                    "amb_passaros", _birds),
                new KeyValuePair<string, Layer>(
                    "amb_grilos", _crickets),
                new KeyValuePair<string, Layer>("amb_chuva", _rain),
                new KeyValuePair<string, Layer>(
                    "amb_onibus_rodovia", _busRoad),
                new KeyValuePair<string, Layer>("amb_feira", _fair),
            };
            foreach (KeyValuePair<string, Layer> item in itens)
            {
                if (item.Value == null ||
                    _packLayers.Contains(item.Value) ||
                    (item.Value.Source != null &&
                     item.Value.Source.clip != null))
                    continue;
                string caminho =
                    InstaladorPacotes.CaminhoBaseDetalhe(
                        "AudioVale/" + item.Key + ".ogg");
                if (caminho == null) continue;
                using (UnityWebRequest req =
                       UnityWebRequestMultimedia.GetAudioClip(
                           InstaladorPacotes.UrlArquivoLocal(caminho),
                           AudioType.OGGVORBIS))
                {
                    DownloadHandlerAudioClip handler =
                        req.downloadHandler as
                            DownloadHandlerAudioClip;
                    if (handler != null) handler.streamAudio = true;
                    yield return req.SendWebRequest();
                    if (req.result !=
                            UnityWebRequest.Result.Success ||
                        _packLayers.Contains(item.Value))
                        continue;
                    AudioClip clip =
                        DownloadHandlerAudioClip.GetContent(req);
                    if (clip == null) continue;
                    clip.name = item.Key;
                    if (item.Value.Source == null)
                    {
                        item.Value.Source =
                            gameObject.AddComponent<AudioSource>();
                        item.Value.Source.loop = true;
                        item.Value.Source.playOnAwake = false;
                        item.Value.Source.volume = 0f;
                        item.Value.Source.spatialBlend = 0f;
                    }
                    item.Value.Source.clip = clip;
                    if (!item.Value.Source.isPlaying)
                        item.Value.Source.Play();
                }
            }
        }

        private void Update()
        {
            _timer -= Time.deltaTime;
            if (_timer <= 0f)
            {
                _timer = 0.5f;
                UpdateTargets();
            }
            float dt = Time.deltaTime;
            Fade(_city, dt);
            Fade(_neighborhood, dt);
            Fade(_birds, dt);
            Fade(_crickets, dt);
            Fade(_rain, dt);
            Fade(_busRoad, dt);
            Fade(_fair, dt);
            Fade(_praca, dt);
            Fade(_escola, dt);
            Fade(_rio, dt);
        }

        private static void Fade(Layer layer, float dt)
        {
            if (layer == null || layer.Source == null) return;
            float target = layer.Target * layer.MaxVolume;
            // Camada muda nao decodifica OGG a toa (25/12/2026):
            // pausa no silencio total, retoma antes do crossfade.
            if (target <= 0f && layer.Source.volume <= 0.001f)
            {
                if (layer.Source.isPlaying) layer.Source.Pause();
                return;
            }
            if (!layer.Source.isPlaying) layer.Source.UnPause();
            layer.Source.volume = Mathf.MoveTowards(
                layer.Source.volume, target, dt * 0.08f);
        }

        private void UpdateTargets()
        {
            Bootstrap boot = Bootstrap.Instance;
            if (boot == null || boot.Player == null) return;
            Vector3 pos = DriveSystem.IsDriving
                ? DriveSystem.BusPosition
                : boot.Player.transform.position;
            int ci;
            float distCity = ValeWorld.DistToNearestCity(pos.x, pos.z,
                                                         out ci);
            float hour = boot.BahiaHourValue;
            bool morning = hour >= 5.5f && hour < 10.5f;
            bool day = hour >= 6f && hour < 18.5f;
            bool night = hour >= 19f || hour < 5f;
            bool raining = boot.IsRaining;
            bool driving = DriveSystem.IsDriving;
            float busSpeed = Mathf.Abs(DriveSystem.BusSpeed);

            float inCity = Mathf.Clamp01((2600f - distCity) / 1600f);
            float inCenter = Mathf.Clamp01((900f - distCity) / 700f);
            float rural = Mathf.Clamp01((distCity - 2200f) / 1800f);

            _city.Target = inCenter * (day ? 1f : 0.35f);
            _neighborhood.Target = inCity * (1f - inCenter * 0.6f) *
                                   (night ? 0.4f : 0.8f);
            // Feira de manhã no centro (clima de sábado de feira)
            _fair.Target = inCenter * (morning ? 0.8f : 0.15f);
            _birds.Target = (morning ? 1f : day ? 0.35f : 0f) *
                            Mathf.Max(rural, inCity * 0.5f) *
                            (raining ? 0.2f : 1f);
            _crickets.Target = night ? Mathf.Max(rural, inCity * 0.6f)
                                     : 0f;
            _rain.Target = raining ? 1f : 0f;
            _busRoad.Target = driving
                ? Mathf.Clamp01(busSpeed / 14f) *
                  (distCity > 2400f ? 1f : 0.45f)
                : 0f;
            _praca.Target = inCenter * (day ? 0.7f : 0.25f);
            _escola.Target = inCenter * (morning ? 0.8f : 0.1f);
            _rio.Target = rural * (day ? 0.8f : 0.4f);
        }
    }
}
