using System.Collections.Generic;
using UnityEngine;

namespace GemeoDigital
{
    public enum CarType
    {
        Hatch, Sedan, Pickup, Suv, Van, Bus, Motorcycle, SchoolBus
    }

    /// <summary>Quatro silhuetas de micro-ônibus brasileiro
    /// definidas pelo João em 24/12/2026, modeladas pelo formato,
    /// proporções e clima — nomes internos e visíveis genéricos,
    /// emblema próprio do jogo e nenhum nome/logo de marca no
    /// jogo publicado (licenças afirmadas, mas nenhum documento
    /// foi apresentado/conferido).</summary>
    public enum BusVariant
    {
        EscolarGrande,       // escolar amarelo, frente alta
        UrbanoArredondado,   // frente arredondada, faróis grandes
        UrbanoCompacto,      // mais baixo/curto, vidros amplos
        UrbanoInclinado      // frente inclinada, grade larga
    }

    /// <summary>Referências visuais de um veículo (rodas que giram,
    /// porta do ônibus escolar, luzes próprias etc.).</summary>
    public class CarVisual : MonoBehaviour
    {
        public Transform[] Wheels;        // carros/ônibus: 4, moto: 2
        public Transform[] FrontWheels;   // dianteiras (esterçam)
        public float WheelRadius;
        public bool IsSchoolBus;
        public bool IsUrbanBus;
        public BusVariant Variant;
        public float LengthMeters;
        public float WidthMeters;
        public float HeightMeters;
        public float WheelBaseMeters;
        public bool IsMotorcycle;
        // Materiais próprios (só veículos em movimento): freio e setas
        public Material BrakeMaterial;
        public Material IndicatorLeftMaterial;
        public Material IndicatorRightMaterial;
        // Ônibus escolar: luzes âmbar do teto + porta que abre
        public Material AmberMaterial;
        public Transform SchoolDoorPivot;
        // Porta genérica (v0.6): no escolar é o mesmo pivô de
        // SchoolDoorPivot (mantido por compatibilidade); no urbano
        // DoorPivot é a folha dianteira da porta dupla e
        // DoorPivotRear a folha traseira (abrem em sentidos opostos).
        public Transform DoorPivot;
        public Transform DoorPivotRear;
        // Volante separado (veículos em movimento): gira conforme o
        // veículo faz curva, como num simulador de verdade.
        public Transform SteeringWheel;
        // Limpadores animados (ônibus, 22/12): pivôs na base do
        // para-brisa, varrem quando chove e descansam deitados.
        public Transform WiperLeft;
        public Transform WiperRight;
        /// <summary>F8 no ônibus do João: limpador manual
        /// (varre mesmo sem chuva; na chuva varre sozinho).</summary>
        public bool WipersManualOn;
        private float _lastYaw;
        private float _steerAngle;
        private bool _yawInit;
        private bool _steerOverride;
        private float _wiperAngle = -52f;
        private float _wiperPhase;
        // Cache de estado das luzes (25/12/2026): SetFloat +
        // HasProperty por veiculo a cada frame vira so na troca.
        // Material e clone por veiculo, entao o cache e seguro.
        private bool _brakeOn;
        private int _indicatorState = 9; // -1/0/1 aceso, 9 = apagado
        private bool _amberOn;
        private bool _wiperParkedApplied;

        /// <summary>Volante comandado direto (ônibus do João):
        /// graus, negativo = sentido horário p/ quem dirige.</summary>
        public void SetSteeringWheelAngle(float degrees)
        {
            _steerOverride = true;
            _steerAngle = degrees;
            if (SteeringWheel != null)
                SteeringWheel.localRotation =
                    Quaternion.Euler(0f, 0f, degrees);
        }

        private void Update()
        {
            UpdateWipers();
            if (SteeringWheel == null || _steerOverride) return;
            float yaw = transform.eulerAngles.y;
            if (!_yawInit)
            {
                _lastYaw = yaw;
                _yawInit = true;
                return;
            }
            float dt = Time.deltaTime;
            if (dt <= 0f) return;
            float yawRate = Mathf.DeltaAngle(_lastYaw, yaw) / dt;
            _lastYaw = yaw;
            // Curva p/ direita (yaw sobe) = volante no sentido horário
            float target = Mathf.Clamp(-yawRate * 5f, -140f, 140f);
            _steerAngle = Mathf.Lerp(_steerAngle, target,
                                     1f - Mathf.Exp(-dt * 6f));
            SteeringWheel.localRotation =
                Quaternion.Euler(0f, 0f, _steerAngle);
        }

        private void UpdateWipers()
        {
            if (WiperLeft == null && WiperRight == null) return;
            float dt = Time.deltaTime;
            if (dt <= 0f) return;
            bool raining = WipersManualOn ||
                           (Bootstrap.Instance != null &&
                            Bootstrap.Instance.IsRaining);
            if (raining)
            {
                // Varredura ~1,1 s ida e volta, pausa curta embaixo
                // via seno achatado nas pontas.
                _wiperPhase += dt * 5.6f;
                float s = Mathf.Sin(_wiperPhase);
                _wiperAngle = Mathf.Clamp(s * 1.25f, -1f, 1f) * 52f;
            }
            else
            {
                if (_wiperParkedApplied && _wiperAngle <= -52f)
                    return; // parado embaixo: nada a redesenhar
                _wiperAngle = Mathf.MoveTowards(_wiperAngle, -52f,
                                                dt * 140f);
            }
            _wiperParkedApplied = !raining && _wiperAngle <= -52f;
            Quaternion rot = Quaternion.Euler(0f, 0f, _wiperAngle);
            if (WiperLeft != null) WiperLeft.localRotation = rot;
            if (WiperRight != null) WiperRight.localRotation = rot;
        }

        public void SetBrake(bool on)
        {
            if (on == _brakeOn) return;
            _brakeOn = on;
            if (BrakeMaterial != null && BrakeMaterial.HasProperty("_EmissionAlways"))
                BrakeMaterial.SetFloat("_EmissionAlways", on ? 2.8f : 0.0f);
        }

        /// <summary>side: -1 esquerda, 0 desligado, 1 direita (pisca).</summary>
        public void SetIndicator(int side, bool lit)
        {
            int state = lit ? side : 9;
            if (state == _indicatorState) return;
            _indicatorState = state;
            if (IndicatorLeftMaterial != null &&
                IndicatorLeftMaterial.HasProperty("_EmissionAlways"))
                IndicatorLeftMaterial.SetFloat("_EmissionAlways",
                    side < 0 && lit ? 2.6f : 0.0f);
            if (IndicatorRightMaterial != null &&
                IndicatorRightMaterial.HasProperty("_EmissionAlways"))
                IndicatorRightMaterial.SetFloat("_EmissionAlways",
                    side > 0 && lit ? 2.6f : 0.0f);
        }

        /// <summary>Luzes âmbar de advertência do ônibus escolar.</summary>
        public void SetAmber(bool lit)
        {
            if (lit == _amberOn) return;
            _amberOn = lit;
            if (AmberMaterial != null && AmberMaterial.HasProperty("_EmissionAlways"))
                AmberMaterial.SetFloat("_EmissionAlways", lit ? 3.0f : 0.0f);
        }

        /// <summary>open01: 0 = porta fechada, 1 = aberta para fora.
        /// Serve para o escolar (uma folha) e para o urbano (porta
        /// dupla: as duas folhas giram para fora, em sentidos
        /// opostos, como uma porta pantográfica simplificada).</summary>
        public void SetDoorOpen(float open01)
        {
            float open = Mathf.Clamp01(open01);
            Transform front = DoorPivot != null ? DoorPivot : SchoolDoorPivot;
            if (front != null)
                front.localRotation = Quaternion.Euler(0f, -78f * open, 0f);
            if (DoorPivotRear != null)
                DoorPivotRear.localRotation =
                    Quaternion.Euler(0f, 78f * open, 0f);
        }
    }

    /// <summary>
    /// Veículos procedurais bem detalhados (v0.5 "salto visual"), gerados
    /// em código próprio, sem assets, marcas ou logos de terceiros.
    /// O estilo geral é o dos veículos comuns do interior baiano
    /// (hatch/sedã/picape/SUV/van/ônibus/moto de rua), modelado à mão
    /// em código — nenhuma imagem de rua de terceiros é copiada.
    ///
    /// Detalhes: carroceria em camadas com para-lamas arredondados,
    /// vidros transparentes (shader próprio) mostrando interior com
    /// bancos, painel, volante e motorista nos veículos em movimento,
    /// rodas com pneu/cubos/raios/freio, faróis com projetores, grade
    /// com filetes, placas genéricas, maçanetas, espelhos, frisos,
    /// limpadores, escapamento, antena e cores comuns no Brasil.
    ///
    /// v0.8: cada tipo com a cara dos modelos brasileiros comuns
    /// (hatch popular alto de farol varrido e lanterna vertical,
    /// sedã de grade cromada e lanterna larga, picape cabine dupla
    /// de grade alta, capota marítima, santo-antônio e janela
    /// traseira de verdade, SUV de grade alta/cladding/light bar,
    /// van furgão de lanterna vertical) — proporções reais,
    /// faróis/lanternas/grade/para-choques/rodas/vidros/espelhos
    /// próprios por tipo. MARCAS: nenhum logotipo/nome de
    /// terceiros; o emblema é próprio do jogo (anel cromado com o
    /// vale em V e o sol, sem letra nenhuma) e as placas são
    /// genéricas.
    /// v0.7: pintura com verniz de verdade (reflexo de ambiente
    /// extra no shader, material próprio daqui), vidro insulfilm
    /// espelhando a rua, rodas com disco/pinça/aro detalhado,
    /// faróis com lente e projetores, arcos de roda, molduras de
    /// janela e interior de ônibus mais completo — tudo na mesh
    /// em cache, zero draw call novo.
    ///
    /// Performance: meshes compartilhadas em
    /// cache por tipo/cor e poucos renderers por veículo em movimento
    /// (carroceria+interior numa mesh só, vidros+sombra de contato,
    /// 4 rodas, luzes, freio e 2 setas = 10; moto = 8; ônibus escolar
    /// e urbano = 13, mas só há 1-2 de cada por cidade). A sombra de
    /// contato barata
    /// (elipse com alpha por vértice) vai na mesh transparente dos
    /// vidros: zero draw call extra. Frente do veículo = +Z, chão y=0.
    /// </summary>
    public static class CarFactory
    {
        private struct Dimensions
        {
            public float Length, Width, BeltY, RoofY, CabinZ, CabinLength,
                         WheelRadius, WheelBase, WheelWidth;
        }

        private static Dimensions Dims(CarType type)
        {
            return Dims(type, type == CarType.SchoolBus
                ? BusVariant.EscolarGrande
                : BusVariant.UrbanoArredondado);
        }

        private static Dimensions Dims(CarType type, BusVariant variant)
        {
            switch (type)
            {
                // Proporções dos modelos brasileiros comuns (v0.8):
                // hatch popular ~4,0 m alto, sedã ~4,7 m, picape
                // cabine dupla ~5,3 m, SUV ~4,6 m, van furgão ~5,35 m.
                case CarType.Hatch:
                    return new Dimensions { Length = 4.02f, Width = 1.73f, BeltY = 0.94f,
                        RoofY = 1.50f, CabinZ = -0.12f, CabinLength = 2.10f,
                        WheelRadius = 0.325f, WheelBase = 2.58f, WheelWidth = 0.21f };
                case CarType.Sedan:
                    return new Dimensions { Length = 4.70f, Width = 1.79f, BeltY = 0.94f,
                        RoofY = 1.46f, CabinZ = -0.05f, CabinLength = 2.20f,
                        WheelRadius = 0.33f, WheelBase = 2.78f, WheelWidth = 0.22f };
                case CarType.Pickup:
                    return new Dimensions { Length = 5.32f, Width = 1.87f, BeltY = 1.08f,
                        RoofY = 1.80f, CabinZ = 0.95f, CabinLength = 1.85f,
                        WheelRadius = 0.39f, WheelBase = 3.18f, WheelWidth = 0.27f };
                case CarType.Suv:
                    return new Dimensions { Length = 4.60f, Width = 1.87f, BeltY = 1.06f,
                        RoofY = 1.74f, CabinZ = -0.20f, CabinLength = 2.55f,
                        WheelRadius = 0.37f, WheelBase = 2.72f, WheelWidth = 0.25f };
                case CarType.Van:
                    return new Dimensions { Length = 5.35f, Width = 1.98f, BeltY = 1.12f,
                        RoofY = 2.02f, CabinZ = -0.05f, CabinLength = 4.85f,
                        WheelRadius = 0.36f, WheelBase = 3.35f, WheelWidth = 0.23f };
                case CarType.Motorcycle:
                    return new Dimensions { Length = 2.05f, Width = 0.68f, BeltY = 0.78f,
                        RoofY = 1.18f, CabinZ = 0f, CabinLength = 1.10f,
                        WheelRadius = 0.31f, WheelBase = 1.38f, WheelWidth = 0.10f };
                case CarType.SchoolBus:
                    // Escolar grande: 9,50 x 2,45 x 3,05 m.
                    return new Dimensions { Length = 9.50f, Width = 2.45f, BeltY = 1.28f,
                        RoofY = 3.05f, CabinZ = 0f, CabinLength = 8.70f,
                        WheelRadius = 0.46f, WheelBase = 5.30f, WheelWidth = 0.30f };
                default: // Bus (micro urbano, 3 silhuetas)
                    switch (variant)
                    {
                        case BusVariant.UrbanoCompacto:
                            // Compacto: 7,60 x 2,30 x 2,90 m.
                            return new Dimensions { Length = 7.60f, Width = 2.30f,
                                BeltY = 1.18f, RoofY = 2.90f, CabinZ = 0f,
                                CabinLength = 6.90f, WheelRadius = 0.42f,
                                WheelBase = 4.20f, WheelWidth = 0.28f };
                        case BusVariant.UrbanoInclinado:
                            // Frente inclinada: 9,20 x 2,42 x 3,08 m.
                            return new Dimensions { Length = 9.20f, Width = 2.42f,
                                BeltY = 1.30f, RoofY = 3.08f, CabinZ = 0f,
                                CabinLength = 8.40f, WheelRadius = 0.46f,
                                WheelBase = 5.10f, WheelWidth = 0.30f };
                        default: // UrbanoArredondado
                            // Arredondado: 8,80 x 2,40 x 3,02 m.
                            return new Dimensions { Length = 8.80f, Width = 2.40f,
                                BeltY = 1.26f, RoofY = 3.02f, CabinZ = 0f,
                                CabinLength = 8.00f, WheelRadius = 0.45f,
                                WheelBase = 4.90f, WheelWidth = 0.29f };
                    }
            }
        }

        /// <summary>Borda traseira do teto: hatch e picape têm vigia
        /// quase vertical, SUV inclinado, sedã fastback suave. Uma
        /// fonte só para teto, vidro e frisos casarem.</summary>
        private static float RoofRearZ(CarType type, Dimensions d)
        {
            if (type == CarType.Pickup || type == CarType.Hatch)
                return d.CabinZ - d.CabinLength * 0.44f;
            if (type == CarType.Suv)
                return d.CabinZ - d.CabinLength * 0.40f;
            return d.CabinZ - d.CabinLength * 0.34f;
        }

        /// <summary>Geometria da frente/traseira por tipo (v0.8):
        /// grade, farol e lanterna de cada modelo brasileiro comum.
        /// Uma fonte só para carroceria, detalhes, luzes emissivas,
        /// freio e setas apontarem para o mesmo lugar.</summary>
        private struct Fascia
        {
            public float GrilleW, GrilleH, GrilleY;
            public float HeadX, HeadY, HeadW, HeadH;
            public float TailX, TailY, TailW, TailH;
        }

        private static Fascia FasciaOf(CarType type, Dimensions d)
        {
            return FasciaOf(type, d, type == CarType.SchoolBus
                ? BusVariant.EscolarGrande
                : BusVariant.UrbanoArredondado);
        }

        private static Fascia FasciaOf(CarType type, Dimensions d,
                                       BusVariant variant)
        {
            float w = d.Width, belt = d.BeltY;
            switch (type)
            {
                case CarType.Hatch: // grade larga baixa, lanterna vertical
                    return new Fascia { GrilleW = w * 0.50f, GrilleH = 0.17f,
                        GrilleY = belt - 0.24f, HeadX = 0.68f,
                        HeadY = belt - 0.19f, HeadW = w * 0.28f, HeadH = 0.15f,
                        TailX = 0.72f, TailY = belt - 0.22f,
                        TailW = w * 0.20f, TailH = 0.30f };
                case CarType.Sedan: // grade cromada, lanterna larga
                    return new Fascia { GrilleW = w * 0.44f, GrilleH = 0.18f,
                        GrilleY = belt - 0.22f, HeadX = 0.68f,
                        HeadY = belt - 0.20f, HeadW = w * 0.27f, HeadH = 0.13f,
                        TailX = 0.62f, TailY = belt - 0.18f,
                        TailW = w * 0.30f, TailH = 0.14f };
                case CarType.Pickup: // grade alta imponente, lanterna vertical
                    return new Fascia { GrilleW = w * 0.58f, GrilleH = 0.32f,
                        GrilleY = belt - 0.24f, HeadX = 0.74f,
                        HeadY = belt - 0.20f, HeadW = w * 0.24f, HeadH = 0.20f,
                        TailX = 0.80f, TailY = belt - 0.28f,
                        TailW = w * 0.16f, TailH = 0.38f };
                case CarType.Suv: // grade alta, farol fino, light bar
                    return new Fascia { GrilleW = w * 0.54f, GrilleH = 0.27f,
                        GrilleY = belt - 0.24f, HeadX = 0.70f,
                        HeadY = belt - 0.19f, HeadW = w * 0.26f, HeadH = 0.16f,
                        TailX = 0.64f, TailY = belt - 0.20f,
                        TailW = w * 0.28f, TailH = 0.15f };
                case CarType.Van: // furgão: farol/lanterna verticais
                    return new Fascia { GrilleW = w * 0.56f, GrilleH = 0.20f,
                        GrilleY = belt - 0.30f, HeadX = 0.76f,
                        HeadY = belt - 0.26f, HeadW = w * 0.22f, HeadH = 0.24f,
                        TailX = 0.82f, TailY = belt - 0.30f,
                        TailW = w * 0.15f, TailH = 0.44f };
                default: // micro-ônibus: frente própria por silhueta
                    switch (variant)
                    {
                        case BusVariant.EscolarGrande:
                            // Frente alta e reta, farol retangular.
                            return new Fascia { GrilleW = w * 0.42f, GrilleH = 0.20f,
                                GrilleY = belt - 0.30f, HeadX = 0.70f,
                                HeadY = belt - 0.22f, HeadW = w * 0.24f, HeadH = 0.16f,
                                TailX = 0.70f, TailY = belt - 0.18f,
                                TailW = w * 0.23f, TailH = 0.20f };
                        case BusVariant.UrbanoCompacto:
                            // Farol varrido, grade discreta.
                            return new Fascia { GrilleW = w * 0.46f, GrilleH = 0.15f,
                                GrilleY = belt - 0.26f, HeadX = 0.66f,
                                HeadY = belt - 0.18f, HeadW = w * 0.29f, HeadH = 0.13f,
                                TailX = 0.68f, TailY = belt - 0.16f,
                                TailW = w * 0.26f, TailH = 0.16f };
                        case BusVariant.UrbanoInclinado:
                            // Grade larga dominante, farol fino alto.
                            return new Fascia { GrilleW = w * 0.62f, GrilleH = 0.26f,
                                GrilleY = belt - 0.28f, HeadX = 0.72f,
                                HeadY = belt - 0.16f, HeadW = w * 0.22f, HeadH = 0.12f,
                                TailX = 0.70f, TailY = belt - 0.18f,
                                TailW = w * 0.24f, TailH = 0.22f };
                        default: // UrbanoArredondado: faróis grandes
                            return new Fascia { GrilleW = w * 0.38f, GrilleH = 0.18f,
                                GrilleY = belt - 0.34f, HeadX = 0.64f,
                                HeadY = belt - 0.20f, HeadW = w * 0.31f, HeadH = 0.22f,
                                TailX = 0.68f, TailY = belt - 0.18f,
                                TailW = w * 0.25f, TailH = 0.18f };
                    }
            }
        }

        /// <summary>Faixa de vidros laterais por silhueta: o
        /// compacto tem vidro mais baixo e amplo; o escolar,
        /// janela mais alta e menor. Uma fonte só para carroceria,
        /// vidros e molduras casarem.</summary>
        private static void WindowBand(CarType type, BusVariant variant,
                                       Dimensions d, out float bottom,
                                       out float top, out int windows)
        {
            if (type == CarType.Van)
            {
                bottom = d.BeltY + 0.18f; top = d.RoofY - 0.20f;
                windows = 4; return;
            }
            switch (variant)
            {
                case BusVariant.UrbanoCompacto:
                    bottom = d.BeltY + 0.38f; top = d.RoofY - 0.26f;
                    windows = 6; break;
                case BusVariant.UrbanoInclinado:
                    bottom = d.BeltY + 0.46f; top = d.RoofY - 0.30f;
                    windows = 7; break;
                case BusVariant.EscolarGrande:
                    bottom = d.BeltY + 0.52f; top = d.RoofY - 0.34f;
                    windows = 7; break;
                default:
                    bottom = d.BeltY + 0.50f; top = d.RoofY - 0.32f;
                    windows = 7; break;
            }
        }

        /// <summary>Centro da porta dianteira direita (escolar de
        /// uma folha e urbano de porta dupla), a 0,85 m da frente
        /// em qualquer comprimento de micro-ônibus.</summary>
        private static float DoorCenterZ(Dimensions d)
        {
            return d.Length * 0.5f - 0.85f;
        }

        /// <summary>Emblema PRÓPRIO do jogo (v0.8): anel cromado,
        /// fundo azul-rio, o vale em V e o sol — desenho abstrato
        /// nosso, sem letra, nome ou logotipo de marca nenhuma.
        /// facing: +1 frente, -1 traseira.</summary>
        private static void AddGenericEmblem(MeshBuilder b, Vector3 center,
                                             float facing, float radius)
        {
            Vector3 discUp = facing > 0f ? Vector3.down : Vector3.up;
            b.AddDisc(center, Vector3.right, discUp, radius, 20, Chrome);
            b.AddDisc(center + new Vector3(0f, 0f, facing * 0.006f),
                      Vector3.right, discUp, radius * 0.82f, 20,
                      new Color(0.05f, 0.22f, 0.48f));
            float z = center.z + facing * 0.012f;
            Vector3 valleyBottom = new Vector3(center.x,
                                               center.y - radius * 0.38f, z);
            b.AddBeam(new Vector3(center.x - radius * 0.48f,
                                  center.y + radius * 0.28f, z),
                      valleyBottom, radius * 0.13f, Chrome, 5);
            b.AddBeam(new Vector3(center.x + radius * 0.48f,
                                  center.y + radius * 0.28f, z),
                      valleyBottom, radius * 0.13f, Chrome, 5);
            b.AddDisc(new Vector3(center.x, center.y + radius * 0.42f, z),
                      Vector3.right, discUp, radius * 0.16f, 10,
                      new Color(0.98f, 0.76f, 0.10f));
        }

        /// <summary>Estilo de roda por tipo: 0 liga leve 5 raios,
        /// 1 aço com calota (hatch popular/van), 2 liga 6 raios
        /// robusta (picape), 3 aço de ônibus.</summary>
        private static int WheelStyleOf(CarType type)
        {
            switch (type)
            {
                case CarType.Hatch:
                case CarType.Van:
                    return 1;
                case CarType.Pickup:
                    return 2;
                case CarType.Bus:
                case CarType.SchoolBus:
                    return 3;
                default:
                    return 0;
            }
        }

        // Cores comuns nas ruas brasileiras
        public static readonly Color[] PaintColors =
        {
            new Color(0.95f, 0.95f, 0.94f), // branco
            new Color(0.78f, 0.79f, 0.80f), // prata
            new Color(0.45f, 0.46f, 0.48f), // cinza
            new Color(0.08f, 0.08f, 0.09f), // preto
            new Color(0.82f, 0.08f, 0.09f), // vermelho vivo
            new Color(0.08f, 0.30f, 0.78f), // azul vivo
            new Color(0.98f, 0.76f, 0.10f), // amarelo
            new Color(0.10f, 0.50f, 0.30f), // verde
            new Color(0.94f, 0.44f, 0.10f), // laranja
            new Color(0.22f, 0.56f, 0.88f), // azul claro
            new Color(0.62f, 0.10f, 0.24f), // vinho
            new Color(0.14f, 0.18f, 0.42f), // azul-marinho
        };

        private static readonly Color DarkTrim = new Color(0.12f, 0.12f, 0.13f);
        // Vidro escuro reflexivo (v0.5): interior aparece de leve,
        // como insulfilm de verdade, sem virar aquario.
        private static readonly Color GlassColor = new Color(0.08f, 0.15f, 0.22f, 0.60f);
        private static readonly Color Headlight = new Color(0.92f, 0.95f, 0.98f);
        private static readonly Color Taillight = new Color(0.72f, 0.08f, 0.09f);
        private static readonly Color Plate = new Color(0.94f, 0.94f, 0.96f);
        private static readonly Color PlateBlue = new Color(0.10f, 0.25f, 0.70f);
        private static readonly Color Tire = new Color(0.07f, 0.07f, 0.07f);
        private static readonly Color Hubcap = new Color(0.72f, 0.73f, 0.75f);
        private static readonly Color Chrome = new Color(0.85f, 0.87f, 0.90f);
        private static readonly Color Amber = new Color(0.95f, 0.58f, 0.10f);
        private static readonly Color InteriorDark = new Color(0.16f, 0.16f, 0.18f);
        private static readonly Color SchoolYellow = new Color(0.98f, 0.70f, 0.07f);

        private static readonly Dictionary<string, Mesh> MeshCache =
            new Dictionary<string, Mesh>();
        private static readonly Dictionary<string, Material> TextMaterialCache =
            new Dictionary<string, Material>();
        private static Material _glassMaterial;
        private static Material _paintMaterial;
        private static Material _wheelMaterial;
        private static Material _lensMaterial;

        /// <summary>Lente de farol/lanterna: clone do emissivo com
        /// textura prismática procedural (filetes da lente de
        /// verdade quebrando a luz).</summary>
        private static Material LensMaterial
        {
            get
            {
                if (_lensMaterial != null) return _lensMaterial;
                _lensMaterial = new Material(MaterialFactory.Emissive);
                _lensMaterial.name = "Gemeo_LenteFarol";
                SetMat(_lensMaterial, "_Glossiness", 0.92f);
                SetMat(_lensMaterial, "_EnvBoost", 0.7f);
                if (_lensMaterial.HasProperty("_MainTex"))
                    _lensMaterial.SetTexture("_MainTex",
                                             MakeLensTexture());
                return _lensMaterial;
            }
        }

        /// <summary>Pintura com verniz (v0.7): material próprio
        /// clonado do CarPaint compartilhado — smoothness altíssima
        /// + reflexo de ambiente extra (_EnvBoost do shader) para a
        /// lataria espelhar céu/casas como carro de verdade no fim
        /// de tarde. Metallic baixo: verniz é dielétrico.</summary>
        private static Material PaintMaterial
        {
            get
            {
                if (_paintMaterial != null) return _paintMaterial;
                _paintMaterial = new Material(MaterialFactory.CarPaint);
                _paintMaterial.name = "Gemeo_PinturaVerniz";
                SetMat(_paintMaterial, "_Glossiness", 0.97f);
                SetMat(_paintMaterial, "_Metallic", 0.08f);
                SetMat(_paintMaterial, "_EnvBoost", 1.0f);
                SetMat(_paintMaterial, "_GrazingBoost", 0.20f);
                // Texturas procedurais próprias (geradas em código,
                // sem asset de terceiros): flake metálico na cor e
                // variação de roughness — a lataria deixa de ser
                // plástico liso quando o sol raspa.
                if (_paintMaterial.HasProperty("_MainTex"))
                    _paintMaterial.SetTexture("_MainTex",
                                              MakePaintFlakeTexture());
                // Roughness procedural: o verniz varia de brilho
                // (casca-de-laranja) em vez de espelho perfeito.
                // (Normal map criado em runtime tem formato
                // traiçoeiro no Android; roughness é seguro.)
                if (_paintMaterial.HasProperty("_RoughMap"))
                {
                    _paintMaterial.SetTexture("_RoughMap",
                                              MakePaintRoughTexture());
                    SetMat(_paintMaterial, "_RoughOn", 1f);
                    SetMat(_paintMaterial, "_Glossiness", 1.18f);
                }
                return _paintMaterial;
            }
        }

        /// <summary>Roda: aro/calota metálica brilhando, pneu com
        /// sheen leve de borracha (mesmo material, cor por vértice
        /// separa pneu de aro).</summary>
        private static Material WheelMaterial
        {
            get
            {
                if (_wheelMaterial != null) return _wheelMaterial;
                _wheelMaterial = new Material(MaterialFactory.Wheel);
                _wheelMaterial.name = "Gemeo_Roda";
                SetMat(_wheelMaterial, "_Glossiness", 0.72f);
                SetMat(_wheelMaterial, "_Metallic", 0.55f);
                SetMat(_wheelMaterial, "_EnvBoost", 0.55f);
                return _wheelMaterial;
            }
        }

        private static void SetMat(Material mat, string property,
                                   float value)
        {
            if (mat != null && mat.HasProperty(property))
                mat.SetFloat(property, value);
        }

        /// <summary>Vidro transparente próprio (dá para ver o interior).
        /// Se o shader não estiver no build, cai para o vidro opaco
        /// antigo e o jogo continua igual.</summary>
        private static Material GlassMaterial
        {
            get
            {
                if (_glassMaterial != null) return _glassMaterial;
                Shader shader = Resources.Load<Shader>("Shaders/CarGlass");
                if (shader == null) shader = Shader.Find("GemeoDigital/CarGlass");
                if (shader == null)
                {
                    _glassMaterial = MaterialFactory.Glass;
                    return _glassMaterial;
                }
                _glassMaterial = new Material(shader);
                _glassMaterial.name = "Gemeo_VidroCarro";
                if (_glassMaterial.HasProperty("_Color"))
                    _glassMaterial.SetColor("_Color", Color.white);
                // Insulfilm espelhado: reflexo forte de raspão,
                // interior visível de frente (fresnel no shader).
                SetMat(_glassMaterial, "_Glossiness", 0.98f);
                SetMat(_glassMaterial, "_EnvBoost", 1.85f);
                if (_glassMaterial.HasProperty("_MainTex"))
                    _glassMaterial.SetTexture("_MainTex",
                                              MakeGlassStreakTexture());
                return _glassMaterial;
            }
        }

        public static GameObject CreateCar(CarType type, int colorIndex,
                                          bool dynamicLights = true)
        {
            if (type == CarType.SchoolBus)
                return CreateSchoolBus("Mutuípe");
            Color paint = PaintColors[Mathf.Abs(colorIndex) % PaintColors.Length];
            return Assemble(type, paint, dynamicLights, null);
        }

        public static GameObject CreateMotorcycle(int colorIndex,
                                                  bool withRider = true)
        {
            Color paint = PaintColors[Mathf.Abs(colorIndex) % PaintColors.Length];
            return Assemble(CarType.Motorcycle, paint, true, null,
                            withRider);
        }

        /// <summary>Ônibus escolar amarelo da prefeitura da cidade atual,
        /// com "PREFEITURA DE &lt;CIDADE&gt;" e "ESCOLAR" nas laterais
        /// (texto desenhado em código, sem brasão nem logo oficial),
        /// porta que abre e luzes âmbar de advertência.</summary>
        public static GameObject CreateSchoolBus(string cityName)
        {
            string city = string.IsNullOrEmpty(cityName) ? "Mutuípe" : cityName;
            return Assemble(CarType.SchoolBus, SchoolYellow, true, city,
                            true, null, BusVariant.EscolarGrande);
        }

        /// <summary>Ônibus urbano brasileiro detalhado (v0.6, régua
        /// Rodobus Simulador), sem marca nenhuma: letreiro de destino
        /// frontal com o nome da cidade em letras âmbar de verdade
        /// (fonte bitmap própria), letreiro lateral de linha, porta
        /// dupla dianteira direita que abre (SetDoorOpen), catraca e
        /// cofre perto do motorista, corrimãos amarelos, passageiros
        /// sentados e faixa lateral colorida. colorIndex segue a
        /// paleta PaintColors (a faixa contrasta com a pintura).</summary>
        public static GameObject CreateUrbanBus(string cityName, int colorIndex)
        {
            return CreateUrbanBus(cityName, colorIndex,
                                  BusVariant.UrbanoArredondado);
        }

        public static GameObject CreateUrbanBus(string cityName, int colorIndex,
                                                BusVariant variant)
        {
            string city = string.IsNullOrEmpty(cityName) ? "Mutuípe" : cityName;
            Color paint = PaintColors[Mathf.Abs(colorIndex) % PaintColors.Length];
            if (variant == BusVariant.EscolarGrande)
                variant = BusVariant.UrbanoArredondado;
            return Assemble(CarType.Bus, paint, true, null,
                            true, city, variant);
        }

        private static GameObject Assemble(CarType type, Color paint,
                                           bool dynamicLights, string schoolCity,
                                           bool withRider = true,
                                           string urbanCity = null,
                                           BusVariant variant =
                                               BusVariant.UrbanoArredondado)
        {
            if (type == CarType.SchoolBus)
                variant = BusVariant.EscolarGrande;
            Dimensions d = Dims(type, variant);
            bool moto = type == CarType.Motorcycle;
            bool school = type == CarType.SchoolBus;
            bool urban = type == CarType.Bus && !string.IsNullOrEmpty(urbanCity);

            string rootName = school ? "OnibusEscolar_" + schoolCity
                : urban ? "OnibusUrbano_" + variant + "_" + urbanCity
                : moto ? "Moto" : "Carro_" + type;
            var root = new GameObject(rootName);

            var body = new GameObject("Carroceria");
            body.transform.SetParent(root.transform, false);
            body.AddComponent<MeshFilter>().sharedMesh =
                GetBodyMesh(type, paint,
                            moto ? withRider : dynamicLights, urban,
                            variant);
            MeshRenderer bodyRenderer = body.AddComponent<MeshRenderer>();
            bodyRenderer.sharedMaterial = PaintMaterial;
            bodyRenderer.shadowCastingMode =
                UnityEngine.Rendering.ShadowCastingMode.On;
            bodyRenderer.receiveShadows = true;

            {
                // Vidros + sombra de contato (moto: so a sombra)
                var glass = new GameObject("Vidros");
                glass.transform.SetParent(root.transform, false);
                glass.AddComponent<MeshFilter>().sharedMesh =
                    GetGlassMesh(type, urban, variant);
                MeshRenderer glassRenderer = glass.AddComponent<MeshRenderer>();
                glassRenderer.sharedMaterial = GlassMaterial;
                glassRenderer.shadowCastingMode =
                    UnityEngine.Rendering.ShadowCastingMode.Off;
                glassRenderer.receiveShadows = false;
            }

            var visual = root.AddComponent<CarVisual>();
            visual.WheelRadius = d.WheelRadius;
            visual.IsSchoolBus = school;
            visual.IsUrbanBus = urban;
            visual.Variant = variant;
            visual.LengthMeters = d.Length;
            visual.WidthMeters = d.Width;
            visual.HeightMeters = d.RoofY;
            visual.WheelBaseMeters = d.WheelBase;
            visual.IsMotorcycle = moto;

            Mesh wheelMesh = GetWheelMesh(d.WheelRadius, d.WheelWidth,
                                          WheelStyleOf(type));
            if (moto)
            {
                visual.Wheels = new Transform[2];
                visual.FrontWheels = new Transform[1];
                float[] zs = { 1f, -1f };
                for (int i = 0; i < 2; i++)
                {
                    var wheel = new GameObject(i == 0 ? "RodaDianteira" : "RodaTraseira");
                    wheel.transform.SetParent(root.transform, false);
                    wheel.transform.localPosition = new Vector3(
                        0f, d.WheelRadius, zs[i] * d.WheelBase * 0.5f);
                    wheel.AddComponent<MeshFilter>().sharedMesh = wheelMesh;
                    MeshRenderer wr = wheel.AddComponent<MeshRenderer>();
                    wr.sharedMaterial = WheelMaterial;
                    wr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On;
                    visual.Wheels[i] = wheel.transform;
                    if (i == 0) visual.FrontWheels[0] = wheel.transform;
                }
            }
            else
            {
                visual.Wheels = new Transform[4];
                visual.FrontWheels = new Transform[2];
                float[] xs = { -1f, 1f, -1f, 1f };
                float[] zs = { 1f, 1f, -1f, -1f }; // dianteiras primeiro
                for (int i = 0; i < 4; i++)
                {
                    var wheel = new GameObject("Roda_" + i);
                    wheel.transform.SetParent(root.transform, false);
                    wheel.transform.localPosition = new Vector3(
                        xs[i] * (d.Width * 0.5f - d.WheelWidth * 0.42f),
                        d.WheelRadius, zs[i] * d.WheelBase * 0.5f);
                    wheel.AddComponent<MeshFilter>().sharedMesh = wheelMesh;
                    MeshRenderer wr = wheel.AddComponent<MeshRenderer>();
                    wr.sharedMaterial = WheelMaterial;
                    wr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On;
                    visual.Wheels[i] = wheel.transform;
                    if (i < 2) visual.FrontWheels[i] = wheel.transform;
                }
            }

            // Faróis/lanternas emissivos (acendem à noite pelo fator global)
            var lights = new GameObject("Luzes");
            lights.transform.SetParent(root.transform, false);
            lights.AddComponent<MeshFilter>().sharedMesh =
                GetLightsMesh(type, variant);
            MeshRenderer lightsRenderer = lights.AddComponent<MeshRenderer>();
            lightsRenderer.sharedMaterial = LensMaterial;
            lightsRenderer.shadowCastingMode =
                UnityEngine.Rendering.ShadowCastingMode.Off;

            if (dynamicLights && !moto)
                AddSteeringWheel(root, type, d, visual);
            if (dynamicLights &&
                (type == CarType.Bus || type == CarType.SchoolBus))
                AddWipers(root, type, d, visual, variant);

            if (dynamicLights)
            {
                visual.BrakeMaterial = MakeLightMaterial(new Color(1.0f, 0.10f, 0.08f));
                visual.IndicatorLeftMaterial = MakeLightMaterial(new Color(1.0f, 0.62f, 0.10f));
                visual.IndicatorRightMaterial = MakeLightMaterial(new Color(1.0f, 0.62f, 0.10f));
                AddLightMesh(root, type, 0, visual.BrakeMaterial, variant);
                AddLightMesh(root, type, -1, visual.IndicatorLeftMaterial,
                             variant);
                AddLightMesh(root, type, 1, visual.IndicatorRightMaterial,
                             variant);
            }

            if (school)
            {
                // Letreiros laterais/frente/traseira numa mesh só
                var signs = new GameObject("LetreirosPrefeitura");
                signs.transform.SetParent(root.transform, false);
                signs.AddComponent<MeshFilter>().sharedMesh =
                    GetSchoolSignMesh(schoolCity, variant);
                MeshRenderer signRenderer = signs.AddComponent<MeshRenderer>();
                signRenderer.sharedMaterial = GetSchoolSignMaterial(schoolCity);
                signRenderer.shadowCastingMode =
                    UnityEngine.Rendering.ShadowCastingMode.Off;

                // Porta dianteira direita com pivô na dobradiça
                float halfW = d.Width * 0.5f;
                float halfL = d.Length * 0.5f;
                var pivot = new GameObject("PortaEscolarPivo");
                pivot.transform.SetParent(root.transform, false);
                pivot.transform.localPosition =
                    new Vector3(halfW + 0.015f, 0f, halfL - 0.85f);
                var door = new GameObject("PortaEscolar");
                door.transform.SetParent(pivot.transform, false);
                door.AddComponent<MeshFilter>().sharedMesh =
                    GetSchoolDoorMesh(variant);
                MeshRenderer doorRenderer = door.AddComponent<MeshRenderer>();
                doorRenderer.sharedMaterial = PaintMaterial;
                doorRenderer.shadowCastingMode =
                    UnityEngine.Rendering.ShadowCastingMode.On;
                visual.SchoolDoorPivot = pivot.transform;
                visual.DoorPivot = pivot.transform; // mesmo pivô
                visual.SetDoorOpen(0f);

                // Luzes âmbar do teto (frente e traseira)
                visual.AmberMaterial = MakeLightMaterial(new Color(1.0f, 0.62f, 0.08f));
                var amber = new GameObject("LuzesAmbar");
                amber.transform.SetParent(root.transform, false);
                amber.AddComponent<MeshFilter>().sharedMesh =
                    GetAmberMesh(variant);
                MeshRenderer amberRenderer = amber.AddComponent<MeshRenderer>();
                amberRenderer.sharedMaterial = visual.AmberMaterial;
                amberRenderer.shadowCastingMode =
                    UnityEngine.Rendering.ShadowCastingMode.Off;
                visual.SetAmber(false);
            }

            if (urban)
            {
                // Letreiros (frente, laterais e traseira) numa mesh só
                var signs = new GameObject("LetreirosUrbano");
                signs.transform.SetParent(root.transform, false);
                signs.AddComponent<MeshFilter>().sharedMesh =
                    GetUrbanSignMesh(urbanCity, variant);
                MeshRenderer signRenderer = signs.AddComponent<MeshRenderer>();
                signRenderer.sharedMaterial = GetUrbanSignMaterial(urbanCity);
                signRenderer.shadowCastingMode =
                    UnityEngine.Rendering.ShadowCastingMode.Off;

                // Porta dupla dianteira direita: duas folhas de vidro
                // com pivô nas bordas do vão (centro a 0,85 m da
                // frente, vão de 1,20 m). O vão escuro, os degraus
                // e a faixa segmentada vão na mesh da carroceria
                // (AddUrbanExterior).
                float halfW = d.Width * 0.5f;
                float doorZ = DoorCenterZ(d);
                visual.DoorPivot = AddUrbanDoorLeaf(root, paint,
                    new Vector3(halfW + 0.045f, 0f, doorZ + 0.60f), true,
                    variant);
                visual.DoorPivotRear = AddUrbanDoorLeaf(root, paint,
                    new Vector3(halfW + 0.045f, 0f, doorZ - 0.60f), false,
                    variant);
                visual.SetDoorOpen(0f);
            }
            return root;
        }

        /// <summary>Volante separado e giratório (v0.8, padrão
        /// simulador): aro, raios, cubo com o emblema genérico e
        /// inclinação de verdade. Só nos veículos em movimento; nos
        /// estacionados o volante continua fundido na mesh da
        /// carroceria (zero draw call). Quem gira é o CarVisual,
        /// seguindo a curva do veículo — inclusive o ônibus que o
        /// João dirige.</summary>
        private static void AddSteeringWheel(GameObject root, CarType type,
                                             Dimensions d, CarVisual visual)
        {
            bool boxy = type == CarType.Van || type == CarType.Bus ||
                        type == CarType.SchoolBus;
            float halfW = d.Width * 0.5f;
            float halfL = d.Length * 0.5f;
            Vector3 center = boxy
                ? new Vector3(-halfW * 0.52f, 1.42f, halfL - 0.97f)
                : new Vector3(-halfW * 0.45f, d.BeltY + 0.14f,
                              d.CabinZ + d.CabinLength * 0.40f - 0.30f);
            float radius = boxy ? 0.24f : 0.19f;

            string key = "steering_" + radius.ToString("F2");
            Mesh mesh;
            if (!MeshCache.TryGetValue(key, out mesh))
            {
                var b = new MeshBuilder();
                const int segs = 18;
                for (int i = 0; i < segs; i++)
                {
                    float a0 = i * Mathf.PI * 2f / segs;
                    float a1 = (i + 1) * Mathf.PI * 2f / segs;
                    b.AddBeam(new Vector3(Mathf.Cos(a0) * radius,
                                          Mathf.Sin(a0) * radius, 0f),
                              new Vector3(Mathf.Cos(a1) * radius,
                                          Mathf.Sin(a1) * radius, 0f),
                              0.022f, DarkTrim, 6);
                }
                foreach (float sx in new[] { -1f, 1f })
                    b.AddBeam(Vector3.zero,
                              new Vector3(sx * radius * 0.96f, -0.02f, 0f),
                              0.018f, DarkTrim, 5);
                b.AddBeam(Vector3.zero, new Vector3(0f, -radius * 0.96f, 0f),
                          0.018f, DarkTrim, 5);
                b.AddSphereScaled(Vector3.zero,
                                  new Vector3(0.075f, 0.065f, 0.045f),
                                  12, 8, InteriorDark);
                b.AddSphereScaled(new Vector3(0f, 0f, -0.048f),
                                  new Vector3(0.028f, 0.028f, 0.010f),
                                  10, 6, new Color(0.05f, 0.22f, 0.48f));
                mesh = b.Finish()[0];
                MeshCache[key] = mesh;
            }

            var tilt = new GameObject("VolanteInclinacao");
            tilt.transform.SetParent(root.transform, false);
            tilt.transform.localPosition = center;
            tilt.transform.localRotation = Quaternion.Euler(-18f, 0f, 0f);
            var spin = new GameObject("Volante");
            spin.transform.SetParent(tilt.transform, false);
            spin.AddComponent<MeshFilter>().sharedMesh = mesh;
            MeshRenderer renderer = spin.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = PaintMaterial;
            renderer.shadowCastingMode =
                UnityEngine.Rendering.ShadowCastingMode.Off;
            visual.SteeringWheel = spin.transform;
        }

        /// <summary>Limpadores animados do ônibus (22/12): pivô na
        /// base do para-brisa, braço + palheta de 0,62 m. Quem
        /// varre é o CarVisual quando o Bootstrap diz que chove;
        /// o desenho parado fundido na carroceria saiu dos ônibus.</summary>
        private static void AddWipers(GameObject root, CarType type,
                                      Dimensions d, CarVisual visual,
                                      BusVariant variant)
        {
            float halfW = d.Width * 0.5f;
            float halfL = d.Length * 0.5f;
            float windowBottom, windowTop;
            int windowCount;
            WindowBand(type, variant, d, out windowBottom,
                       out windowTop, out windowCount);
            const string key = "wiper_bus";
            Mesh mesh;
            if (!MeshCache.TryGetValue(key, out mesh))
            {
                var b = new MeshBuilder();
                b.AddBeam(Vector3.zero, new Vector3(0f, 0.70f, 0f),
                          0.014f, DarkTrim, 5);
                b.AddBeam(new Vector3(-0.31f, 0.76f, 0f),
                          new Vector3(0.31f, 0.76f, 0f),
                          0.020f, DarkTrim, 5);
                b.AddSphere(Vector3.zero, 0.035f, 8, 6, DarkTrim);
                mesh = b.Finish()[0];
                MeshCache[key] = mesh;
            }
            foreach (float sx in new[] { -1f, 1f })
            {
                var pivot = new GameObject(sx < 0 ? "LimpadorE"
                                                  : "LimpadorD");
                pivot.transform.SetParent(root.transform, false);
                pivot.transform.localPosition = new Vector3(
                    sx * halfW * 0.42f, windowBottom + 0.03f,
                    halfL + 0.045f);
                pivot.transform.localRotation =
                    Quaternion.Euler(0f, 0f, -52f);
                pivot.AddComponent<MeshFilter>().sharedMesh = mesh;
                MeshRenderer renderer =
                    pivot.AddComponent<MeshRenderer>();
                renderer.sharedMaterial = PaintMaterial;
                renderer.shadowCastingMode =
                    UnityEngine.Rendering.ShadowCastingMode.Off;
                if (sx < 0) visual.WiperLeft = pivot.transform;
                else visual.WiperRight = pivot.transform;
            }
        }

        /// <summary>Uma folha da porta dupla do urbano. frontLeaf:
        /// pivô na borda da frente e folha estendendo para trás;
        /// senão pivô atrás e folha para a frente.</summary>
        private static Transform AddUrbanDoorLeaf(GameObject root, Color paint,
                                                  Vector3 pivotPos,
                                                  bool frontLeaf,
                                                  BusVariant variant)
        {
            var pivot = new GameObject(frontLeaf ? "PortaUrbanoFrentePivo"
                                                 : "PortaUrbanoTrasPivo");
            pivot.transform.SetParent(root.transform, false);
            pivot.transform.localPosition = pivotPos;
            var leaf = new GameObject(frontLeaf ? "PortaUrbanoFrente"
                                                : "PortaUrbanoTras");
            leaf.transform.SetParent(pivot.transform, false);
            leaf.AddComponent<MeshFilter>().sharedMesh =
                GetUrbanDoorLeafMesh(paint, frontLeaf, variant);
            MeshRenderer leafRenderer = leaf.AddComponent<MeshRenderer>();
            leafRenderer.sharedMaterial = PaintMaterial;
            leafRenderer.shadowCastingMode =
                UnityEngine.Rendering.ShadowCastingMode.On;
            return pivot.transform;
        }

        private static Material MakeLightMaterial(Color tint)
        {
            // Clona o emissivo para controlar freio/seta/âmbar por veículo.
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
                                         int which, Material material,
                                         BusVariant variant)
        {
            Dimensions d = Dims(type, variant);
            Fascia f = FasciaOf(type, d, variant);
            float halfL = d.Length * 0.5f;
            float halfW = d.Width * 0.5f;
            var b = new MeshBuilder();
            if (type == CarType.Motorcycle)
            {
                if (which == 0)
                    b.AddBox(new Vector3(0f, 0.82f, -halfL - 0.03f),
                             new Vector3(0.20f, 0.11f, 0.03f),
                             new Color(1f, 0.12f, 0.10f));
                else
                {
                    b.AddBox(new Vector3(which * 0.30f, 0.92f, halfL - 0.18f),
                             new Vector3(0.10f, 0.08f, 0.05f),
                             new Color(1f, 0.62f, 0.10f));
                    b.AddBox(new Vector3(which * 0.24f, 0.80f, -halfL + 0.02f),
                             new Vector3(0.10f, 0.08f, 0.05f),
                             new Color(1f, 0.62f, 0.10f));
                }
            }
            else if (which == 0)
            {
                foreach (float sx in new[] { -1f, 1f })
                    b.AddBox(new Vector3(sx * halfW * f.TailX, f.TailY,
                                         -halfL - 0.035f),
                             new Vector3(f.TailW * 0.92f, f.TailH * 0.88f,
                                         0.03f),
                             new Color(1f, 0.12f, 0.10f));
                float blY = (type == CarType.Van || type == CarType.Bus ||
                             type == CarType.SchoolBus)
                    ? d.RoofY - 0.22f : d.RoofY - 0.14f;
                b.AddBox(new Vector3(0f, blY, -halfL - 0.02f),
                         new Vector3(0.42f, 0.07f, 0.03f),
                         new Color(1f, 0.12f, 0.10f));
            }
            else
            {
                float x = which * halfW * 0.90f;
                b.AddBox(new Vector3(x, f.HeadY, halfL + 0.035f),
                         new Vector3(0.16f, 0.13f, 0.03f),
                         new Color(1f, 0.62f, 0.10f));
                b.AddBox(new Vector3(x, f.TailY, -halfL - 0.035f),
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

        private static Mesh GetLightsMesh(CarType type, BusVariant variant)
        {
            string key = "lights6_" + type + "_" + variant;
            Mesh cached;
            if (MeshCache.TryGetValue(key, out cached)) return cached;
            Dimensions d = Dims(type, variant);
            Fascia f = FasciaOf(type, d, variant);
            float halfL = d.Length * 0.5f;
            float halfW = d.Width * 0.5f;
            var b = new MeshBuilder();
            if (type == CarType.Motorcycle)
            {
                b.AddDisc(new Vector3(0f, 0.95f, halfL - 0.10f),
                          Vector3.right, Vector3.down, 0.105f, 12,
                          new Color(1.0f, 0.95f, 0.78f));
                b.AddBox(new Vector3(0f, 0.82f, -halfL - 0.015f),
                         new Vector3(0.17f, 0.09f, 0.03f),
                         new Color(0.85f, 0.12f, 0.10f));
            }
            else
            {
                foreach (float sx in new[] { -1f, 1f })
                {
                    float headX = sx * halfW * f.HeadX;
                    b.AddBox(new Vector3(headX, f.HeadY, halfL + 0.02f),
                             new Vector3(f.HeadW * 0.92f, f.HeadH * 0.82f,
                                         0.03f),
                             new Color(1.0f, 0.94f, 0.72f));
                    b.AddBox(new Vector3(headX,
                                         f.HeadY + f.HeadH * 0.58f,
                                         halfL + 0.02f),
                             new Vector3(f.HeadW * 0.92f, 0.045f, 0.03f),
                             new Color(0.85f, 0.95f, 1.0f)); // luz diurna
                    float tailX = sx * halfW * f.TailX;
                    b.AddBox(new Vector3(tailX, f.TailY, -halfL - 0.02f),
                             new Vector3(f.TailW * 0.92f, f.TailH * 0.85f,
                                         0.03f),
                             new Color(0.85f, 0.12f, 0.10f));
                    float reverseX = sx * Mathf.Max(0.16f,
                        halfW * f.TailX - f.TailW * 0.5f - 0.09f);
                    b.AddBox(new Vector3(reverseX, f.TailY, -halfL - 0.02f),
                             new Vector3(0.14f, 0.09f, 0.03f),
                             new Color(0.95f, 0.97f, 1.0f)); // luz de ré
                    if (type != CarType.Bus && type != CarType.SchoolBus)
                    {
                        float fogY = type == CarType.Pickup ||
                                     type == CarType.Suv ? 0.46f
                                     : type == CarType.Van ? 0.44f : 0.40f;
                        b.AddDisc(new Vector3(sx * halfW * 0.72f, fogY,
                                              halfL + 0.045f),
                                  Vector3.right, Vector3.down, 0.07f, 10,
                                  new Color(1.0f, 0.92f, 0.70f)); // neblina
                    }
                    b.AddBox(new Vector3(sx * halfW * 0.90f, f.HeadY,
                                         halfL + 0.02f),
                             new Vector3(0.13f, 0.12f, 0.03f),
                             new Color(0.98f, 0.62f, 0.12f)); // seta
                }
                bool boxyLights = type == CarType.Van ||
                                  type == CarType.Bus ||
                                  type == CarType.SchoolBus;
                if (boxyLights)
                {
                    // Luzes de posição do teto (âmbar na frente,
                    // vermelhas atrás) + faixa de luz do salão, que
                    // acende à noite e mostra o interior do ônibus
                    foreach (float mx in new[] { -0.55f, 0f, 0.55f })
                        b.AddBox(new Vector3(mx, d.RoofY - 0.06f,
                                             halfL + 0.02f),
                                 new Vector3(0.16f, 0.07f, 0.03f),
                                 new Color(1.0f, 0.62f, 0.12f));
                    foreach (float mx in new[] { -0.75f, 0.75f })
                        b.AddBox(new Vector3(mx, d.RoofY - 0.06f,
                                             -halfL - 0.02f),
                                 new Vector3(0.16f, 0.07f, 0.03f),
                                 new Color(0.90f, 0.12f, 0.10f));
                    b.AddBox(new Vector3(0, d.RoofY - 0.20f, d.CabinZ),
                             new Vector3(0.20f, 0.035f,
                                         d.CabinLength * 0.78f),
                             new Color(1.0f, 0.92f, 0.76f));
                    // Luz do degrau da porta (direita)
                    if (type != CarType.Van)
                        b.AddBox(new Vector3(halfW - 0.05f, 0.62f,
                                             DoorCenterZ(d)),
                                 new Vector3(0.10f, 0.05f, 0.30f),
                                 new Color(1.0f, 0.90f, 0.70f));
                }
                else
                {
                    // Luz da placa traseira
                    b.AddBox(new Vector3(0, 0.68f, -halfL - 0.03f),
                             new Vector3(0.30f, 0.04f, 0.02f),
                             new Color(1.0f, 0.95f, 0.85f));
                }
            }
            Mesh mesh = b.Finish()[0];
            MeshCache[key] = mesh;
            return mesh;
        }

        private static Mesh GetAmberMesh(BusVariant variant)
        {
            string key = "amber_school_" + variant;
            Mesh cached;
            if (MeshCache.TryGetValue(key, out cached)) return cached;
            Dimensions d = Dims(CarType.SchoolBus, variant);
            float halfL = d.Length * 0.5f;
            float halfW = d.Width * 0.5f;
            var b = new MeshBuilder();
            foreach (float sx in new[] { -1f, 1f })
            {
                b.AddBox(new Vector3(sx * halfW * 0.72f, d.RoofY - 0.16f, halfL + 0.03f),
                         new Vector3(0.30f, 0.16f, 0.05f), Amber);
                b.AddBox(new Vector3(sx * halfW * 0.72f, d.RoofY - 0.16f, -halfL - 0.03f),
                         new Vector3(0.30f, 0.16f, 0.05f), Amber);
            }
            Mesh mesh = b.Finish()[0];
            MeshCache[key] = mesh;
            return mesh;
        }

        private static Mesh GetSchoolDoorMesh(BusVariant variant)
        {
            string key = "school_door5_" + variant;
            Mesh cached;
            if (MeshCache.TryGetValue(key, out cached)) return cached;
            // Coordenadas locais do pivô (dobradiça na frente, lado
            // direito): a folha se estende para trás (-Z).
            var b = new MeshBuilder();
            b.AddBox(new Vector3(0f, 1.22f, -0.48f),
                     new Vector3(0.055f, 1.86f, 0.94f), SchoolYellow);
            b.AddBox(new Vector3(0.032f, 1.22f, -0.48f),
                     new Vector3(0.012f, 1.90f, 0.98f), DarkTrim);
            b.AddBox(new Vector3(0.040f, 1.72f, -0.26f),
                     new Vector3(0.014f, 0.78f, 0.36f),
                     new Color(0.14f, 0.24f, 0.34f));
            b.AddBox(new Vector3(0.040f, 1.72f, -0.70f),
                     new Vector3(0.014f, 0.78f, 0.36f),
                     new Color(0.14f, 0.24f, 0.34f));
            b.AddBox(new Vector3(0.040f, 0.48f, -0.48f),
                     new Vector3(0.014f, 0.16f, 0.90f), DarkTrim);
            b.AddBox(new Vector3(0.055f, 1.18f, -0.88f),
                     new Vector3(0.05f, 0.05f, 0.16f), Chrome);
            Mesh mesh = b.Finish()[0];
            MeshCache[key] = mesh;
            return mesh;
        }

        /// <summary>Folha da porta dupla do urbano, em coordenadas
        /// locais do pivô: vidro grande em cima, painel embaixo,
        /// borracha de vedação na borda e corrimão amarelo vertical
        /// junto ao encontro das folhas.</summary>
        private static Mesh GetUrbanDoorLeafMesh(Color paint, bool frontLeaf,
                                                 BusVariant variant)
        {
            string key = "urban_door5_" + paint + "_" + frontLeaf +
                         "_" + variant;
            Mesh cached;
            if (MeshCache.TryGetValue(key, out cached)) return cached;
            float dir = frontLeaf ? -1f : 1f; // para onde a folha se estende
            float cz = dir * 0.29f;
            Color glass = new Color(0.13f, 0.23f, 0.33f);
            Color rail = new Color(0.98f, 0.76f, 0.10f);
            var b = new MeshBuilder();
            // borracha de vedação (um pouco maior, atrás da folha)
            b.AddBox(new Vector3(-0.006f, 1.465f, cz),
                     new Vector3(0.040f, 2.21f, 0.60f), DarkTrim);
            // folha pintada
            b.AddBox(new Vector3(0f, 1.465f, cz),
                     new Vector3(0.054f, 2.17f, 0.56f), paint);
            // vidro grande da metade de cima + moldura (no compacto
            // ele desce mais, acompanhando os vidros amplos)
            float doorGlassY = variant == BusVariant.UrbanoCompacto
                ? 1.94f : 2.03f;
            float doorGlassH = variant == BusVariant.UrbanoCompacto
                ? 1.02f : 0.84f;
            b.AddBox(new Vector3(0.029f, doorGlassY, cz),
                     new Vector3(0.014f, doorGlassH + 0.08f, 0.46f),
                     DarkTrim);
            b.AddBox(new Vector3(0.034f, doorGlassY, cz),
                     new Vector3(0.012f, doorGlassH, 0.40f), glass);
            // painel inferior rebaixado + faixa na cor da pintura escura
            b.AddBox(new Vector3(0.029f, 0.88f, cz),
                     new Vector3(0.012f, 0.86f, 0.44f), paint * 0.88f);
            b.AddBox(new Vector3(0.032f, 0.52f, cz),
                     new Vector3(0.012f, 0.14f, 0.48f), DarkTrim);
            // corrimão amarelo junto ao encontro das duas folhas
            float edgeZ = dir * 0.52f;
            b.AddBeam(new Vector3(0.075f, 1.02f, edgeZ),
                      new Vector3(0.075f, 1.86f, edgeZ), 0.018f, rail, 6);
            b.AddBeam(new Vector3(0.030f, 1.86f, edgeZ),
                      new Vector3(0.075f, 1.86f, edgeZ), 0.014f, rail, 5);
            b.AddBeam(new Vector3(0.030f, 1.02f, edgeZ),
                      new Vector3(0.075f, 1.02f, edgeZ), 0.014f, rail, 5);
            Mesh mesh = b.Finish()[0];
            MeshCache[key] = mesh;
            return mesh;
        }

        // ---------------- texturas procedurais (v0.7) ----------------
        // Geradas em código na primeira vez que um veículo nasce:
        // peso gráfico de verdade (memória de GPU + detalhe), sem
        // nenhum asset externo e sem encher o APK de arquivo inútil.

        /// <summary>Ruído de valor suave (bilinear na grade), para
        /// variação larga sem blocos quadrados.</summary>
        private static float SmoothNoise(float x, float y, int seed)
        {
            int ix = Mathf.FloorToInt(x), iy = Mathf.FloorToInt(y);
            float tx = x - ix, ty = y - iy;
            tx = tx * tx * (3f - 2f * tx);
            ty = ty * ty * (3f - 2f * ty);
            float a = HashNoise(ix, iy, seed);
            float b = HashNoise(ix + 1, iy, seed);
            float c = HashNoise(ix, iy + 1, seed);
            float d = HashNoise(ix + 1, iy + 1, seed);
            return Mathf.Lerp(Mathf.Lerp(a, b, tx),
                              Mathf.Lerp(c, d, tx), ty);
        }

        private static float HashNoise(int x, int y, int seed)
        {
            int h = x * 374761393 + y * 668265263 + seed * 974634211;
            h = (h ^ (h >> 13)) * 1274126177;
            return ((h ^ (h >> 16)) & 1023) / 1023f;
        }

        /// <summary>Flake metálico da pintura: base quase branca
        /// (multiplica a cor do vértice) com pontinhos que cintilam
        /// e variação larga bem leve.</summary>
        private static Texture2D MakePaintFlakeTexture()
        {
            const int size = 1024;
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, true);
            var pixels = new Color[size * size];
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    float broad = SmoothNoise(x / 24f, y / 24f, 11) * 0.03f;
                    float flake = HashNoise(x, y, 23);
                    float sparkle = flake > 0.985f ? 0.16f
                                  : flake > 0.94f ? 0.06f : 0f;
                    float v = 0.965f + broad + sparkle;
                    pixels[y * size + x] = new Color(v, v, v, 1f);
                }
            tex.SetPixels(pixels);
            tex.Apply(true, true);
            tex.wrapMode = TextureWrapMode.Repeat;
            tex.anisoLevel = 8;
            return tex;
        }

        /// <summary>Roughness do verniz: base baixa (brilho alto)
        /// com ondulação fina de casca-de-laranja e flake.</summary>
        private static Texture2D MakePaintRoughTexture()
        {
            const int size = 1024;
            var tex = new Texture2D(size, size, TextureFormat.RGBA32,
                                    true, true);
            var pixels = new Color[size * size];
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    float peel = SmoothNoise(x / 5f, y / 5f, 37);
                    float flake = HashNoise(x, y, 41);
                    float rough = 0.10f + peel * 0.13f +
                                  (flake > 0.97f ? 0.10f : 0f);
                    pixels[y * size + x] =
                        new Color(rough, rough, rough, 1f);
                }
            tex.SetPixels(pixels);
            tex.Apply(true, true);
            tex.wrapMode = TextureWrapMode.Repeat;
            tex.anisoLevel = 8;
            return tex;
        }

        /// <summary>Filetes prismáticos da lente do farol.</summary>
        private static Texture2D MakeLensTexture()
        {
            const int size = 512;
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, true);
            var pixels = new Color[size * size];
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    float rib = 0.82f + 0.18f *
                        Mathf.Abs(Mathf.Sin(x * 0.55f));
                    float ring = 0.90f + 0.10f *
                        Mathf.Abs(Mathf.Sin(y * 0.22f));
                    float v = rib * ring;
                    pixels[y * size + x] = new Color(v, v, v, 1f);
                }
            tex.SetPixels(pixels);
            tex.Apply(true, true);
            tex.wrapMode = TextureWrapMode.Repeat;
            tex.anisoLevel = 4;
            return tex;
        }

        /// <summary>Vidro com sujeira leve e escorridos verticais
        /// quase invisíveis (multiplica cor/alpha no CarGlass).</summary>
        private static Texture2D MakeGlassStreakTexture()
        {
            const int size = 512;
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, true);
            var pixels = new Color[size * size];
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    float streak = HashNoise(x / 2, 0, 53);
                    float dirt = SmoothNoise(x / 18f, y / 18f, 61) * 0.05f;
                    float v = 0.94f + streak * 0.05f - dirt;
                    pixels[y * size + x] = new Color(v, v, v, 1f);
                }
            tex.SetPixels(pixels);
            tex.Apply(true, true);
            tex.wrapMode = TextureWrapMode.Repeat;
            tex.anisoLevel = 4;
            return tex;
        }

        // ---------------- carroceria + interior ----------------

        private static int SeedOf(Color paint, CarType type)
        {
            return Mathf.RoundToInt(paint.r * 977f + paint.g * 613f +
                                    paint.b * 389f) + (int)type * 131;
        }

        private static Mesh GetBodyMesh(CarType type, Color paint,
                                        bool withDriver, bool urban = false,
                                        BusVariant variant =
                                            BusVariant.UrbanoArredondado)
        {
            string key = "body7_" + type + "_" + paint +
                         "_" + withDriver + "_" + urban + "_" + variant;
            Mesh cached;
            if (MeshCache.TryGetValue(key, out cached)) return cached;
            var b = new MeshBuilder();
            if (type == CarType.Motorcycle)
                BuildMotorcycleBody(b, paint, SeedOf(paint, type), withDriver);
            else
                BuildCarBody(b, type, paint, withDriver, urban, variant);
            Mesh mesh = b.Finish()[0];
            MeshCache[key] = mesh;
            return mesh;
        }

        private static void BuildCarBody(MeshBuilder b, CarType type, Color paint,
                                         bool withDriver,
                                         bool urban = false,
                                         BusVariant variant =
                                             BusVariant.UrbanoArredondado)
        {
            Dimensions d = Dims(type, variant);
            int seed = SeedOf(paint, type) + (int)variant * 977;
            Color paintTop = paint * 1.06f;
            Color paintDark = paint * 0.86f;
            float halfL = d.Length * 0.5f;
            float halfW = d.Width * 0.5f;
            bool boxy = type == CarType.Van || type == CarType.Bus ||
                        type == CarType.SchoolBus;
            bool school = type == CarType.SchoolBus;
            Color trimPaint = school ? DarkTrim : paintDark;

            float bodyBottom = d.WheelRadius * 0.52f;
            float bodyHeight = d.BeltY - bodyBottom;
            b.AddBox(new Vector3(0, bodyBottom + bodyHeight * 0.5f, 0),
                     new Vector3(d.Width * 0.985f, bodyHeight, d.Length * 0.965f),
                     paintDark, paintTop);
            foreach (float sx in new[] { -1f, 1f })
            {
                b.AddBox(new Vector3(sx * (halfW - 0.015f), bodyBottom + 0.07f, 0),
                         new Vector3(0.05f, 0.16f, d.Length * 0.80f), DarkTrim);
                if (!boxy)
                {
                    b.AddBox(new Vector3(sx * (halfW + 0.004f), d.BeltY - 0.34f, 0),
                             new Vector3(0.016f, 0.055f, d.Length * 0.72f),
                             paint * 1.12f);
                    // vinco de porta inclinado (reflexo na lateral)
                    b.AddBeam(new Vector3(sx * (halfW + 0.006f), d.BeltY - 0.52f,
                                          halfL * 0.55f),
                              new Vector3(sx * (halfW + 0.006f), d.BeltY - 0.40f,
                                          -halfL * 0.55f),
                              0.016f, paintDark, 5);
                }
            }

            // Para-lamas arredondados + caixa de roda escura + para-barros
            foreach (float sx in new[] { -1f, 1f })
                foreach (float sz in new[] { -1f, 1f })
                {
                    float wz = sz * d.WheelBase * 0.5f;
                    b.AddDisc(new Vector3(sx * (halfW - 0.14f), d.WheelRadius, wz),
                              Vector3.forward, Vector3.up,
                              d.WheelRadius * 1.16f, 14, DarkTrim);
                    b.AddSphereScaled(
                        new Vector3(sx * (halfW - 0.045f), d.WheelRadius + 0.14f, wz),
                        new Vector3(0.085f, d.WheelRadius * 0.92f,
                                    d.WheelRadius * 1.28f),
                        16, 10, paint);
                    b.AddBox(new Vector3(sx * (halfW - 0.10f), 0.20f,
                                         wz - sz * (d.WheelRadius + 0.10f)),
                             new Vector3(0.05f, 0.34f, 0.05f), DarkTrim);
                }

            if (!boxy)
            {
                float hoodZ = halfL - d.Length * 0.16f;
                b.AddTaperedBox(
                    new Vector3(0, d.BeltY - 0.12f, hoodZ),
                    new Vector2(d.Width * 0.95f, d.Length * 0.31f),
                    new Vector3(0, d.BeltY + 0.02f, hoodZ - d.Length * 0.05f),
                    new Vector2(d.Width * 0.87f, d.Length * 0.20f), paint);
                foreach (float sx in new[] { -1f, 1f })
                    b.AddBeam(new Vector3(sx * halfW * 0.52f, d.BeltY - 0.055f,
                                          halfL - 0.22f),
                              new Vector3(sx * halfW * 0.48f, d.BeltY + 0.015f,
                                          hoodZ - d.Length * 0.10f),
                              0.014f, paintDark, 5);

                if (type == CarType.Pickup)
                {
                    float bedZ = -halfL + d.Length * 0.21f;
                    float bedLen = d.Length * 0.40f;
                    b.AddBox(new Vector3(0, d.BeltY - 0.30f, bedZ),
                             new Vector3(d.Width * 0.90f, 0.07f, bedLen), DarkTrim);
                    for (int i = 0; i < 5; i++)
                        b.AddBox(new Vector3(-halfW * 0.72f + i * halfW * 0.36f,
                                             d.BeltY - 0.255f, bedZ),
                                 new Vector3(0.07f, 0.025f, bedLen * 0.96f),
                                 InteriorDark);
                    foreach (float sx in new[] { -1f, 1f })
                    {
                        b.AddBox(new Vector3(sx * (halfW - 0.05f), d.BeltY - 0.05f, bedZ),
                                 new Vector3(0.10f, 0.50f, bedLen), paint);
                        b.AddBox(new Vector3(sx * (halfW - 0.05f), d.BeltY + 0.22f, bedZ),
                                 new Vector3(0.13f, 0.05f, bedLen), DarkTrim);
                        b.AddSphereScaled(
                            new Vector3(sx * (halfW - 0.22f), d.BeltY - 0.22f,
                                        -d.WheelBase * 0.5f),
                            new Vector3(0.17f, 0.20f, 0.42f), 8, 5, DarkTrim);
                        b.AddBox(new Vector3(sx * (halfW + 0.05f), 0.34f,
                                             d.CabinZ - 0.2f),
                                 new Vector3(0.16f, 0.05f, 1.50f), DarkTrim);
                    }
                    b.AddBox(new Vector3(0, d.BeltY - 0.05f, -halfL + 0.06f),
                             new Vector3(d.Width * 0.96f, 0.50f, 0.10f), paint);
                    b.AddBox(new Vector3(0, d.BeltY + 0.10f, -halfL - 0.005f),
                             new Vector3(0.34f, 0.06f, 0.03f), DarkTrim);
                    // Parede dianteira da caçamba (atrás da cabine)
                    b.AddBox(new Vector3(0, d.BeltY - 0.05f,
                                         bedZ + bedLen * 0.5f),
                             new Vector3(d.Width * 0.96f, 0.50f, 0.08f),
                             paint);
                    // Capota marítima preta com costuras (clássico
                    // da picape cabine dupla brasileira)
                    b.AddBox(new Vector3(0, d.BeltY + 0.185f, bedZ),
                             new Vector3(d.Width * 0.88f, 0.045f,
                                         bedLen * 0.97f),
                             new Color(0.10f, 0.10f, 0.11f));
                    for (int i = 0; i < 3; i++)
                        b.AddBox(new Vector3(0, d.BeltY + 0.212f,
                                             bedZ - bedLen * 0.30f +
                                             i * bedLen * 0.30f),
                                 new Vector3(d.Width * 0.86f, 0.012f, 0.03f),
                                 new Color(0.20f, 0.20f, 0.21f));
                    // Santo-antonio cromado atras da cabine
                    float barZ = d.CabinZ - d.CabinLength * 0.58f;
                    foreach (float sx in new[] { -1f, 1f })
                        b.AddBeam(new Vector3(sx * halfW * 0.82f, d.BeltY + 0.18f, barZ),
                                  new Vector3(sx * halfW * 0.82f, d.RoofY - 0.10f, barZ - 0.12f),
                                  0.035f, Chrome, 7);
                    b.AddBeam(new Vector3(-halfW * 0.82f, d.RoofY - 0.10f, barZ - 0.12f),
                              new Vector3(halfW * 0.82f, d.RoofY - 0.10f, barZ - 0.12f),
                              0.035f, Chrome, 7);
                }
                else
                {
                    float trunkZ = -halfL + d.Length * 0.13f;
                    b.AddTaperedBox(
                        new Vector3(0, d.BeltY - 0.10f, trunkZ),
                        new Vector2(d.Width * 0.95f, d.Length * 0.25f),
                        new Vector3(0, d.BeltY + 0.05f, trunkZ + d.Length * 0.03f),
                        new Vector2(d.Width * 0.86f, d.Length * 0.16f), paint);
                    if (type == CarType.Hatch || type == CarType.Suv)
                        b.AddBox(new Vector3(0, d.RoofY + 0.015f,
                                             d.CabinZ - d.CabinLength * 0.52f),
                                 new Vector3(d.Width * 0.72f, 0.045f, 0.30f),
                                 paintDark);
                }
                AddCabinFrameAndInterior(b, type, d, paint, paintDark, seed, withDriver);
            }
            else
            {
                AddBoxyCabinAndInterior(b, type, d, paint, paintDark, seed,
                                        withDriver, urban, variant);
                if (type == CarType.Bus && !urban)
                {
                    Color stripe = new Color(0.10f, 0.45f, 0.75f);
                    foreach (float sx in new[] { -1f, 1f })
                        b.AddBox(new Vector3(sx * (halfW + 0.005f), 0.95f, 0),
                                 new Vector3(0.02f, 0.35f, d.Length * 0.94f), stripe);
                }
                if (urban)
                    AddUrbanExterior(b, d, paint, variant);
                if (school)
                {
                    foreach (float sx in new[] { -1f, 1f })
                    {
                        b.AddBox(new Vector3(sx * (halfW + 0.004f), 1.68f, -0.3f),
                                 new Vector3(0.016f, 0.09f, d.Length * 0.86f), DarkTrim);
                        b.AddBox(new Vector3(sx * (halfW + 0.004f), 0.62f, -0.3f),
                                 new Vector3(0.016f, 0.10f, d.Length * 0.86f), DarkTrim);
                        for (int i = 0; i < 7; i++)
                            b.AddBox(new Vector3(sx * (halfW + 0.008f), 0.62f,
                                                 -halfL + 1.15f +
                                                 i * (d.Length - 2.30f) / 6f),
                                     new Vector3(0.014f, 0.07f, 0.34f),
                                     i % 2 == 0 ? Plate : Taillight);
                    }
                    // Placa PARE lateral (lado do motorista)
                    b.AddDisc(new Vector3(-halfW - 0.06f, 1.85f, halfL - 1.35f),
                              Vector3.forward, Vector3.up, 0.34f, 8, Plate);
                    b.AddDisc(new Vector3(-halfW - 0.085f, 1.85f, halfL - 1.35f),
                              Vector3.forward, Vector3.up, 0.30f, 8,
                              Taillight);
                    // Vão escuro da porta + degraus (aparece ao abrir)
                    b.AddBox(new Vector3(halfW - 0.10f, 1.22f, halfL - 1.32f),
                             new Vector3(0.22f, 1.88f, 0.92f),
                             new Color(0.10f, 0.10f, 0.11f));
                    b.AddBox(new Vector3(halfW - 0.02f, 0.34f, halfL - 1.32f),
                             new Vector3(0.34f, 0.06f, 0.84f), DarkTrim);
                    b.AddBox(new Vector3(halfW - 0.10f, 0.62f, halfL - 1.32f),
                             new Vector3(0.26f, 0.06f, 0.84f), DarkTrim);
                }
                if (type == CarType.Van)
                {
                    b.AddBox(new Vector3(halfW + 0.004f, 1.02f, -0.55f),
                             new Vector3(0.014f, 0.035f, 1.55f), DarkTrim);
                    b.AddBox(new Vector3(halfW + 0.004f, d.BeltY - 0.02f, 0.25f),
                             new Vector3(0.014f, 1.55f, 0.03f), DarkTrim);
                    b.AddBox(new Vector3(0f, 1.30f, -halfL - 0.004f),
                             new Vector3(0.035f, 1.75f, 0.014f), DarkTrim);
                }
            }

            // Frente/traseira: para-choques, grade, faróis, placas
            foreach (float sz in new[] { -1f, 1f })
            {
                b.AddSphereScaled(new Vector3(0, 0.44f, sz * (halfL - 0.04f)),
                                  new Vector3(halfW * 0.99f, 0.17f, 0.13f),
                                  12, 6, trimPaint);
                b.AddBox(new Vector3(0, 0.26f, sz * (halfL - 0.02f)),
                         new Vector3(d.Width * 0.90f, 0.16f, 0.10f), DarkTrim);
            }
            Fascia f = FasciaOf(type, d, variant);
            b.AddBox(new Vector3(0, f.GrilleY, halfL + 0.005f),
                     new Vector3(f.GrilleW, f.GrilleH, 0.03f), DarkTrim);
            if (type == CarType.Pickup || type == CarType.Suv ||
                variant == BusVariant.UrbanoInclinado)
            {
                // Grade alta/larga com barras verticais cromadas
                int bars = variant == BusVariant.UrbanoInclinado ? 9 : 5;
                for (int i = 0; i < bars; i++)
                    b.AddBox(new Vector3(-f.GrilleW * 0.36f +
                                         i * f.GrilleW * 0.72f /
                                             Mathf.Max(1, bars - 1),
                                         f.GrilleY, halfL + 0.024f),
                             new Vector3(0.035f, f.GrilleH * 0.88f, 0.012f),
                             Chrome);
            }
            else
            {
                int slats = f.GrilleH > 0.19f ? 4 : 3;
                for (int i = 0; i < slats; i++)
                    b.AddBox(new Vector3(0,
                                         f.GrilleY - f.GrilleH * 0.32f +
                                         i * f.GrilleH * 0.64f / (slats - 1),
                                         halfL + 0.024f),
                             new Vector3(f.GrilleW * 0.94f, 0.018f, 0.012f),
                             Chrome);
            }
            AddGenericEmblem(b, new Vector3(0, f.GrilleY, halfL + 0.032f),
                             1f, type == CarType.Pickup ||
                                 type == CarType.Suv ? 0.085f
                                 : boxy ? 0.080f : 0.065f);
            foreach (float sx in new[] { -1f, 1f })
            {
                float headX = sx * halfW * f.HeadX;
                b.AddBox(new Vector3(headX, f.HeadY, halfL + 0.01f),
                         new Vector3(f.HeadW, f.HeadH + 0.02f, 0.045f),
                         DarkTrim);
                b.AddDisc(new Vector3(headX - sx * f.HeadW * 0.22f,
                                      f.HeadY, halfL + 0.038f),
                          Vector3.right, Vector3.down,
                          f.HeadH * 0.40f, 12, Headlight);
                b.AddDisc(new Vector3(headX + sx * f.HeadW * 0.24f,
                                      f.HeadY, halfL + 0.038f),
                          Vector3.right, Vector3.down,
                          f.HeadH * 0.31f, 10, Headlight);
                float tailX = sx * halfW * f.TailX;
                b.AddBox(new Vector3(tailX, f.TailY, -halfL - 0.01f),
                         new Vector3(f.TailW, f.TailH, 0.045f), Taillight);
                b.AddBox(new Vector3(tailX, f.TailY, -halfL - 0.036f),
                         new Vector3(f.TailW * 0.72f, f.TailH * 0.30f, 0.012f),
                         new Color(0.92f, 0.55f, 0.50f));
                if (!boxy)
                    b.AddBox(new Vector3(sx * (halfW + 0.006f), d.BeltY - 0.18f,
                                         d.WheelBase * 0.5f + 0.55f),
                             new Vector3(0.016f, 0.06f, 0.16f), Amber);
            }
            AddPlate(b, new Vector3(0, 0.47f, halfL + 0.085f), 1f, 0.44f);
            AddPlate(b, new Vector3(0, school || type == CarType.Bus ? 0.72f : 0.56f,
                                    -halfL - 0.085f), -1f, 0.44f);
            if (!school && type != CarType.Bus)
                AddGenericEmblem(b,
                    new Vector3(0, type == CarType.Pickup
                                       ? d.BeltY - 0.02f
                                       : type == CarType.Van
                                           ? d.BeltY - 0.04f
                                           : d.BeltY - 0.12f,
                                type == CarType.Pickup ||
                                type == CarType.Van
                                    ? -halfL - 0.01f : -halfL + 0.035f),
                    -1f, type == CarType.Pickup ? 0.07f : 0.055f);
            b.AddBeam(new Vector3(halfW * 0.55f, 0.24f, -halfL + 0.18f),
                      new Vector3(halfW * 0.55f, 0.24f, -halfL - 0.10f),
                      0.038f, Chrome, 8);
            b.AddDisc(new Vector3(halfW * 0.55f, 0.24f, -halfL - 0.105f),
                      Vector3.right, Vector3.up, 0.030f, 10, DarkTrim);

            if (!boxy)
            {
                foreach (float sx in new[] { -1f, 1f })
                {
                    float x = sx * (halfW + 0.004f);
                    float doorFrontZ = d.CabinZ + d.CabinLength * 0.44f;
                    float doorRearZ = type == CarType.Pickup
                        ? d.CabinZ - d.CabinLength * 0.46f
                        : d.CabinZ - d.CabinLength * 0.52f;
                    b.AddBox(new Vector3(x, (d.BeltY + 0.38f) * 0.5f, doorFrontZ),
                             new Vector3(0.012f, d.BeltY - 0.38f, 0.022f), paintDark);
                    b.AddBox(new Vector3(x, (d.BeltY + 0.38f) * 0.5f, doorRearZ),
                             new Vector3(0.012f, d.BeltY - 0.38f, 0.022f), paintDark);
                    b.AddBox(new Vector3(x, (d.BeltY + 0.38f) * 0.5f,
                                         d.CabinZ - d.CabinLength * 0.02f),
                             new Vector3(0.012f, d.BeltY - 0.38f, 0.022f), paintDark);
                    b.AddBox(new Vector3(x, d.BeltY - 0.15f,
                                         d.CabinZ + d.CabinLength * 0.16f),
                             new Vector3(0.025f, 0.04f, 0.21f), Chrome);
                    b.AddBox(new Vector3(x, d.BeltY - 0.15f,
                                         d.CabinZ - d.CabinLength * 0.28f),
                             new Vector3(0.025f, 0.04f, 0.21f), Chrome);
                    float mirrorScale = type == CarType.Pickup ||
                                        type == CarType.Suv ? 1.28f
                                        : type == CarType.Hatch ? 0.92f : 1f;
                    Vector3 mirrorBase = new Vector3(sx * halfW * 0.90f,
                        d.BeltY + 0.14f, d.CabinZ + d.CabinLength * 0.42f);
                    Vector3 mirrorPos = mirrorBase +
                        new Vector3(sx * 0.17f * mirrorScale, 0.05f, 0f);
                    b.AddBeam(mirrorBase, mirrorPos, 0.022f, paintDark, 5);
                    b.AddSphereScaled(mirrorPos,
                        new Vector3(0.055f, 0.075f, 0.11f) * mirrorScale,
                        8, 5, paint);
                    b.AddBox(mirrorPos + new Vector3(sx * 0.045f * mirrorScale,
                                                     0f, -0.055f * mirrorScale),
                             new Vector3(0.02f, 0.11f, 0.16f) * mirrorScale,
                             new Color(0.65f, 0.78f, 0.88f));
                }
                b.AddDisc(new Vector3(halfW + 0.006f, d.BeltY - 0.22f,
                                      -halfL + d.Length * 0.16f),
                          Vector3.forward, Vector3.up, 0.075f, 12, paintDark);
                b.AddSphereScaled(new Vector3(0, d.RoofY + 0.045f,
                                              d.CabinZ - d.CabinLength * 0.30f),
                                  new Vector3(0.035f, 0.055f, 0.11f), 8, 5, paintDark);
                if (type == CarType.Suv)
                    foreach (float sx in new[] { -1f, 1f })
                        b.AddBeam(new Vector3(sx * halfW * 0.55f, d.RoofY + 0.055f,
                                              d.CabinZ + d.CabinLength * 0.30f),
                                  new Vector3(sx * halfW * 0.55f, d.RoofY + 0.055f,
                                              d.CabinZ - d.CabinLength * 0.34f),
                                  0.028f, DarkTrim, 6);
            }
            else
            {
                foreach (float sx in new[] { -1f, 1f })
                {
                    Vector3 armBase = new Vector3(sx * halfW * 0.96f, d.RoofY - 0.45f,
                                                  halfL - 0.25f);
                    float mirrorH = variant == BusVariant.UrbanoCompacto
                        ? 0.36f : variant == BusVariant.EscolarGrande
                        ? 0.46f : 0.42f;
                    Vector3 mirrorPos = armBase + new Vector3(sx * 0.24f, -0.12f, 0.10f);
                    b.AddBeam(armBase, mirrorPos, 0.025f, DarkTrim, 5);
                    b.AddBox(mirrorPos, new Vector3(0.09f, mirrorH, 0.20f), DarkTrim);
                    b.AddBox(mirrorPos + new Vector3(sx * 0.02f, 0f, -0.11f),
                             new Vector3(0.07f, mirrorH - 0.06f, 0.02f),
                             new Color(0.65f, 0.78f, 0.88f));
                    if (type == CarType.Van)
                        b.AddBox(new Vector3(sx * (halfW + 0.008f), d.BeltY - 0.18f,
                                             d.CabinZ + d.CabinLength * 0.30f),
                                 new Vector3(0.025f, 0.045f, 0.20f), DarkTrim);
                }
                if (type == CarType.Bus && !urban)
                {
                    b.AddBox(new Vector3(0, d.RoofY - 0.24f, halfL + 0.015f),
                             new Vector3(1.70f, 0.34f, 0.04f), DarkTrim);
                    for (int i = 0; i < 9; i++)
                        b.AddBox(new Vector3(-0.64f + i * 0.16f, d.RoofY - 0.24f,
                                             halfL + 0.04f),
                                 new Vector3(0.09f, 0.16f, 0.012f), Amber);
                }
            }

            AddVehicleDetails(b, type, d, paint, urban, variant);
            if (type == CarType.Bus || type == CarType.SchoolBus)
                AddBusVariantSignature(b, d, paint, variant);
        }

        /// <summary>Assinatura de cada silhueta de micro-ônibus
        /// (24/12), na mesma mesh em cache: escolar de frente alta
        /// com faixa preta e painel frontal reto; urbano
        /// arredondado com cantos frontais curvos e farol grande
        /// abraçando a quina; compacto com faixa baixa e vidro
        /// amplo emoldurado; inclinado com painel frontal tombado
        /// para trás e grade larga. Formato/clima fiéis, emblema
        /// próprio, nenhum nome de marca.</summary>
        private static void AddBusVariantSignature(MeshBuilder b,
                                                   Dimensions d,
                                                   Color paint,
                                                   BusVariant variant)
        {
            float halfL = d.Length * 0.5f;
            float halfW = d.Width * 0.5f;
            Color paintDark = paint * 0.84f;
            float winBottom, winTop;
            int winCount;
            WindowBand(variant == BusVariant.EscolarGrande
                           ? CarType.SchoolBus : CarType.Bus,
                       variant, d, out winBottom, out winTop, out winCount);
            switch (variant)
            {
                case BusVariant.EscolarGrande:
                    // Faixa preta larga sob as janelas + painel
                    // frontal alto e reto acima do para-brisa.
                    foreach (float sx in new[] { -1f, 1f })
                        b.AddBox(new Vector3(sx * (halfW + 0.007f),
                                             winBottom - 0.10f, -0.25f),
                                 new Vector3(0.018f, 0.20f,
                                             d.Length * 0.88f), DarkTrim);
                    b.AddBox(new Vector3(0, d.RoofY - 0.17f, halfL + 0.008f),
                             new Vector3(d.Width * 0.94f, 0.34f, 0.025f),
                             paint);
                    b.AddBox(new Vector3(0, winBottom - 0.10f, halfL + 0.008f),
                             new Vector3(d.Width * 0.94f, 0.20f, 0.025f),
                             DarkTrim);
                    break;
                case BusVariant.UrbanoArredondado:
                    // Cantos frontais curvos (esferas achatadas) e
                    // retorno do farol grande na lateral.
                    foreach (float sx in new[] { -1f, 1f })
                    {
                        b.AddSphereScaled(
                            new Vector3(sx * (halfW - 0.16f), 1.55f,
                                        halfL - 0.10f),
                            new Vector3(0.17f, 1.05f, 0.16f), 12, 8, paint);
                        b.AddBox(new Vector3(sx * (halfW + 0.010f),
                                             d.BeltY - 0.20f, halfL - 0.34f),
                                 new Vector3(0.018f, 0.20f, 0.52f),
                                 DarkTrim);
                        b.AddBox(new Vector3(sx * (halfW + 0.020f),
                                             d.BeltY - 0.20f, halfL - 0.34f),
                                 new Vector3(0.012f, 0.14f, 0.46f),
                                 Headlight);
                    }
                    // Testa curva acima do para-brisa
                    b.AddSphereScaled(new Vector3(0, d.RoofY - 0.20f,
                                                  halfL - 0.12f),
                                      new Vector3(halfW * 0.96f, 0.22f,
                                                  0.16f), 14, 8, paint);
                    break;
                case BusVariant.UrbanoCompacto:
                    // Moldura preta contínua dos vidros amplos +
                    // faixa baixa integrada ao para-choque.
                    foreach (float sx in new[] { -1f, 1f })
                    {
                        b.AddBox(new Vector3(sx * (halfW + 0.006f),
                                             winTop + 0.035f, d.CabinZ),
                                 new Vector3(0.016f, 0.07f,
                                             d.CabinLength * 0.96f),
                                 DarkTrim);
                        b.AddBox(new Vector3(sx * (halfW + 0.006f),
                                             winBottom - 0.035f, d.CabinZ),
                                 new Vector3(0.016f, 0.07f,
                                             d.CabinLength * 0.96f),
                                 DarkTrim);
                        b.AddBox(new Vector3(sx * (halfW + 0.006f), 0.52f,
                                             d.CabinZ),
                                 new Vector3(0.018f, 0.16f,
                                             d.Length * 0.90f), paintDark);
                    }
                    b.AddBox(new Vector3(0, 0.52f, halfL + 0.010f),
                             new Vector3(d.Width * 0.92f, 0.16f, 0.025f),
                             paintDark);
                    break;
                default: // UrbanoInclinado
                    // Painel frontal tombado: a testa recua conforme
                    // sobe, do para-choque ao para-brisa.
                    b.AddTaperedBox(
                        new Vector3(0, d.BeltY - 0.42f, halfL - 0.02f),
                        new Vector2(d.Width * 0.96f, 0.16f),
                        new Vector3(0, winBottom + 0.10f, halfL - 0.34f),
                        new Vector2(d.Width * 0.92f, 0.12f), paint);
                    foreach (float sx in new[] { -1f, 1f })
                        b.AddBeam(new Vector3(sx * (halfW - 0.05f),
                                              d.BeltY - 0.42f, halfL + 0.02f),
                                  new Vector3(sx * (halfW - 0.09f),
                                              winBottom + 0.10f,
                                              halfL - 0.30f),
                                  0.045f, paintDark, 6);
                    // Filete cromado sobre a grade larga
                    b.AddBox(new Vector3(0, d.BeltY - 0.10f, halfL - 0.16f),
                             new Vector3(d.Width * 0.66f, 0.045f, 0.03f),
                             Chrome);
                    break;
            }
        }

        /// <summary>Detalhes finos v0.7 na mesma mesh em cache
        /// (zero draw call novo): arcos de roda, lente/moldura de
        /// farol, grade com moldura, entrada de ar do para-choque,
        /// difusor, frisos de janela, molduras de borracha das
        /// janelas do ônibus, faixa de proteção lateral, tampas de
        /// bagageiro/combustível, porta de emergência traseira e
        /// espelho convexo auxiliar. Sem marca nenhuma.</summary>
        private static void AddVehicleDetails(MeshBuilder b, CarType type,
                                              Dimensions d, Color paint,
                                              bool urban,
                                              BusVariant variant)
        {
            float halfL = d.Length * 0.5f;
            float halfW = d.Width * 0.5f;
            bool boxy = type == CarType.Van || type == CarType.Bus ||
                        type == CarType.SchoolBus;
            bool school = type == CarType.SchoolBus;
            Color paintDark = paint * 0.84f;
            Fascia f = FasciaOf(type, d, variant);

            // Arco de roda (moldura escura ao redor do pneu)
            foreach (float sx in new[] { -1f, 1f })
                foreach (float sz in new[] { -1f, 1f })
                {
                    float wz = sz * d.WheelBase * 0.5f;
                    float archR = d.WheelRadius * 1.24f;
                    float ax = sx * (halfW + (boxy ? 0.012f : 0.030f));
                    const int archSegs = 14;
                    for (int i = 0; i < archSegs; i++)
                    {
                        float a0 = Mathf.PI * (0.06f + 0.88f * i / archSegs);
                        float a1 = Mathf.PI * (0.06f + 0.88f * (i + 1) / archSegs);
                        b.AddBeam(
                            new Vector3(ax, d.WheelRadius + Mathf.Sin(a0) * archR,
                                        wz + Mathf.Cos(a0) * archR),
                            new Vector3(ax, d.WheelRadius + Mathf.Sin(a1) * archR,
                                        wz + Mathf.Cos(a1) * archR),
                            (boxy || type == CarType.Pickup ||
                             type == CarType.Suv) ? 0.048f : 0.030f,
                            DarkTrim, 5);
                    }
                    // Para-barro reforçado atrás da roda traseira
                    if (sz < 0f)
                        b.AddBox(new Vector3(sx * (halfW - 0.10f), 0.22f,
                                             wz - d.WheelRadius - 0.16f),
                                 new Vector3(0.06f, 0.42f, 0.05f), DarkTrim);
                }

            // Moldura cromada da grade + entrada de ar inferior
            b.AddBox(new Vector3(0, f.GrilleY, halfL + 0.001f),
                     new Vector3(f.GrilleW + 0.05f, f.GrilleH + 0.045f,
                                 0.018f), Chrome);
            b.AddBox(new Vector3(0, 0.335f, halfL + 0.012f),
                     new Vector3(d.Width * 0.60f, 0.155f, 0.035f), DarkTrim);
            for (int i = 0; i < 2; i++)
                b.AddBox(new Vector3(0, 0.305f + i * 0.06f, halfL + 0.032f),
                         new Vector3(d.Width * 0.56f, 0.016f, 0.010f),
                         new Color(0.30f, 0.31f, 0.33f));

            // Farol: anel cromado ao redor de cada projetor +
            // sobrancelha clara (lente de verdade, não adesivo)
            foreach (float sx in new[] { -1f, 1f })
            {
                float headX = sx * halfW * f.HeadX;
                b.AddDisc(new Vector3(headX - sx * f.HeadW * 0.22f,
                                      f.HeadY, halfL + 0.034f),
                          Vector3.right, Vector3.down,
                          f.HeadH * 0.48f, 14, Chrome);
                b.AddDisc(new Vector3(headX + sx * f.HeadW * 0.24f,
                                      f.HeadY, halfL + 0.034f),
                          Vector3.right, Vector3.down,
                          f.HeadH * 0.38f, 12, Chrome);
                // Sobrancelha de luz diurna sobre o farol
                b.AddBox(new Vector3(headX, f.HeadY + f.HeadH * 0.58f,
                                     halfL + 0.028f),
                         new Vector3(f.HeadW * 0.96f, 0.028f, 0.016f),
                         new Color(0.88f, 0.94f, 1.0f));
                // Lanterna traseira segmentada (filete cromado)
                b.AddBox(new Vector3(sx * halfW * f.TailX, f.TailY,
                                     -halfL - 0.038f),
                         new Vector3(f.TailW * 0.92f, 0.022f, 0.010f),
                         Chrome);
            }
            // Moldura das placas (frente e trás)
            b.AddBox(new Vector3(0, 0.47f, halfL + 0.078f),
                     new Vector3(0.48f, 0.175f, 0.010f), DarkTrim);
            b.AddBox(new Vector3(0, school || type == CarType.Bus ? 0.72f : 0.56f,
                                 -halfL - 0.078f),
                     new Vector3(0.48f, 0.175f, 0.010f), DarkTrim);

            // Difusor traseiro com aletas + abafador aparente
            b.AddBox(new Vector3(0, 0.215f, -halfL - 0.012f),
                     new Vector3(d.Width * 0.68f, 0.135f, 0.045f), DarkTrim);
            for (int i = 0; i < 4; i++)
                b.AddBox(new Vector3(-d.Width * 0.24f + i * d.Width * 0.16f,
                                     0.20f, -halfL - 0.038f),
                         new Vector3(0.025f, 0.11f, 0.03f),
                         new Color(0.22f, 0.22f, 0.24f));
            b.AddBeam(new Vector3(halfW * 0.55f, 0.24f, -halfL + 0.42f),
                      new Vector3(halfW * 0.55f, 0.24f, -halfL + 0.16f),
                      0.085f, new Color(0.45f, 0.46f, 0.48f), 9);

            AddTypeSignature(b, type, d, paint, f);

            if (!boxy)
            {
                float roofFrontZ = d.CabinZ + d.CabinLength * 0.30f;
                float roofRearZ = RoofRearZ(type, d);
                foreach (float sx in new[] { -1f, 1f })
                {
                    // Friso cromado superior das janelas + calha do teto
                    b.AddBeam(new Vector3(sx * halfW * 0.835f, d.RoofY - 0.055f,
                                          roofFrontZ + 0.05f),
                              new Vector3(sx * halfW * 0.835f, d.RoofY - 0.055f,
                                          roofRearZ - 0.05f),
                              0.016f, Chrome, 5);
                    // Seta no retrovisor + rebaixo da maçaneta
                    Vector3 mirrorPos = new Vector3(
                        sx * (halfW * 0.90f + 0.17f), d.BeltY + 0.19f,
                        d.CabinZ + d.CabinLength * 0.42f);
                    b.AddBox(mirrorPos + new Vector3(sx * 0.058f, -0.01f, 0.02f),
                             new Vector3(0.014f, 0.035f, 0.15f), Amber);
                    b.AddBox(new Vector3(sx * (halfW + 0.001f), d.BeltY - 0.15f,
                                         d.CabinZ + d.CabinLength * 0.16f),
                             new Vector3(0.012f, 0.065f, 0.25f), paintDark);
                }
                // Faixa preta (frit) no topo do para-brisa e do vigia
                b.AddBeam(new Vector3(-halfW * 0.78f, d.RoofY - 0.085f,
                                      roofFrontZ),
                          new Vector3(halfW * 0.78f, d.RoofY - 0.085f,
                                      roofFrontZ),
                          0.038f, DarkTrim, 6);
                b.AddBeam(new Vector3(-halfW * 0.76f, d.RoofY - 0.085f,
                                      roofRearZ),
                          new Vector3(halfW * 0.76f, d.RoofY - 0.085f,
                                      roofRearZ),
                          0.038f, DarkTrim, 6);
                return;
            }

            // ---- van / ônibus: molduras e painéis de verdade ----
            float windowBottom, windowTop;
            int windows;
            WindowBand(type, variant, d, out windowBottom,
                       out windowTop, out windows);
            float glassY = (windowBottom + windowTop) * 0.5f;
            float glassH = windowTop - windowBottom;
            float winSpan = d.CabinLength * 0.92f;
            float winStep = winSpan / windows;
            foreach (float sx in new[] { -1f, 1f })
            {
                // Borracha ao redor de cada janela lateral
                for (int i = 0; i < windows; i++)
                {
                    float z = d.CabinZ - winSpan * 0.5f + (i + 0.5f) * winStep;
                    if (school && sx > 0 && z > halfL - 1.95f) continue;
                    if (urban && sx > 0 && z > DoorCenterZ(d) - 0.85f)
                        continue;
                    b.AddBox(new Vector3(sx * (halfW - 0.004f), glassY, z),
                             new Vector3(0.030f, glassH + 0.075f,
                                         winStep - 0.085f), DarkTrim);
                    // Linha da janela basculante/deslizante
                    b.AddBox(new Vector3(sx * (halfW + 0.012f),
                                         glassY + glassH * 0.22f, z),
                             new Vector3(0.010f, 0.022f, winStep - 0.18f),
                             DarkTrim);
                }
                // Faixa de proteção lateral + emendas dos painéis
                b.AddBox(new Vector3(sx * (halfW + 0.006f),
                                     windowBottom - 0.14f, d.CabinZ),
                         new Vector3(0.018f, 0.075f, d.CabinLength * 0.97f),
                         DarkTrim);
                for (int i = 0; i < 7; i++)
                {
                    float z = -halfL + 0.9f + i * (d.Length - 1.8f) / 6f;
                    b.AddBox(new Vector3(sx * (halfW + 0.004f), 0.78f, z),
                             new Vector3(0.012f, 0.85f, 0.022f), paintDark);
                }
                // Espelho convexo auxiliar abaixo do principal
                Vector3 auxPos = new Vector3(sx * (halfW + 0.20f),
                                             d.RoofY - 0.95f, halfL - 0.15f);
                b.AddBeam(new Vector3(sx * halfW * 0.96f, d.RoofY - 0.62f,
                                      halfL - 0.25f),
                          auxPos, 0.018f, DarkTrim, 5);
                b.AddBox(auxPos, new Vector3(0.07f, 0.24f, 0.16f), DarkTrim);
                b.AddBox(auxPos + new Vector3(sx * 0.015f, 0f, -0.085f),
                         new Vector3(0.055f, 0.20f, 0.016f),
                         new Color(0.65f, 0.78f, 0.88f));
            }
            // Tampa do combustível (direita) + bagageiro (esquerda)
            b.AddDisc(new Vector3(halfW + 0.008f, 0.95f, -halfL + 1.55f),
                      Vector3.forward, Vector3.up, 0.11f, 12, paintDark);
            if (type != CarType.Van)
            {
                float bagZ = -d.Length * 0.16f, bagLen = d.Length * 0.26f,
                      bagY = 0.72f;
                foreach (float dy in new[] { -0.34f, 0.34f })
                    b.AddBox(new Vector3(-halfW - 0.006f, bagY + dy, bagZ),
                             new Vector3(0.014f, 0.030f, bagLen), paintDark);
                foreach (float dz in new[] { -bagLen * 0.5f, bagLen * 0.5f })
                    b.AddBox(new Vector3(-halfW - 0.006f, bagY, bagZ + dz),
                             new Vector3(0.014f, 0.68f, 0.030f), paintDark);
                b.AddBox(new Vector3(-halfW - 0.014f, bagY + 0.22f, bagZ),
                         new Vector3(0.020f, 0.05f, 0.22f), Chrome);
                // Porta de emergência traseira (moldura + maçaneta)
                foreach (float dx in new[] { -0.42f, 0.42f })
                    b.AddBox(new Vector3(dx, 1.55f, -halfL - 0.008f),
                             new Vector3(0.035f, 1.55f, 0.016f), paintDark);
                b.AddBox(new Vector3(0, 2.32f, -halfL - 0.008f),
                         new Vector3(0.88f, 0.035f, 0.016f), paintDark);
                b.AddBox(new Vector3(0.30f, 1.45f, -halfL - 0.022f),
                         new Vector3(0.20f, 0.045f, 0.025f), Chrome);
            }
        }

        /// <summary>Assinatura visual de cada tipo (v0.8), na mesma
        /// mesh em cache: farol varrido abraçando o para-lama
        /// (hatch/sedã/SUV), lanterna abraçando a quina traseira
        /// (hatch/picape/van), protetor de cárter prateado e capa
        /// cromada do espelho (picape/SUV), cladding e light bar
        /// (SUV), filete cromado e escape duplo (sedã), coluna C
        /// preta e moldura do neblina (hatch), degrau da tampa e
        /// filete da caçamba (picape), teto fechado até o
        /// para-brisa, friso lateral, dobradiças e maçanetas das
        /// portas traseiras (van). Sem marca nenhuma.</summary>
        private static void AddTypeSignature(MeshBuilder b, CarType type,
                                             Dimensions d, Color paint,
                                             Fascia f)
        {
            if (type == CarType.Bus || type == CarType.SchoolBus ||
                type == CarType.Motorcycle)
                return;
            float halfL = d.Length * 0.5f;
            float halfW = d.Width * 0.5f;
            Color silver = new Color(0.62f, 0.64f, 0.66f);

            foreach (float sx in new[] { -1f, 1f })
            {
                if (type == CarType.Hatch || type == CarType.Sedan ||
                    type == CarType.Suv)
                {
                    // Farol varrido: retorno na lateral do para-lama
                    b.AddBox(new Vector3(sx * (halfW + 0.002f), f.HeadY,
                                         halfL - 0.24f),
                             new Vector3(0.02f, f.HeadH * 0.85f, 0.44f),
                             DarkTrim);
                    b.AddBox(new Vector3(sx * (halfW + 0.014f), f.HeadY,
                                         halfL - 0.24f),
                             new Vector3(0.012f, f.HeadH * 0.55f, 0.40f),
                             Headlight);
                }
                if (type == CarType.Hatch || type == CarType.Pickup ||
                    type == CarType.Van)
                    // Lanterna abraçando a quina traseira
                    b.AddBox(new Vector3(sx * (halfW + 0.004f), f.TailY,
                                         -halfL + 0.14f),
                             new Vector3(0.018f, f.TailH * 0.90f, 0.26f),
                             Taillight);
            }

            switch (type)
            {
                case CarType.Hatch:
                    foreach (float sx in new[] { -1f, 1f })
                    {
                        // Coluna C preta (efeito teto flutuante)
                        b.AddBox(new Vector3(sx * halfW * 0.875f,
                                             (d.BeltY + d.RoofY) * 0.5f,
                                             d.CabinZ - d.CabinLength * 0.40f),
                                 new Vector3(0.02f,
                                             d.RoofY - d.BeltY - 0.06f, 0.20f),
                                 DarkTrim);
                        // Moldura do farol de neblina
                        b.AddBox(new Vector3(sx * halfW * 0.72f, 0.40f,
                                             halfL + 0.02f),
                                 new Vector3(0.24f, 0.16f, 0.04f), DarkTrim);
                    }
                    break;
                case CarType.Sedan:
                    // Filete cromado ligando as lanternas + escape duplo
                    b.AddBox(new Vector3(0, f.TailY + f.TailH * 0.5f + 0.03f,
                                         -halfL - 0.038f),
                             new Vector3(d.Width * 0.40f, 0.03f, 0.012f),
                             Chrome);
                    b.AddBeam(new Vector3(-halfW * 0.55f, 0.24f, -halfL + 0.18f),
                              new Vector3(-halfW * 0.55f, 0.24f, -halfL - 0.10f),
                              0.038f, Chrome, 8);
                    b.AddDisc(new Vector3(-halfW * 0.55f, 0.24f, -halfL - 0.105f),
                              Vector3.right, Vector3.up, 0.030f, 10, DarkTrim);
                    break;
                case CarType.Pickup:
                case CarType.Suv:
                    // Protetor de cárter prateado sob a frente
                    b.AddBox(new Vector3(0, 0.30f, halfL - 0.02f),
                             new Vector3(d.Width * 0.52f, 0.20f, 0.06f),
                             silver);
                    foreach (float slotX in new[] { -0.22f, 0.22f })
                        b.AddBox(new Vector3(slotX, 0.30f, halfL + 0.015f),
                                 new Vector3(0.16f, 0.05f, 0.02f), DarkTrim);
                    foreach (float sx in new[] { -1f, 1f })
                    {
                        // Capa cromada do retrovisor grande
                        Vector3 mirrorPos = new Vector3(
                            sx * (halfW * 0.90f + 0.17f * 1.28f),
                            d.BeltY + 0.19f,
                            d.CabinZ + d.CabinLength * 0.42f);
                        b.AddBox(mirrorPos + new Vector3(sx * 0.01f, 0.07f, 0f),
                                 new Vector3(0.10f, 0.035f, 0.26f), Chrome);
                    }
                    if (type == CarType.Pickup)
                    {
                        // Degrau no para-choque traseiro + filete da tampa
                        b.AddBox(new Vector3(0, 0.55f, -halfL - 0.02f),
                                 new Vector3(d.Width * 0.80f, 0.05f, 0.16f),
                                 DarkTrim);
                        b.AddBox(new Vector3(0, d.BeltY + 0.12f,
                                             -halfL - 0.005f),
                                 new Vector3(d.Width * 0.70f, 0.035f, 0.012f),
                                 Chrome);
                    }
                    else
                    {
                        // Cladding inferior + light bar traseira
                        foreach (float sx in new[] { -1f, 1f })
                            b.AddBox(new Vector3(sx * (halfW + 0.006f), 0.42f, 0f),
                                     new Vector3(0.02f, 0.22f,
                                                 d.Length * 0.62f), DarkTrim);
                        b.AddBox(new Vector3(0, f.TailY, -halfL - 0.038f),
                                 new Vector3(d.Width * 0.42f, 0.045f, 0.012f),
                                 new Color(0.85f, 0.15f, 0.12f));
                    }
                    break;
                case CarType.Van:
                {
                    // Teto fechado até para-brisa e portas traseiras
                    float cabinFront = d.CabinZ + d.CabinLength * 0.5f;
                    float cabinRear = d.CabinZ - d.CabinLength * 0.5f;
                    b.AddBox(new Vector3(0, d.RoofY - 0.07f,
                                         (cabinFront + halfL) * 0.5f),
                             new Vector3(d.Width * 0.92f, 0.14f,
                                         halfL - cabinFront + 0.10f), paint);
                    b.AddBox(new Vector3(0, d.RoofY - 0.07f,
                                         (cabinRear - halfL) * 0.5f),
                             new Vector3(d.Width * 0.92f, 0.14f,
                                         halfL + cabinRear + 0.10f), paint);
                    // Moldura preta do para-brisa
                    float winBottom = d.BeltY + 0.18f;
                    float winTop = d.RoofY - 0.20f;
                    foreach (float wy in new[] { winBottom, winTop })
                        b.AddBox(new Vector3(0, wy, halfL + 0.005f),
                                 new Vector3(d.Width * 0.90f, 0.05f, 0.02f),
                                 DarkTrim);
                    foreach (float sx in new[] { -1f, 1f })
                    {
                        b.AddBox(new Vector3(sx * halfW * 0.89f,
                                             (winBottom + winTop) * 0.5f,
                                             halfL + 0.005f),
                                 new Vector3(0.05f, winTop - winBottom, 0.02f),
                                 DarkTrim);
                        // Friso de proteção lateral
                        b.AddBox(new Vector3(sx * (halfW + 0.006f), 0.72f,
                                             d.CabinZ),
                                 new Vector3(0.018f, 0.09f,
                                             d.CabinLength * 0.96f), DarkTrim);
                        // Dobradiças das portas traseiras
                        foreach (float hy in new[] { 0.75f, 1.55f })
                            b.AddBox(new Vector3(sx * halfW * 0.88f, hy,
                                                 -halfL - 0.01f),
                                     new Vector3(0.07f, 0.12f, 0.03f),
                                     DarkTrim);
                        // Maçaneta de cada folha traseira
                        b.AddBox(new Vector3(sx * 0.09f, 1.05f,
                                             -halfL - 0.02f),
                                 new Vector3(0.05f, 0.16f, 0.03f), DarkTrim);
                    }
                    // Para-choque dianteiro cinza com degrau
                    b.AddBox(new Vector3(0, 0.34f, halfL + 0.03f),
                             new Vector3(d.Width * 0.92f, 0.18f, 0.10f),
                             new Color(0.30f, 0.30f, 0.32f));
                    break;
                }
            }
        }

        /// <summary>Cor da faixa lateral do urbano: azul em pintura
        /// clara (o clássico branco com faixa azul), branca em
        /// pintura escura/viva, para sempre contrastar.</summary>
        private static Color UrbanStripeColor(Color paint)
        {
            float lum = paint.r * 0.299f + paint.g * 0.587f +
                        paint.b * 0.114f;
            return lum > 0.55f ? new Color(0.08f, 0.38f, 0.72f)
                               : new Color(0.95f, 0.95f, 0.94f);
        }

        /// <summary>Exterior do ônibus urbano (v0.6): faixa lateral
        /// colorida contornando a frente/traseira (no lado direito
        /// ela para antes da porta), vão escuro da porta dupla com
        /// degraus e frisos amarelos nas bordas, moldura do letreiro
        /// de destino, grade do motor atrás e luzes de posição
        /// laterais. Tudo na mesh da carroceria (zero draw call).</summary>
        private static void AddUrbanExterior(MeshBuilder b, Dimensions d,
                                             Color paint,
                                             BusVariant variant)
        {
            float halfW = d.Width * 0.5f;
            float halfL = d.Length * 0.5f;
            float doorZ = DoorCenterZ(d);
            Color stripe = UrbanStripeColor(paint);
            Color rail = new Color(0.98f, 0.76f, 0.10f);

            // Faixa principal + filete fino acima dela. Lado esquerdo
            // inteiro; direito só atrás da porta.
            float stripeY = variant == BusVariant.UrbanoCompacto
                ? 0.84f : 0.92f;
            float rightStripeLen = (doorZ - 0.66f) + halfL * 0.94f;
            float rightStripeZ = (doorZ - 0.66f) - rightStripeLen * 0.5f;
            b.AddBox(new Vector3(-halfW - 0.005f, stripeY, 0),
                     new Vector3(0.02f, 0.34f, d.Length * 0.94f), stripe);
            b.AddBox(new Vector3(-halfW - 0.005f, stripeY + 0.25f, 0),
                     new Vector3(0.02f, 0.07f, d.Length * 0.94f), stripe);
            b.AddBox(new Vector3(halfW + 0.005f, stripeY, rightStripeZ),
                     new Vector3(0.02f, 0.34f, rightStripeLen), stripe);
            b.AddBox(new Vector3(halfW + 0.005f, stripeY + 0.25f,
                                 rightStripeZ),
                     new Vector3(0.02f, 0.07f, rightStripeLen), stripe);
            // A faixa vira na frente e atrás, como pintura de verdade
            b.AddBox(new Vector3(0, stripeY, halfL + 0.005f),
                     new Vector3(d.Width * 0.92f, 0.34f, 0.02f), stripe);
            b.AddBox(new Vector3(0, stripeY, -halfL - 0.005f),
                     new Vector3(d.Width * 0.92f, 0.34f, 0.02f), stripe);

            // Vão escuro da porta dupla (aparece quando ela abre; a
            // carroceria não tem furo de verdade, igual ao escolar)
            b.AddBox(new Vector3(halfW - 0.083f, 1.45f, doorZ),
                     new Vector3(0.19f, 2.20f, 1.16f),
                     new Color(0.09f, 0.09f, 0.10f));
            // Verga pintada acima da porta, até a faixa das janelas
            b.AddBox(new Vector3(halfW - 0.03f,
                                 Mathf.Min(2.64f, d.RoofY - 0.26f), doorZ),
                     new Vector3(0.07f, 0.18f, 1.24f), paint);
            // Frisos amarelos nas bordas do vão (visibilidade)
            foreach (float edgeZ in new[] { doorZ - 0.57f, doorZ + 0.57f })
                b.AddBox(new Vector3(halfW + 0.014f, 1.45f, edgeZ),
                         new Vector3(0.012f, 2.18f, 0.05f), rail);
            // Degraus de embarque (o de baixo vira estribo)
            b.AddBox(new Vector3(halfW + 0.02f, 0.30f, doorZ),
                     new Vector3(0.30f, 0.07f, 1.08f), DarkTrim);
            b.AddBox(new Vector3(halfW - 0.06f, 0.56f, doorZ),
                     new Vector3(0.24f, 0.07f, 1.08f),
                     new Color(0.28f, 0.28f, 0.30f));
            b.AddBox(new Vector3(halfW + 0.10f, 0.345f, doorZ),
                     new Vector3(0.10f, 0.02f, 1.08f), rail);

            // Moldura do letreiro de destino (o texto vai na mesh
            // dos letreiros, logo à frente desta caixa)
            b.AddBox(new Vector3(0, d.RoofY - 0.24f, halfL + 0.012f),
                     new Vector3(d.Width * 0.82f, 0.44f, 0.04f), DarkTrim);
            // Moldura do letreiro traseiro + grade do motor atrás
            b.AddBox(new Vector3(0, d.RoofY - 0.20f, -halfL - 0.005f),
                     new Vector3(1.32f, 0.38f, 0.03f), DarkTrim);
            b.AddBox(new Vector3(0, 1.52f, -halfL - 0.005f),
                     new Vector3(1.50f, 0.66f, 0.02f), DarkTrim);
            for (int i = 0; i < 4; i++)
                b.AddBox(new Vector3(0, 1.32f + i * 0.14f, -halfL - 0.018f),
                         new Vector3(1.40f, 0.045f, 0.012f),
                         new Color(0.32f, 0.33f, 0.35f));

            // Luzes de posição âmbar nas laterais
            foreach (float sx in new[] { -1f, 1f })
                foreach (float z in new[] { doorZ - 1.10f, 0f,
                                            -halfL + 0.85f })
                    b.AddBox(new Vector3(sx * (halfW + 0.008f), 0.52f, z),
                             new Vector3(0.016f, 0.07f, 0.16f), Amber);
        }

        private static void AddPlate(MeshBuilder b, Vector3 center, float facing,
                                     float width)
        {
            float h = width * 0.32f;
            b.AddBox(center, new Vector3(width, h, 0.018f), Plate);
            b.AddBox(center + new Vector3(0, h * 0.32f, facing * 0.012f),
                     new Vector3(width, h * 0.32f, 0.008f), PlateBlue);
            // tracinhos genéricos no lugar dos caracteres (sem placa real)
            for (int i = 0; i < 7; i++)
                b.AddBox(center + new Vector3(-width * 0.375f + i * width * 0.125f,
                                              -h * 0.18f, facing * 0.012f),
                         new Vector3(width * 0.07f, h * 0.40f, 0.008f), DarkTrim);
        }

        private static void AddCabinFrameAndInterior(MeshBuilder b, CarType type,
            Dimensions d, Color paint, Color paintDark, int seed, bool withDriver)
        {
            float halfW = d.Width * 0.5f;
            float cabinFrontZ = d.CabinZ + d.CabinLength * 0.5f;
            float cabinRearZ = d.CabinZ - d.CabinLength * 0.5f;
            float roofFrontZ = d.CabinZ + d.CabinLength * 0.30f;
            float roofRearZ = RoofRearZ(type, d);

            b.AddTaperedBox(
                new Vector3(0, d.RoofY - 0.085f, (roofFrontZ + roofRearZ) * 0.5f),
                new Vector2(d.Width * 0.84f, roofFrontZ - roofRearZ + 0.16f),
                new Vector3(0, d.RoofY + 0.005f, (roofFrontZ + roofRearZ) * 0.5f),
                new Vector2(d.Width * 0.76f, roofFrontZ - roofRearZ), paint);
            if (type == CarType.Suv || type == CarType.Sedan)
                b.AddBox(new Vector3(0, d.RoofY + 0.012f, d.CabinZ + 0.10f),
                         new Vector3(d.Width * 0.52f, 0.018f, 0.72f),
                         new Color(0.10f, 0.16f, 0.22f));

            foreach (float sx in new[] { -1f, 1f })
            {
                b.AddBeam(new Vector3(sx * halfW * 0.88f, d.BeltY, cabinFrontZ - 0.04f),
                          new Vector3(sx * halfW * 0.80f, d.RoofY - 0.04f, roofFrontZ),
                          0.045f, paint, 6);
                b.AddBeam(new Vector3(sx * halfW * 0.88f, d.BeltY, cabinRearZ + 0.05f),
                          new Vector3(sx * halfW * 0.80f, d.RoofY - 0.04f, roofRearZ),
                          type == CarType.Pickup ? 0.05f : 0.085f, paint, 6);
                b.AddBox(new Vector3(sx * halfW * 0.865f,
                                     (d.BeltY + d.RoofY) * 0.5f,
                                     d.CabinZ - d.CabinLength * 0.02f),
                         new Vector3(0.045f, d.RoofY - d.BeltY, 0.07f), DarkTrim);
                b.AddBox(new Vector3(sx * (halfW * 0.895f), d.BeltY + 0.015f, d.CabinZ),
                         new Vector3(0.02f, 0.03f, d.CabinLength * 0.94f), Chrome);
            }

            AddInterior(b, type, d, seed, withDriver);

            foreach (float sx in new[] { -1f, 1f })
            {
                Vector3 wiperBase = new Vector3(sx * halfW * 0.38f, d.BeltY + 0.05f,
                                                cabinFrontZ + 0.015f);
                Vector3 wiperTip = new Vector3(sx * halfW * 0.62f,
                    d.BeltY + (d.RoofY - d.BeltY) * 0.42f,
                    Mathf.Lerp(cabinFrontZ, roofFrontZ, 0.42f) + 0.015f);
                b.AddBeam(wiperBase, wiperTip, 0.013f, DarkTrim, 5);
            }
            if (type == CarType.Hatch || type == CarType.Suv)
                b.AddBeam(new Vector3(0.10f, d.BeltY + 0.10f, cabinRearZ - 0.02f),
                          new Vector3(-0.28f, d.BeltY + 0.34f, cabinRearZ + 0.06f),
                          0.013f, DarkTrim, 5);
        }

        private static readonly Color[] SeatColors =
        {
            new Color(0.20f, 0.20f, 0.24f), new Color(0.32f, 0.28f, 0.24f),
            new Color(0.18f, 0.24f, 0.34f), new Color(0.42f, 0.36f, 0.30f),
        };
        private static readonly Color[] ShirtColors =
        {
            new Color(0.75f, 0.25f, 0.20f), new Color(0.20f, 0.45f, 0.75f),
            new Color(0.92f, 0.85f, 0.70f), new Color(0.25f, 0.60f, 0.35f),
            new Color(0.90f, 0.65f, 0.15f), new Color(0.55f, 0.30f, 0.65f),
        };
        private static readonly Color[] SkinColors =
        {
            new Color(0.96f, 0.76f, 0.60f), new Color(0.80f, 0.58f, 0.42f),
            new Color(0.62f, 0.42f, 0.30f), new Color(0.45f, 0.30f, 0.21f),
        };

        private static void AddInterior(MeshBuilder b, CarType type, Dimensions d,
                                        int seed, bool withDriver)
        {
            float halfW = d.Width * 0.5f;
            Color seat = SeatColors[Mathf.Abs(seed) % SeatColors.Length];
            float floorY = d.BeltY - 0.55f;
            float dashZ = d.CabinZ + d.CabinLength * 0.40f;
            float frontSeatZ = d.CabinZ + d.CabinLength * 0.10f;

            b.AddBox(new Vector3(0, floorY, d.CabinZ),
                     new Vector3(d.Width * 0.84f, 0.06f, d.CabinLength * 0.96f),
                     InteriorDark);
            b.AddBox(new Vector3(0, d.BeltY + 0.02f, dashZ),
                     new Vector3(d.Width * 0.84f, 0.24f, 0.34f), InteriorDark);
            b.AddBox(new Vector3(0, d.BeltY + 0.10f, dashZ - 0.10f),
                     new Vector3(0.34f, 0.20f, 0.04f),
                     new Color(0.10f, 0.22f, 0.38f));
            b.AddBox(new Vector3(-halfW * 0.45f, d.BeltY + 0.13f, dashZ - 0.06f),
                     new Vector3(0.42f, 0.10f, 0.22f), DarkTrim);
            b.AddBox(new Vector3(0, floorY + 0.18f, frontSeatZ + 0.28f),
                     new Vector3(0.26f, 0.30f, 0.85f), InteriorDark);
            b.AddBox(new Vector3(0, d.RoofY - 0.16f,
                                 d.CabinZ + d.CabinLength * 0.34f),
                     new Vector3(0.30f, 0.09f, 0.03f), DarkTrim);
            // Retrovisor interno: espelho + haste até o teto
            b.AddBox(new Vector3(0, d.RoofY - 0.16f,
                                 d.CabinZ + d.CabinLength * 0.34f - 0.02f),
                     new Vector3(0.27f, 0.07f, 0.012f),
                     new Color(0.65f, 0.78f, 0.88f));
            b.AddBeam(new Vector3(0, d.RoofY - 0.12f,
                                  d.CabinZ + d.CabinLength * 0.34f),
                      new Vector3(0, d.RoofY - 0.03f,
                                  d.CabinZ + d.CabinLength * 0.36f),
                      0.012f, DarkTrim, 5);
            // Quebra-sol dos dois lados
            foreach (float sx in new[] { -1f, 1f })
                b.AddBox(new Vector3(sx * halfW * 0.42f, d.RoofY - 0.13f,
                                     d.CabinZ + d.CabinLength * 0.33f),
                         new Vector3(0.42f, 0.02f, 0.20f),
                         new Color(0.78f, 0.76f, 0.72f));

            // Painel de instrumentos atrás do volante: velocímetro,
            // conta-giros, ponteiros e luzes de aviso
            float clusterX = -halfW * 0.45f;
            b.AddBox(new Vector3(clusterX, d.BeltY + 0.16f, dashZ - 0.16f),
                     new Vector3(0.46f, 0.21f, 0.05f), DarkTrim);
            foreach (float dialOff in new[] { -0.12f, 0.12f })
            {
                Vector3 dial = new Vector3(clusterX + dialOff,
                                           d.BeltY + 0.17f, dashZ - 0.19f);
                b.AddSphereScaled(dial, new Vector3(0.065f, 0.065f, 0.015f),
                                  14, 8, new Color(0.88f, 0.89f, 0.90f));
                b.AddBeam(dial + new Vector3(0f, 0f, -0.018f),
                          dial + new Vector3(0.035f, 0.035f, -0.018f),
                          0.006f, new Color(0.85f, 0.15f, 0.10f), 4);
            }
            foreach (float lampOff in new[] { -0.05f, 0f, 0.05f })
                b.AddBox(new Vector3(clusterX + lampOff, d.BeltY + 0.09f,
                                     dashZ - 0.19f),
                         new Vector3(0.03f, 0.02f, 0.012f),
                         new Color(0.20f, 0.75f, 0.35f));
            // Tela central com rota desenhada (mapa próprio, sem marca)
            b.AddBeam(new Vector3(-0.10f, d.BeltY + 0.04f, dashZ - 0.125f),
                      new Vector3(0.02f, d.BeltY + 0.12f, dashZ - 0.125f),
                      0.010f, new Color(0.25f, 0.85f, 0.40f), 4);
            b.AddBeam(new Vector3(0.02f, d.BeltY + 0.12f, dashZ - 0.125f),
                      new Vector3(0.11f, d.BeltY + 0.16f, dashZ - 0.125f),
                      0.010f, new Color(0.25f, 0.85f, 0.40f), 4);
            // Saídas de ar do painel
            foreach (float ventX in new[] { -0.72f, -0.18f, 0.18f, 0.72f })
                b.AddBox(new Vector3(ventX * halfW, d.BeltY + 0.13f,
                                     dashZ - 0.18f),
                         new Vector3(0.16f, 0.05f, 0.02f), DarkTrim);
            // Alavanca de câmbio manual + freio de mão (Brasil!)
            b.AddBeam(new Vector3(0f, floorY + 0.34f, frontSeatZ + 0.52f),
                      new Vector3(0f, floorY + 0.56f, frontSeatZ + 0.44f),
                      0.016f, Chrome, 6);
            b.AddSphere(new Vector3(0f, floorY + 0.58f, frontSeatZ + 0.43f),
                        0.038f, 10, 7, DarkTrim);
            b.AddBeam(new Vector3(0.10f, floorY + 0.36f, frontSeatZ + 0.18f),
                      new Vector3(0.10f, floorY + 0.44f, frontSeatZ - 0.02f),
                      0.018f, DarkTrim, 5);
            // Pedais do motorista
            foreach (float pedalOff in new[] { -0.10f, 0.02f, 0.14f })
                b.AddBox(new Vector3(clusterX + pedalOff, floorY + 0.12f,
                                     dashZ - 0.28f),
                         new Vector3(0.07f, 0.11f, 0.02f), DarkTrim);
            // Forro das portas dianteiras: apoio de braço + alto-falante
            foreach (float sx in new[] { -1f, 1f })
            {
                b.AddBox(new Vector3(sx * halfW * 0.82f, d.BeltY - 0.22f,
                                     frontSeatZ + 0.10f),
                         new Vector3(0.04f, 0.42f, 0.95f), InteriorDark);
                b.AddBox(new Vector3(sx * halfW * 0.79f, d.BeltY - 0.18f,
                                     frontSeatZ + 0.05f),
                         new Vector3(0.06f, 0.05f, 0.55f), DarkTrim);
                b.AddSphereScaled(new Vector3(sx * halfW * 0.79f,
                                              d.BeltY - 0.38f,
                                              frontSeatZ + 0.42f),
                                  new Vector3(0.015f, 0.09f, 0.09f),
                                  12, 8, DarkTrim);
            }

            Vector3 wheelCenter = new Vector3(-halfW * 0.45f, d.BeltY + 0.14f,
                                              dashZ - 0.30f);
            b.AddBeam(wheelCenter + new Vector3(0, -0.05f, 0.05f),
                      new Vector3(wheelCenter.x, d.BeltY - 0.02f, dashZ - 0.05f),
                      0.028f, DarkTrim, 6);
            if (!withDriver)
            {
                // Estacionado: volante fundido na mesh. Em movimento
                // ele é separado e gira (AddSteeringWheel).
                const int rimSegments = 10;
                for (int i = 0; i < rimSegments; i++)
                {
                    float a0 = i * Mathf.PI * 2f / rimSegments;
                    float a1 = (i + 1) * Mathf.PI * 2f / rimSegments;
                    b.AddBeam(wheelCenter + new Vector3(Mathf.Cos(a0) * 0.19f,
                                                        Mathf.Sin(a0) * 0.19f, 0f),
                              wheelCenter + new Vector3(Mathf.Cos(a1) * 0.19f,
                                                        Mathf.Sin(a1) * 0.19f, 0f),
                              0.021f, DarkTrim, 5);
                }
                b.AddBeam(wheelCenter + new Vector3(-0.18f, 0f, 0f),
                          wheelCenter + new Vector3(0.18f, 0f, 0f),
                          0.018f, DarkTrim, 5);
                b.AddSphere(wheelCenter, 0.055f, 8, 5, InteriorDark);
            }

            foreach (float sx in new[] { -1f, 1f })
                AddSeat(b, sx * halfW * 0.45f, frontSeatZ, floorY, seat, 0.52f);
            {
                // Banco traseiro (inclusive cabine dupla da picape)
                float rearSeatZ = d.CabinZ - d.CabinLength * 0.34f;
                b.AddBox(new Vector3(0, floorY + 0.24f, rearSeatZ),
                         new Vector3(d.Width * 0.78f, 0.15f, 0.52f), seat);
                b.AddBox(new Vector3(0, floorY + 0.52f, rearSeatZ - 0.26f),
                         new Vector3(d.Width * 0.78f, 0.55f, 0.14f), seat);
                foreach (float hx in new[] { -0.45f, 0f, 0.45f })
                    b.AddBox(new Vector3(hx * halfW, floorY + 0.86f, rearSeatZ - 0.28f),
                             new Vector3(0.24f, 0.16f, 0.09f), seat * 0.9f);
            }

            if (withDriver)
            {
                AddSeatedPerson(b, -halfW * 0.45f, frontSeatZ, floorY, seed,
                                wheelCenter + new Vector3(-0.17f, 0.03f, 0f),
                                wheelCenter + new Vector3(0.17f, 0.03f, 0f));
                if (Mathf.Abs(seed) % 3 == 0)
                    AddSeatedPerson(b, halfW * 0.45f, frontSeatZ, floorY, seed + 7,
                                    new Vector3(halfW * 0.45f - 0.16f, floorY + 0.40f,
                                                frontSeatZ + 0.30f),
                                    new Vector3(halfW * 0.45f + 0.16f, floorY + 0.40f,
                                                frontSeatZ + 0.30f));
            }
        }

        private static void AddSeat(MeshBuilder b, float x, float z, float floorY,
                                    Color seat, float width, float scale = 1f)
        {
            b.AddBox(new Vector3(x, floorY + 0.24f * scale, z),
                     new Vector3(width, 0.15f * scale, 0.52f), seat);
            b.AddBox(new Vector3(x, floorY + 0.54f * scale, z - 0.27f),
                     new Vector3(width, 0.58f * scale, 0.14f), seat);
            b.AddBox(new Vector3(x, floorY + 0.90f * scale, z - 0.29f),
                     new Vector3(0.25f, 0.16f * scale, 0.09f), seat * 0.9f);
            b.AddBox(new Vector3(x, floorY + 0.10f * scale, z),
                     new Vector3(width * 0.7f, 0.20f * scale, 0.40f), DarkTrim);
        }

        /// <summary>Pessoa sentada simples (tronco, cabeça, braços até as
        /// mãos indicadas, pernas dobradas). Sem rosto nem marca.</summary>
        private static void AddSeatedPerson(MeshBuilder b, float x, float seatZ,
            float floorY, int seed, Vector3 leftHand, Vector3 rightHand,
            float scale = 1f)
        {
            Color shirt = ShirtColors[Mathf.Abs(seed) % ShirtColors.Length];
            Color skin = SkinColors[Mathf.Abs(seed / 3) % SkinColors.Length];
            Color hair = new Color(0.16f, 0.12f, 0.10f);
            Color pants = new Color(0.22f, 0.26f, 0.40f);
            float hipY = floorY + 0.34f * scale;
            b.AddTaperedBox(new Vector3(x, hipY, seatZ - 0.05f),
                            new Vector2(0.40f, 0.26f),
                            new Vector3(x, hipY + 0.44f * scale, seatZ + 0.03f),
                            new Vector2(0.44f, 0.24f), shirt);
            Vector3 head = new Vector3(x, hipY + 0.60f * scale, seatZ + 0.05f);
            b.AddSphere(head, 0.125f, 16, 11, skin);
            b.AddSphereScaled(head + new Vector3(0, 0.045f, -0.025f),
                              new Vector3(0.13f, 0.10f, 0.13f), 10, 6, hair);
            foreach (float sx in new[] { -1f, 1f })
            {
                Vector3 shoulder = new Vector3(x + sx * 0.23f,
                                               hipY + 0.40f * scale,
                                               seatZ + 0.02f);
                Vector3 hand = sx < 0 ? leftHand : rightHand;
                Vector3 elbow = (shoulder + hand) * 0.5f +
                                new Vector3(sx * 0.05f, -0.10f, 0f);
                b.AddBeam(shoulder, elbow, 0.052f, shirt, 6);
                b.AddBeam(elbow, hand, 0.042f, skin, 6);
                Vector3 hip = new Vector3(x + sx * 0.13f, hipY, seatZ + 0.08f);
                Vector3 knee = new Vector3(x + sx * 0.15f, hipY - 0.04f, seatZ + 0.46f);
                Vector3 foot = new Vector3(x + sx * 0.15f, floorY + 0.05f, seatZ + 0.50f);
                b.AddBeam(hip, knee, 0.075f, pants, 6);
                b.AddBeam(knee, foot, 0.055f, pants, 6);
            }
        }

        private static void AddBoxyCabinAndInterior(MeshBuilder b, CarType type,
            Dimensions d, Color paint, Color paintDark, int seed, bool withDriver,
            bool urban = false,
            BusVariant variant = BusVariant.UrbanoArredondado)
        {
            float halfW = d.Width * 0.5f;
            float halfL = d.Length * 0.5f;
            bool school = type == CarType.SchoolBus;
            float windowBottom, windowTop;
            int windowCount;
            WindowBand(type, variant, d, out windowBottom,
                       out windowTop, out windowCount);
            float cabinH = d.RoofY - d.BeltY;

            Color roofColor = school ? new Color(0.96f, 0.95f, 0.92f) : paint;
            b.AddTaperedBox(new Vector3(0, d.RoofY - 0.16f, d.CabinZ),
                            new Vector2(d.Width * 0.99f, d.CabinLength),
                            new Vector3(0, d.RoofY + 0.02f, d.CabinZ),
                            new Vector2(d.Width * 0.92f, d.CabinLength * 0.97f),
                            roofColor);
            if (type != CarType.Van)
                // Caixa do ar-condicionado do teto, proporcional
                // ao comprimento de cada micro-ônibus.
                b.AddBox(new Vector3(0, d.RoofY + 0.10f, -d.Length * 0.05f),
                         new Vector3(1.15f, 0.16f, d.Length * 0.30f),
                         new Color(0.88f, 0.88f, 0.86f));

            float sillH = windowBottom - d.BeltY;
            foreach (float sx in new[] { -1f, 1f })
                b.AddBox(new Vector3(sx * (halfW - 0.03f), d.BeltY + sillH * 0.5f,
                                     d.CabinZ),
                         new Vector3(0.07f, sillH + 0.04f, d.CabinLength), paint);
            b.AddBox(new Vector3(0, d.BeltY + sillH * 0.5f, halfL - 0.05f),
                     new Vector3(d.Width * 0.98f, sillH + 0.04f, 0.10f), paint);
            b.AddBox(new Vector3(0, d.BeltY + sillH * 0.5f, -halfL + 0.05f),
                     new Vector3(d.Width * 0.98f, sillH + 0.04f, 0.10f), paint);
            b.AddBox(new Vector3(0, (windowTop + d.RoofY) * 0.5f, halfL - 0.05f),
                     new Vector3(d.Width * 0.98f, d.RoofY - windowTop, 0.10f), paint);
            b.AddBox(new Vector3(0, (windowTop + d.RoofY) * 0.5f, -halfL + 0.05f),
                     new Vector3(d.Width * 0.98f, d.RoofY - windowTop, 0.10f), paint);
            foreach (float sx in new[] { -1f, 1f })
                b.AddBox(new Vector3(sx * (halfW - 0.03f),
                                     (windowTop + d.RoofY) * 0.5f, d.CabinZ),
                         new Vector3(0.07f, d.RoofY - windowTop, d.CabinLength), paint);

            int windows = windowCount;
            float winSpan = d.CabinLength * 0.92f;
            float winStep = winSpan / windows;
            foreach (float sx in new[] { -1f, 1f })
            {
                for (int i = 0; i <= windows; i++)
                {
                    float z = d.CabinZ - winSpan * 0.5f + i * winStep;
                    if (school && sx > 0 && z > halfL - 1.95f) continue;
                    if (urban && sx > 0 && z > DoorCenterZ(d) - 0.85f)
                        continue; // porta dupla
                    b.AddBox(new Vector3(sx * (halfW - 0.03f),
                                         (windowBottom + windowTop) * 0.5f, z),
                             new Vector3(0.07f, windowTop - windowBottom, 0.13f),
                             paintDark);
                }
                foreach (float sz in new[] { -1f, 1f })
                    b.AddBox(new Vector3(sx * (halfW - 0.06f),
                                         d.BeltY + cabinH * 0.5f,
                                         sz * (halfL - 0.08f)),
                             new Vector3(0.13f, cabinH, 0.16f), paint);
            }
            if (type != CarType.Van)
                b.AddBox(new Vector3(0, (windowBottom + windowTop) * 0.5f, halfL - 0.04f),
                         new Vector3(0.07f, windowTop - windowBottom, 0.07f), paintDark);

            float floorY = 0.62f;
            b.AddBox(new Vector3(0, floorY, d.CabinZ),
                     new Vector3(d.Width * 0.90f, 0.07f, d.CabinLength * 0.96f),
                     InteriorDark);
            float dashZ = halfL - 0.55f;
            b.AddBox(new Vector3(0, 1.28f, dashZ),
                     new Vector3(d.Width * 0.86f, 0.34f, 0.42f), InteriorDark);
            Vector3 wheelCenter = new Vector3(-halfW * 0.52f, 1.42f, dashZ - 0.42f);
            b.AddBeam(wheelCenter, new Vector3(wheelCenter.x, 1.18f, dashZ - 0.10f),
                      0.032f, DarkTrim, 6);
            if (!withDriver)
                for (int i = 0; i < 10; i++)
                {
                    float a0 = i * Mathf.PI * 2f / 10f;
                    float a1 = (i + 1) * Mathf.PI * 2f / 10f;
                    b.AddBeam(wheelCenter + new Vector3(Mathf.Cos(a0) * 0.24f,
                                                        Mathf.Sin(a0) * 0.24f, 0f),
                              wheelCenter + new Vector3(Mathf.Cos(a1) * 0.24f,
                                                        Mathf.Sin(a1) * 0.24f, 0f),
                              0.024f, DarkTrim, 5);
                }

            // Painel detalhado de ônibus/caminhão (v0.8): tampo do
            // painel, instrumentos com ponteiros, tela com rota,
            // saídas de ar, botões, câmbio longo, pedais, retrovisor
            // interno largo, quebra-sol e alças de apoio.
            b.AddBox(new Vector3(0, 1.47f, dashZ + 0.02f),
                     new Vector3(d.Width * 0.88f, 0.05f, 0.50f),
                     new Color(0.22f, 0.22f, 0.25f));
            float clusterX = -halfW * 0.52f;
            b.AddBox(new Vector3(clusterX, 1.45f, dashZ - 0.24f),
                     new Vector3(0.56f, 0.26f, 0.06f), DarkTrim);
            foreach (float dialOff in new[] { -0.15f, 0.15f })
            {
                Vector3 dial = new Vector3(clusterX + dialOff, 1.47f,
                                           dashZ - 0.28f);
                b.AddSphereScaled(dial, new Vector3(0.085f, 0.085f, 0.018f),
                                  16, 10, new Color(0.88f, 0.89f, 0.90f));
                b.AddBeam(dial + new Vector3(0f, 0f, -0.022f),
                          dial + new Vector3(0.045f, 0.045f, -0.022f),
                          0.007f, new Color(0.85f, 0.15f, 0.10f), 4);
            }
            foreach (float lampOff in new[] { -0.06f, 0f, 0.06f })
                b.AddBox(new Vector3(clusterX + lampOff, 1.36f,
                                     dashZ - 0.28f),
                         new Vector3(0.035f, 0.022f, 0.012f),
                         new Color(0.20f, 0.75f, 0.35f));
            // Tela central com rota (mapa próprio, sem marca)
            b.AddBox(new Vector3(0.05f, 1.44f, dashZ - 0.24f),
                     new Vector3(0.40f, 0.26f, 0.05f),
                     new Color(0.08f, 0.16f, 0.28f));
            b.AddBeam(new Vector3(-0.08f, 1.36f, dashZ - 0.27f),
                      new Vector3(0.05f, 1.46f, dashZ - 0.27f),
                      0.012f, new Color(0.25f, 0.85f, 0.40f), 4);
            b.AddBeam(new Vector3(0.05f, 1.46f, dashZ - 0.27f),
                      new Vector3(0.16f, 1.52f, dashZ - 0.27f),
                      0.012f, new Color(0.25f, 0.85f, 0.40f), 4);
            // Fileira de botões + saídas de ar
            for (int i = 0; i < 6; i++)
                b.AddBox(new Vector3(0.42f + i * 0.09f, 1.34f,
                                     dashZ - 0.24f),
                         new Vector3(0.055f, 0.04f, 0.03f),
                         i == 2 ? new Color(0.85f, 0.15f, 0.10f) : DarkTrim);
            foreach (float ventX in new[] { -0.80f, -0.25f, 0.35f, 0.80f })
                b.AddBox(new Vector3(ventX * halfW, 1.40f, dashZ - 0.22f),
                         new Vector3(0.18f, 0.06f, 0.02f), DarkTrim);
            // Câmbio longo de ônibus + pedais
            b.AddBeam(new Vector3(clusterX + 0.38f, 0.72f, dashZ - 0.55f),
                      new Vector3(clusterX + 0.34f, 1.18f, dashZ - 0.68f),
                      0.020f, Chrome, 6);
            b.AddSphere(new Vector3(clusterX + 0.34f, 1.21f, dashZ - 0.69f),
                        0.045f, 10, 7, DarkTrim);
            foreach (float pedalOff in new[] { -0.14f, 0f, 0.16f })
                b.AddBox(new Vector3(clusterX + pedalOff, 0.78f,
                                     dashZ - 0.30f),
                         new Vector3(0.09f, 0.14f, 0.02f), DarkTrim);
            // Retrovisor interno largo + quebra-sol do motorista
            b.AddBox(new Vector3(0, windowTop - 0.14f, halfL - 0.20f),
                     new Vector3(0.66f, 0.17f, 0.03f), DarkTrim);
            b.AddBox(new Vector3(0, windowTop - 0.14f, halfL - 0.225f),
                     new Vector3(0.62f, 0.14f, 0.012f),
                     new Color(0.65f, 0.78f, 0.88f));
            b.AddBox(new Vector3(clusterX, windowTop - 0.10f, halfL - 0.28f),
                     new Vector3(0.55f, 0.02f, 0.24f),
                     new Color(0.78f, 0.76f, 0.72f));
            // Alças de apoio nas colunas dianteiras
            foreach (float sx in new[] { -1f, 1f })
                b.AddBeam(new Vector3(sx * (halfW - 0.14f), 1.55f,
                                      halfL - 0.30f),
                          new Vector3(sx * (halfW - 0.14f),
                                      Mathf.Min(2.05f, windowTop + 0.08f),
                                      halfL - 0.30f),
                          0.020f, new Color(0.98f, 0.76f, 0.10f), 6);
            Color bench = school ? new Color(0.16f, 0.38f, 0.30f)
                        : type == CarType.Bus ? new Color(0.18f, 0.30f, 0.55f)
                        : SeatColors[Mathf.Abs(seed) % SeatColors.Length];
            float firstRowZ = type == CarType.Van ? 0.55f : halfL - 2.15f;
            // Fileiras cabem no comprimento real: compacto tem
            // menos bancos que o escolar grande, sem atravessar
            // a traseira (antes eram 8 fixas p/ 10,50 m).
            int rows = type == CarType.Van ? 3
                : Mathf.Clamp(Mathf.FloorToInt(
                      (firstRowZ - (-halfL + 0.85f)) / 1.02f) + 1, 4, 8);
            for (int r = 0; r < rows; r++)
            {
                float z = firstRowZ - r * (type == CarType.Van ? 1.05f : 1.02f);
                float benchLift = type == CarType.Van ? 0.30f : 0.55f;
                foreach (float sx in new[] { -1f, 1f })
                {
                    float x = sx * halfW * 0.52f;
                    b.AddBox(new Vector3(x, floorY + benchLift, z),
                             new Vector3(d.Width * 0.38f, 0.14f, 0.48f), bench);
                    b.AddBox(new Vector3(x, floorY + benchLift + 0.42f, z - 0.27f),
                             new Vector3(d.Width * 0.38f, 0.82f, 0.13f), bench);
                }
            }
            float driverScale = type == CarType.Van ? 1.15f : 1.30f;
            float driverFloor = type == CarType.Van ? floorY : floorY + 0.23f;
            AddSeat(b, -halfW * 0.52f, dashZ - 0.85f, driverFloor,
                    InteriorDark, 0.56f, driverScale);
            if (withDriver)
                AddSeatedPerson(b, -halfW * 0.52f, dashZ - 0.85f, driverFloor,
                                seed,
                                wheelCenter + new Vector3(-0.21f, 0.04f, 0f),
                                wheelCenter + new Vector3(0.21f, 0.04f, 0f),
                                driverScale);
            if (urban)
                AddUrbanInterior(b, d, seed, withDriver, firstRowZ, rows);
            // Limpador parado fundido só na van; ônibus em movimento
            // ganha limpador animado separado (AddWipers).
            if (type == CarType.Van || !withDriver)
                foreach (float sx in new[] { -1f, 1f })
                    b.AddBeam(new Vector3(sx * halfW * 0.40f, windowBottom + 0.04f,
                                          halfL + 0.03f),
                              new Vector3(sx * halfW * 0.68f,
                                          windowBottom + (windowTop - windowBottom) * 0.55f,
                                          halfL + 0.03f),
                              0.016f, DarkTrim, 5);
        }

        /// <summary>Interior do ônibus urbano (v0.6): catraca de
        /// três braços e cofre do cobrador perto do motorista,
        /// corrimãos amarelos no teto e nas laterais do corredor com
        /// alças de segurar, banco preferencial amarelo na primeira
        /// fileira e 3-6 passageiros sentados (determinístico pela
        /// cor, para a mesh continuar em cache).</summary>
        private static void AddUrbanInterior(MeshBuilder b, Dimensions d,
                                             int seed, bool withDriver,
                                             float firstRowZ, int rows)
        {
            Color rail = new Color(0.98f, 0.76f, 0.10f);
            Color metal = new Color(0.42f, 0.44f, 0.47f);
            float floorY = 0.62f;
            float halfL = d.Length * 0.5f;
            float doorZ = DoorCenterZ(d);
            float dashZ = halfL - 0.55f;

            // Cofre do cobrador, à direita do motorista
            b.AddBox(new Vector3(0.02f, 1.02f, doorZ - 0.42f),
                     new Vector3(0.36f, 0.80f, 0.44f),
                     new Color(0.25f, 0.27f, 0.30f));
            b.AddBox(new Vector3(0.02f, 1.45f, doorZ - 0.42f),
                     new Vector3(0.40f, 0.06f, 0.48f), metal);
            b.AddBox(new Vector3(0.02f, 1.49f, doorZ - 0.42f),
                     new Vector3(0.16f, 0.02f, 0.03f), DarkTrim); // fenda

            // Catraca logo atrás da porta: poste + três braços
            b.AddCylinder(new Vector3(0.42f, floorY, doorZ - 1.02f),
                          0.045f, 0.68f, 8, metal);
            Vector3 hub = new Vector3(0.42f, 1.30f, doorZ - 1.02f);
            b.AddSphere(hub, 0.065f, 8, 5, DarkTrim);
            b.AddBeam(hub, hub + new Vector3(0.34f, 0f, 0f), 0.018f, Chrome, 6);
            b.AddBeam(hub, hub + new Vector3(-0.17f, 0f, 0.29f), 0.018f, Chrome, 6);
            b.AddBeam(hub, hub + new Vector3(-0.17f, 0f, -0.29f), 0.018f, Chrome, 6);

            // Balaústre amarelo junto à porta + corrimão sobre ela
            b.AddBeam(new Vector3(0.98f, floorY, doorZ - 0.68f),
                      new Vector3(0.98f, 2.55f, doorZ - 0.68f), 0.024f, rail, 6);
            b.AddBeam(new Vector3(0.98f, 2.45f, doorZ - 0.68f),
                      new Vector3(0.98f, 2.45f, doorZ + 0.45f), 0.020f, rail, 6);

            // Corrimãos longitudinais do teto + montantes no corredor
            float railFrontZ = doorZ - 1.10f;
            float railRearZ = -halfL + 0.95f;
            foreach (float sx in new[] { -1f, 1f })
            {
                b.AddBeam(new Vector3(sx * 0.35f, 2.52f, railFrontZ),
                          new Vector3(sx * 0.35f, 2.52f, railRearZ),
                          0.022f, rail, 6);
                foreach (float z in new[] { firstRowZ - 0.51f,
                                            firstRowZ - 2.55f,
                                            firstRowZ - 4.59f,
                                            railRearZ + 0.27f })
                    b.AddBeam(new Vector3(sx * 0.30f, floorY, z),
                              new Vector3(sx * 0.35f, 2.52f, z),
                              0.020f, rail, 6);
            }
            // Alças de segurar penduradas (alternando os lados)
            int straps = Mathf.Clamp(rows, 4, 6);
            for (int i = 0; i < straps; i++)
            {
                float sx = i % 2 == 0 ? -1f : 1f;
                float z = firstRowZ - 0.35f - i * 1.0f;
                b.AddBeam(new Vector3(sx * 0.35f, 2.52f, z),
                          new Vector3(sx * 0.35f, 2.34f, z),
                          0.011f, DarkTrim, 5);
                b.AddBox(new Vector3(sx * 0.35f, 2.31f, z),
                         new Vector3(0.17f, 0.035f, 0.04f), rail);
            }

            // Banco preferencial amarelo (primeira fileira, esquerda)
            b.AddBox(new Vector3(-0.65f, floorY + 0.63f, firstRowZ),
                     new Vector3(0.95f, 0.04f, 0.48f), rail);
            b.AddBox(new Vector3(-0.65f, floorY + 0.99f, firstRowZ - 0.20f),
                     new Vector3(0.95f, 0.80f, 0.04f), rail);

            // Validador de cartão junto à porta + tela acesa
            b.AddBox(new Vector3(0.78f, 1.18f, doorZ - 0.74f),
                     new Vector3(0.20f, 0.34f, 0.12f),
                     new Color(0.16f, 0.18f, 0.22f));
            b.AddBox(new Vector3(0.78f, 1.28f, doorZ - 0.81f),
                     new Vector3(0.14f, 0.12f, 0.02f),
                     new Color(0.25f, 0.75f, 0.85f));
            b.AddDisc(new Vector3(0.78f, 1.08f, doorZ - 0.81f),
                      Vector3.right, Vector3.up, 0.045f, 10,
                      new Color(0.30f, 0.85f, 0.40f));
            // Painel do motorista: mostradores + tela central
            foreach (float gx in new[] { -0.82f, -0.58f })
                b.AddDisc(new Vector3(gx, 1.38f, dashZ - 0.08f),
                          Vector3.right, Vector3.up, 0.085f, 12,
                          new Color(0.75f, 0.82f, 0.88f));
            b.AddBox(new Vector3(-0.12f, 1.36f, dashZ - 0.06f),
                     new Vector3(0.30f, 0.20f, 0.03f),
                     new Color(0.12f, 0.30f, 0.45f));
            // Faixa do corredor com bordas amarelas + placa de
            // assento preferencial sobre a primeira fileira
            b.AddBox(new Vector3(0, floorY + 0.045f, -d.Length * 0.04f),
                     new Vector3(0.52f, 0.02f, d.Length * 0.82f),
                     new Color(0.13f, 0.13f, 0.15f));
            foreach (float sx in new[] { -1f, 1f })
                b.AddBox(new Vector3(sx * 0.28f, floorY + 0.058f,
                                     -d.Length * 0.04f),
                         new Vector3(0.045f, 0.012f, d.Length * 0.82f),
                         rail);
            b.AddBox(new Vector3(-0.65f, 2.38f, firstRowZ + 0.30f),
                     new Vector3(0.62f, 0.20f, 0.03f), rail);
            b.AddBox(new Vector3(-0.65f, 2.38f, firstRowZ + 0.28f),
                     new Vector3(0.50f, 0.10f, 0.035f),
                     new Color(0.10f, 0.35f, 0.75f));

            // Passageiros sentados (só no ônibus em movimento)
            if (!withDriver) return;
            int passengers = 3 + Mathf.Abs(seed) % 4; // 3 a 6
            float seatX = d.Width * 0.35f;
            float[] slotX = { -seatX, seatX, -seatX * 0.5f,
                              seatX * 0.5f, -seatX, seatX * 0.5f };
            int[] slotRow = { 1, 2, 3, 4, 5, 6 };
            passengers = Mathf.Min(passengers, Mathf.Max(1, rows - 1));
            for (int i = 0; i < passengers; i++)
            {
                float x = slotX[i];
                float z = firstRowZ - slotRow[i] * 1.02f;
                // piso "virtual" na altura do banco elevado do ônibus
                float seatFloor = 0.95f; // cabeça acima do encosto
                AddSeatedPerson(b, x, z, seatFloor, seed + 11 + i * 13,
                    new Vector3(x - 0.16f, seatFloor + 0.42f, z + 0.30f),
                    new Vector3(x + 0.16f, seatFloor + 0.42f, z + 0.30f),
                    1.05f);
            }
        }

        // ---------------- moto com piloto ----------------

        private static void BuildMotorcycleBody(MeshBuilder b, Color paint,
                                                int seed, bool withRider)
        {
            Dimensions d = Dims(CarType.Motorcycle);
            float halfL = d.Length * 0.5f;
            float frontZ = d.WheelBase * 0.5f;
            float rearZ = -d.WheelBase * 0.5f;
            Color paintDark = paint * 0.82f;

            b.AddSphereScaled(new Vector3(0, d.WheelRadius + 0.16f, frontZ - 0.02f),
                              new Vector3(0.085f, 0.16f, 0.40f), 16, 10, paint);
            b.AddSphereScaled(new Vector3(0, d.WheelRadius + 0.20f, rearZ - 0.10f),
                              new Vector3(0.09f, 0.17f, 0.42f), 10, 6, paintDark);
            Vector3 headTube = new Vector3(0, 1.02f, frontZ - 0.34f);
            foreach (float sx in new[] { -1f, 1f })
                b.AddBeam(new Vector3(sx * 0.055f, d.WheelRadius, frontZ),
                          headTube + new Vector3(sx * 0.055f, 0f, 0f),
                          0.028f, Chrome, 6);
            Vector3 barCenter = new Vector3(0, 1.10f, frontZ - 0.42f);
            b.AddBeam(headTube, barCenter, 0.032f, DarkTrim, 6);
            foreach (float sx in new[] { -1f, 1f })
            {
                Vector3 grip = new Vector3(sx * 0.31f, 1.12f, frontZ - 0.52f);
                b.AddBeam(barCenter, grip, 0.021f, Chrome, 6);
                b.AddBeam(grip, grip + new Vector3(sx * 0.07f, 0f, -0.03f),
                          0.027f, DarkTrim, 6);
                Vector3 mirrorPos = grip + new Vector3(sx * 0.03f, 0.20f, 0.02f);
                b.AddBeam(grip, mirrorPos, 0.011f, DarkTrim, 5);
                b.AddSphereScaled(mirrorPos, new Vector3(0.075f, 0.055f, 0.025f),
                                  8, 5, DarkTrim);
                b.AddBox(mirrorPos + new Vector3(0, 0, -0.028f),
                         new Vector3(0.12f, 0.085f, 0.012f),
                         new Color(0.65f, 0.78f, 0.88f));
                b.AddBox(new Vector3(sx * 0.20f, 0.94f, frontZ - 0.24f),
                         new Vector3(0.09f, 0.07f, 0.06f), Amber);
            }
            b.AddBeam(new Vector3(0, 0.95f, frontZ - 0.30f),
                      new Vector3(0, 0.95f, frontZ - 0.13f), 0.115f, DarkTrim, 10);
            b.AddDisc(new Vector3(0, 0.95f, frontZ - 0.115f),
                      Vector3.right, Vector3.down, 0.10f, 12, Headlight);
            b.AddBox(new Vector3(0, 1.06f, frontZ - 0.40f),
                     new Vector3(0.16f, 0.07f, 0.05f), DarkTrim);
            b.AddSphereScaled(new Vector3(0, 0.86f, 0.18f),
                              new Vector3(0.17f, 0.15f, 0.34f), 12, 7, paint);
            b.AddBox(new Vector3(0, 0.84f, -0.28f),
                     new Vector3(0.30f, 0.11f, 0.62f), DarkTrim);
            b.AddTaperedBox(new Vector3(0, 0.80f, -0.72f),
                            new Vector2(0.30f, 0.42f),
                            new Vector3(0, 0.90f, -0.78f),
                            new Vector2(0.20f, 0.30f), paint);
            b.AddBeam(headTube, new Vector3(0, 0.55f, -0.05f), 0.038f, paintDark, 6);
            b.AddBox(new Vector3(0, 0.42f, 0.02f),
                     new Vector3(0.34f, 0.34f, 0.52f),
                     new Color(0.30f, 0.30f, 0.32f));
            foreach (float sx in new[] { -1f, 1f })
            {
                b.AddBeam(new Vector3(sx * 0.07f, 0.42f, -0.10f),
                          new Vector3(sx * 0.07f, d.WheelRadius, rearZ),
                          0.028f, DarkTrim, 6);
                b.AddBeam(new Vector3(sx * 0.10f, 0.78f, -0.42f),
                          new Vector3(sx * 0.08f, 0.48f, -0.28f),
                          0.030f, Chrome, 6);
                b.AddBox(new Vector3(sx * 0.24f, 0.38f, -0.02f),
                         new Vector3(0.16f, 0.035f, 0.10f), DarkTrim);
                b.AddBox(new Vector3(sx * 0.20f, 0.72f, -0.62f),
                         new Vector3(0.14f, 0.035f, 0.09f), DarkTrim);
            }
            b.AddBeam(new Vector3(0.12f, 0.38f, 0.22f),
                      new Vector3(0.17f, 0.46f, -0.30f), 0.035f, Chrome, 7);
            b.AddBeam(new Vector3(0.17f, 0.46f, -0.30f),
                      new Vector3(0.18f, 0.54f, -0.86f), 0.062f, Chrome, 9);
            b.AddDisc(new Vector3(0.18f, 0.54f, -0.87f),
                      Vector3.right, Vector3.up, 0.045f, 10, DarkTrim);
            b.AddBox(new Vector3(0, 0.82f, -halfL + 0.02f),
                     new Vector3(0.18f, 0.10f, 0.05f), Taillight);
            AddPlate(b, new Vector3(0, 0.60f, -halfL - 0.01f), -1f, 0.30f);
            foreach (float sx in new[] { -1f, 1f })
                b.AddBox(new Vector3(sx * 0.20f, 0.78f, -halfL + 0.06f),
                         new Vector3(0.09f, 0.07f, 0.06f), Amber);

            if (withRider)
            {
                AddRider(b, paint, seed, frontZ);
            }
            else
            {
                // Estacionada: pezinho lateral + capacete no guidao
                b.AddBeam(new Vector3(-0.10f, 0.42f, -0.05f),
                          new Vector3(-0.34f, 0.02f, -0.16f),
                          0.022f, DarkTrim, 5);
                b.AddSphere(new Vector3(0.30f, 1.02f, frontZ - 0.50f),
                            0.145f, 10, 7, paint);
                b.AddBox(new Vector3(0.30f, 1.03f, frontZ - 0.38f),
                         new Vector3(0.20f, 0.08f, 0.06f),
                         new Color(0.10f, 0.14f, 0.20f));
            }
        }

        private static void AddRider(MeshBuilder b, Color paint, int seed, float frontZ)
        {
            Color shirt = ShirtColors[Mathf.Abs(seed) % ShirtColors.Length];
            Color skin = SkinColors[Mathf.Abs(seed / 3) % SkinColors.Length];
            Color pants = new Color(0.20f, 0.24f, 0.42f);
            Color helmet = Mathf.Abs(seed) % 2 == 0
                ? new Color(0.93f, 0.93f, 0.92f) : paint;
            float hipY = 0.92f;
            float hipZ = -0.30f;
            b.AddTaperedBox(new Vector3(0, hipY, hipZ), new Vector2(0.38f, 0.25f),
                            new Vector3(0, hipY + 0.50f, hipZ + 0.20f),
                            new Vector2(0.43f, 0.23f), shirt);
            if (Mathf.Abs(seed) % 2 == 1)
                b.AddBox(new Vector3(0, hipY + 0.28f, hipZ - 0.22f),
                         new Vector3(0.34f, 0.44f, 0.16f),
                         new Color(0.18f, 0.20f, 0.26f));
            Vector3 head = new Vector3(0, hipY + 0.68f, hipZ + 0.26f);
            b.AddSphere(head, 0.145f, 12, 8, helmet);
            b.AddBox(head + new Vector3(0, 0.01f, 0.115f),
                     new Vector3(0.21f, 0.09f, 0.07f),
                     new Color(0.10f, 0.14f, 0.20f));
            b.AddBox(head + new Vector3(0, -0.10f, 0.06f),
                     new Vector3(0.20f, 0.08f, 0.16f), helmet * 0.92f);
            foreach (float sx in new[] { -1f, 1f })
            {
                Vector3 shoulder = new Vector3(sx * 0.22f, hipY + 0.44f, hipZ + 0.18f);
                Vector3 hand = new Vector3(sx * 0.34f, 1.12f, frontZ - 0.54f);
                Vector3 elbow = (shoulder + hand) * 0.5f +
                                new Vector3(sx * 0.07f, -0.12f, -0.02f);
                b.AddBeam(shoulder, elbow, 0.055f, shirt, 6);
                b.AddBeam(elbow, hand, 0.045f, skin, 6);
                Vector3 hip = new Vector3(sx * 0.14f, hipY, hipZ + 0.04f);
                Vector3 knee = new Vector3(sx * 0.24f, 0.66f, 0.10f);
                Vector3 foot = new Vector3(sx * 0.25f, 0.42f, -0.04f);
                b.AddBeam(hip, knee, 0.080f, pants, 6);
                b.AddBeam(knee, foot, 0.058f, pants, 6);
                b.AddBox(foot + new Vector3(0, -0.02f, 0.06f),
                         new Vector3(0.09f, 0.06f, 0.24f), DarkTrim);
            }
        }

        // ---------------- vidros ----------------

        private static Mesh GetGlassMesh(CarType type, bool urban = false,
                                         BusVariant variant =
                                             BusVariant.UrbanoArredondado)
        {
            string key = "glass6_" + type + "_" + urban + "_" + variant;
            Mesh cached;
            if (MeshCache.TryGetValue(key, out cached)) return cached;
            Dimensions d = Dims(type, variant);
            var b = new MeshBuilder();
            bool boxy = type == CarType.Van || type == CarType.Bus ||
                        type == CarType.SchoolBus;
            float halfW = d.Width * 0.5f;
            float halfL = d.Length * 0.5f;

            // Sombra de contato barata (v0.5): elipse escura com alpha
            // sumindo na borda, na mesma mesh transparente dos vidros.
            // Ancora o veiculo no chao mesmo fora do alcance da sombra
            // dinamica (90 m no Leve).
            {
                const int shadowSegs = 18;
                float rx = halfW * 1.18f, rz = halfL * 1.06f;
                var centerColor = new Color(0.02f, 0.02f, 0.03f, 0.58f);
                var rimColor = new Color(0.02f, 0.02f, 0.03f, 0.0f);
                Vector3 shadowCenter = new Vector3(0f, 0.02f, 0f);
                for (int i = 0; i < shadowSegs; i++)
                {
                    float a0 = i * Mathf.PI * 2f / shadowSegs;
                    float a1 = (i + 1) * Mathf.PI * 2f / shadowSegs;
                    Vector3 p0 = new Vector3(Mathf.Cos(a0) * rx, 0.02f,
                                             Mathf.Sin(a0) * rz);
                    Vector3 p1 = new Vector3(Mathf.Cos(a1) * rx, 0.02f,
                                             Mathf.Sin(a1) * rz);
                    b.AddTriangleShaded(shadowCenter, p1, p0,
                                        centerColor, rimColor, rimColor,
                                        Vector3.up, Vector3.up, Vector3.up,
                                        Vector2.zero, Vector2.zero,
                                        Vector2.zero);
                    // Miolo mais escuro sob a carroceria (oclusão)
                    Vector3 q0 = new Vector3(Mathf.Cos(a0) * rx * 0.80f,
                                             0.028f,
                                             Mathf.Sin(a0) * rz * 0.86f);
                    Vector3 q1 = new Vector3(Mathf.Cos(a1) * rx * 0.80f,
                                             0.028f,
                                             Mathf.Sin(a1) * rz * 0.86f);
                    var innerColor = new Color(0.02f, 0.02f, 0.03f, 0.40f);
                    var innerRim = new Color(0.02f, 0.02f, 0.03f, 0.10f);
                    b.AddTriangleShaded(new Vector3(0f, 0.028f, 0f),
                                        q1, q0, innerColor, innerRim,
                                        innerRim, Vector3.up, Vector3.up,
                                        Vector3.up, Vector2.zero,
                                        Vector2.zero, Vector2.zero);
                }
            }

            if (type == CarType.Motorcycle)
            {
                // moto nao tem vidro: a mesh e so a sombra de contato
            }
            else if (!boxy)
            {
                float frontZ = d.CabinZ + d.CabinLength * 0.5f;
                float rearZ = d.CabinZ - d.CabinLength * 0.5f;
                float roofFrontZ = d.CabinZ + d.CabinLength * 0.30f;
                float roofRearZ = RoofRearZ(type, d);
                float yBot = d.BeltY + 0.02f;
                float yTop = d.RoofY - 0.07f;
                b.AddQuad(new Vector3(-halfW * 0.86f, yBot, frontZ),
                          new Vector3(halfW * 0.86f, yBot, frontZ),
                          new Vector3(halfW * 0.78f, yTop, roofFrontZ),
                          new Vector3(-halfW * 0.78f, yTop, roofFrontZ),
                          GlassColor, Vector3.forward);
                // Faixa degradê no topo do para-brisa (insulfilm)
                float bandY = Mathf.Lerp(yBot, yTop, 0.78f);
                float bandZ = Mathf.Lerp(frontZ, roofFrontZ, 0.78f);
                var bandColor = new Color(0.05f, 0.10f, 0.17f, 0.80f);
                b.AddQuad(new Vector3(-halfW * 0.795f, bandY, bandZ + 0.006f),
                          new Vector3(halfW * 0.795f, bandY, bandZ + 0.006f),
                          new Vector3(halfW * 0.78f, yTop, roofFrontZ + 0.006f),
                          new Vector3(-halfW * 0.78f, yTop, roofFrontZ + 0.006f),
                          bandColor, Vector3.forward);
                b.AddQuad(new Vector3(halfW * 0.84f, yBot, rearZ),
                          new Vector3(-halfW * 0.84f, yBot, rearZ),
                          new Vector3(-halfW * 0.76f, yTop, roofRearZ),
                          new Vector3(halfW * 0.76f, yTop, roofRearZ),
                          GlassColor, Vector3.back);
                foreach (float sx in new[] { -1f, 1f })
                {
                    float xBot = sx * halfW * 0.885f;
                    float xTop = sx * halfW * 0.815f;
                    float midZ = d.CabinZ - d.CabinLength * 0.02f;
                    Vector3 n = new Vector3(sx, 0, 0);
                    b.AddQuad(new Vector3(xBot, yBot, frontZ - 0.06f),
                              new Vector3(xBot, yBot, midZ + 0.05f),
                              new Vector3(xTop, yTop, midZ + 0.05f),
                              new Vector3(xTop, yTop, roofFrontZ + 0.03f),
                              GlassColor, n);
                    // Janela traseira (na picape, a da cabine dupla)
                    b.AddQuad(new Vector3(xBot, yBot, midZ - 0.05f),
                              new Vector3(xBot, yBot, rearZ + 0.08f),
                              new Vector3(xTop, yTop, roofRearZ - 0.02f),
                              new Vector3(xTop, yTop, midZ - 0.05f),
                              GlassColor, n);
                }
            }
            else
            {
                bool school = type == CarType.SchoolBus;
                float windowBottom, windowTop;
                int windowCount;
                WindowBand(type, variant, d, out windowBottom,
                           out windowTop, out windowCount);
                float glassY = (windowBottom + windowTop) * 0.5f;
                float glassH = windowTop - windowBottom;
                if (type == CarType.Van)
                {
                    b.AddBox(new Vector3(0, glassY, halfL - 0.02f),
                             new Vector3(d.Width * 0.88f, glassH, 0.025f), GlassColor);
                }
                else
                {
                    // Para-brisa bipartido; no inclinado e no
                    // arredondado o topo recua (frente tombada/curva),
                    // no escolar e no compacto ele é quase reto.
                    float topRecess = variant == BusVariant.UrbanoInclinado
                        ? 0.36f : variant == BusVariant.UrbanoArredondado
                        ? 0.20f : 0.04f;
                    foreach (float sx in new[] { -1f, 1f })
                    {
                        float x0 = sx < 0 ? -halfW * 0.88f : halfW * 0.04f;
                        float x1 = sx < 0 ? -halfW * 0.04f : halfW * 0.88f;
                        b.AddQuad(
                            new Vector3(x0, windowBottom, halfL - 0.02f),
                            new Vector3(x1, windowBottom, halfL - 0.02f),
                            new Vector3(x1, windowTop,
                                        halfL - 0.02f - topRecess),
                            new Vector3(x0, windowTop,
                                        halfL - 0.02f - topRecess),
                            GlassColor, Vector3.forward);
                    }
                }
                b.AddBox(new Vector3(0, glassY, -halfL + 0.02f),
                         new Vector3(d.Width * 0.80f, glassH * 0.9f, 0.025f),
                         GlassColor);
                int windows = windowCount;
                float winSpan = d.CabinLength * 0.92f;
                float winStep = winSpan / windows;
                foreach (float sx in new[] { -1f, 1f })
                    for (int i = 0; i < windows; i++)
                    {
                        float z = d.CabinZ - winSpan * 0.5f + (i + 0.5f) * winStep;
                        if (school && sx > 0 && z > halfL - 1.95f)
                            continue; // lugar da porta
                        if (urban && sx > 0 &&
                            z > DoorCenterZ(d) - 0.85f)
                            continue; // lugar da porta dupla
                        b.AddBox(new Vector3(sx * (halfW - 0.015f), glassY, z),
                                 new Vector3(0.025f, glassH, winStep - 0.16f),
                                 GlassColor);
                    }
            }
            Mesh mesh = b.Finish()[0];
            MeshCache[key] = mesh;
            return mesh;
        }

        // ---------------- rodas ----------------

        private static Mesh GetWheelMesh(float radius, float width,
                                         int style = 0)
        {
            string key = "wheel5_" + radius.ToString("F2") + "_" +
                         width.ToString("F2") + "_" + style;
            Mesh cached;
            if (MeshCache.TryGetValue(key, out cached)) return cached;

            var b = new MeshBuilder();
            const int segments = 36;
            for (int i = 0; i < segments; i++)
            {
                float a0 = i * Mathf.PI * 2f / segments;
                float a1 = (i + 1) * Mathf.PI * 2f / segments;
                float rOut = radius * (i % 2 == 0 ? 1.0f : 0.985f);
                Color tread = i % 2 == 0 ? Tire : Tire * 1.35f;
                Vector3 n = new Vector3(0, Mathf.Cos((a0 + a1) / 2f),
                                        Mathf.Sin((a0 + a1) / 2f));
                b.AddQuad(new Vector3(-width / 2, Mathf.Cos(a0) * rOut, Mathf.Sin(a0) * rOut),
                          new Vector3(width / 2, Mathf.Cos(a0) * rOut, Mathf.Sin(a0) * rOut),
                          new Vector3(width / 2, Mathf.Cos(a1) * rOut, Mathf.Sin(a1) * rOut),
                          new Vector3(-width / 2, Mathf.Cos(a1) * rOut, Mathf.Sin(a1) * rOut),
                          tread, n);
                foreach (float sx in new[] { -1f, 1f })
                {
                    float x = sx * width / 2f;
                    float rIn = radius * 0.60f;
                    b.AddQuad(new Vector3(x, Mathf.Cos(a0) * rIn, Mathf.Sin(a0) * rIn),
                              new Vector3(x, Mathf.Cos(a1) * rIn, Mathf.Sin(a1) * rIn),
                              new Vector3(x, Mathf.Cos(a1) * rOut, Mathf.Sin(a1) * rOut),
                              new Vector3(x, Mathf.Cos(a0) * rOut, Mathf.Sin(a0) * rOut),
                              Tire * 1.12f, new Vector3(sx, 0, 0));
                }
            }
            foreach (float sx in new[] { -1f, 1f })
            {
                float x = sx * (width / 2f + 0.004f);
                b.AddDisc(new Vector3(x - sx * 0.012f, 0, 0),
                          Vector3.forward, Vector3.up, radius * 0.42f, 24,
                          new Color(0.55f, 0.56f, 0.58f));
                Vector3 center = new Vector3(x, 0, 0);
                if (style == 1 || style == 3)
                {
                    // Roda de aço com calota (hatch popular, van,
                    // ônibus): disco cheio + furos de ventilação.
                    b.AddDisc(center, Vector3.forward, Vector3.up,
                              radius * 0.58f, 24,
                              style == 3 ? Hubcap * 0.90f
                                         : new Color(0.62f, 0.63f, 0.65f));
                    for (int s = 0; s < 8; s++)
                    {
                        float a = s * Mathf.PI * 2f / 8f + 0.2f;
                        b.AddDisc(new Vector3(
                                      x + sx * 0.006f,
                                      Mathf.Cos(a) * radius * 0.40f,
                                      Mathf.Sin(a) * radius * 0.40f),
                                  Vector3.forward, Vector3.up,
                                  radius * 0.075f, 8, DarkTrim);
                    }
                }
                else
                {
                    // Liga leve: 5 raios (sedã/SUV/moto) ou 6 raios
                    // robustos (picape cabine dupla).
                    int spokes = style == 2 ? 6 : 5;
                    for (int s = 0; s < spokes; s++)
                    {
                        float a = s * Mathf.PI * 2f / spokes;
                        Vector3 rim = new Vector3(x, Mathf.Cos(a) * radius * 0.56f,
                                                  Mathf.Sin(a) * radius * 0.56f);
                        b.AddBeam(center, rim,
                                  radius * (style == 2 ? 0.13f : 0.11f),
                                  Hubcap, 6);
                    }
                }
                for (int i = 0; i < segments; i++)
                {
                    float a0 = i * Mathf.PI * 2f / segments;
                    float a1 = (i + 1) * Mathf.PI * 2f / segments;
                    b.AddBeam(new Vector3(x, Mathf.Cos(a0) * radius * 0.58f,
                                          Mathf.Sin(a0) * radius * 0.58f),
                              new Vector3(x, Mathf.Cos(a1) * radius * 0.58f,
                                          Mathf.Sin(a1) * radius * 0.58f),
                              radius * 0.055f, Hubcap, 5);
                }
                b.AddSphere(center, radius * 0.17f, 16, 10, Hubcap * 0.92f);
                for (int s = 0; s < 4; s++)
                {
                    float a = s * Mathf.PI * 0.5f + 0.4f;
                    b.AddSphere(new Vector3(x + sx * 0.012f,
                                            Mathf.Cos(a) * radius * 0.11f,
                                            Mathf.Sin(a) * radius * 0.11f),
                                radius * 0.045f, 6, 4, DarkTrim);
                }
                // Anel da parede lateral do pneu + tampa central
                // cromada + bico de válvula
                for (int i = 0; i < segments; i++)
                {
                    float a0 = i * Mathf.PI * 2f / segments;
                    float a1 = (i + 1) * Mathf.PI * 2f / segments;
                    b.AddBeam(new Vector3(x, Mathf.Cos(a0) * radius * 0.80f,
                                          Mathf.Sin(a0) * radius * 0.80f),
                              new Vector3(x, Mathf.Cos(a1) * radius * 0.80f,
                                          Mathf.Sin(a1) * radius * 0.80f),
                              radius * 0.035f, Tire * 1.55f, 5);
                }
                b.AddDisc(new Vector3(x + sx * 0.016f, 0, 0),
                          Vector3.forward, Vector3.up, radius * 0.10f, 12,
                          Chrome);
                // Miolo do emblema genérico na calota (sem marca)
                b.AddDisc(new Vector3(x + sx * 0.020f, 0, 0),
                          Vector3.forward, Vector3.up, radius * 0.05f, 10,
                          new Color(0.05f, 0.22f, 0.48f));
                b.AddBeam(new Vector3(x, radius * 0.60f, 0),
                          new Vector3(x + sx * 0.03f, radius * 0.66f, 0),
                          radius * 0.025f, DarkTrim, 5);
            }
            // Sulcos circunferenciais da banda de rodagem + pinça
            // de freio vermelha atrás dos raios
            foreach (float gx in new[] { -0.24f, 0f, 0.24f })
                for (int i = 0; i < segments; i++)
                {
                    float a0 = i * Mathf.PI * 2f / segments;
                    float a1 = (i + 1) * Mathf.PI * 2f / segments;
                    b.AddBeam(new Vector3(gx * width,
                                          Mathf.Cos(a0) * radius * 0.995f,
                                          Mathf.Sin(a0) * radius * 0.995f),
                              new Vector3(gx * width,
                                          Mathf.Cos(a1) * radius * 0.995f,
                                          Mathf.Sin(a1) * radius * 0.995f),
                              radius * 0.028f, Tire * 0.55f, 5);
                }
            if (style == 0 || style == 2) // pinça só atrás da liga leve
                foreach (float sx in new[] { -1f, 1f })
                    b.AddBox(new Vector3(sx * width * 0.30f, radius * 0.30f,
                                         -radius * 0.34f),
                             new Vector3(width * 0.34f, radius * 0.30f,
                                         radius * 0.20f),
                             new Color(0.72f, 0.10f, 0.09f));
            Mesh mesh = b.Finish()[0];
            MeshCache[key] = mesh;
            return mesh;
        }

        // ---------------- letreiro do ônibus escolar ----------------
        // Texto desenhado em código com fonte bitmap 5x7 própria
        // (determinística, sem depender de fonte do Unity em runtime).
        // Sem brasão/logo oficial: só o nome da prefeitura e ESCOLAR.

        private static Material GetSchoolSignMaterial(string cityName)
        {
            string key = "school_sign_" + cityName;
            Material cached;
            if (TextMaterialCache.TryGetValue(key, out cached)) return cached;
            var mat = new Material(MaterialFactory.Plain);
            mat.name = "Gemeo_LetreiroEscolar_" + cityName;
            if (mat.HasProperty("_MainTex"))
                mat.SetTexture("_MainTex", MakeSchoolSignTexture(cityName));
            if (mat.HasProperty("_Color")) mat.SetColor("_Color", Color.white);
            TextMaterialCache[key] = mat;
            return mat;
        }

        private static Mesh GetSchoolSignMesh(string cityName,
                                              BusVariant variant)
        {
            string key = "school_sign_mesh_" + cityName + "_" + variant;
            Mesh cached;
            if (MeshCache.TryGetValue(key, out cached)) return cached;
            Dimensions d = Dims(CarType.SchoolBus, variant);
            float halfW = d.Width * 0.5f;
            float halfL = d.Length * 0.5f;
            var b = new MeshBuilder();
            Color white = Color.white;
            float panelY = 1.26f, panelH = 0.92f,
                  panelLen = d.Length * 0.70f, panelZ = -0.35f;
            // lado direito (+X): leitura da frente para trás
            b.AddQuadUv(new Vector3(halfW + 0.012f, panelY - panelH / 2, panelZ + panelLen / 2),
                        new Vector3(halfW + 0.012f, panelY - panelH / 2, panelZ - panelLen / 2),
                        new Vector3(halfW + 0.012f, panelY + panelH / 2, panelZ - panelLen / 2),
                        new Vector3(halfW + 0.012f, panelY + panelH / 2, panelZ + panelLen / 2),
                        white, Vector3.right,
                        new Vector2(0f, 0f), new Vector2(1f, 0f),
                        new Vector2(1f, 1f), new Vector2(0f, 1f));
            // lado esquerdo (-X): leitura de trás para a frente
            b.AddQuadUv(new Vector3(-halfW - 0.012f, panelY - panelH / 2, panelZ - panelLen / 2),
                        new Vector3(-halfW - 0.012f, panelY - panelH / 2, panelZ + panelLen / 2),
                        new Vector3(-halfW - 0.012f, panelY + panelH / 2, panelZ + panelLen / 2),
                        new Vector3(-halfW - 0.012f, panelY + panelH / 2, panelZ - panelLen / 2),
                        white, Vector3.left,
                        new Vector2(0f, 0f), new Vector2(1f, 0f),
                        new Vector2(1f, 1f), new Vector2(0f, 1f));
            // "ESCOLAR" na frente e atrás: recorte da 2ª linha da textura
            var uvBL = new Vector2(0.34f, 0.075f);
            var uvBR = new Vector2(0.66f, 0.075f);
            var uvTR = new Vector2(0.66f, 0.575f);
            var uvTL = new Vector2(0.34f, 0.575f);
            float frontSignY = d.RoofY - 0.26f;
            b.AddQuadUv(new Vector3(-0.72f, frontSignY - 0.15f, halfL + 0.012f),
                        new Vector3(0.72f, frontSignY - 0.15f, halfL + 0.012f),
                        new Vector3(0.72f, frontSignY + 0.15f, halfL + 0.012f),
                        new Vector3(-0.72f, frontSignY + 0.15f, halfL + 0.012f),
                        white, Vector3.forward, uvBL, uvBR, uvTR, uvTL);
            b.AddQuadUv(new Vector3(0.72f, 1.42f, -halfL - 0.012f),
                        new Vector3(-0.72f, 1.42f, -halfL - 0.012f),
                        new Vector3(-0.72f, 1.72f, -halfL - 0.012f),
                        new Vector3(0.72f, 1.72f, -halfL - 0.012f),
                        white, Vector3.back, uvBL, uvBR, uvTR, uvTL);
            Mesh mesh = b.Finish()[0];
            MeshCache[key] = mesh;
            return mesh;
        }

        private static Texture2D MakeSchoolSignTexture(string cityName)
        {
            const int W = 1024, H = 160; // proporção do painel lateral
            var tex = new Texture2D(W, H, TextureFormat.RGBA32, true);
            var pixels = new Color[W * H];
            Color bg = SchoolYellow;
            Color ink = new Color(0.08f, 0.08f, 0.09f);
            for (int i = 0; i < pixels.Length; i++) pixels[i] = bg;
            FillRect(pixels, W, H, 0, 0, W, 10, ink);
            FillRect(pixels, W, H, 0, H - 10, W, 10, ink);
            string line1 = "PREFEITURA DE " + cityName.ToUpperInvariant();
            DrawBitmapText(pixels, W, H, line1, W / 2, 12, 5, ink);
            DrawBitmapText(pixels, W, H, "ESCOLAR", W / 2, 68, 8, ink);
            tex.SetPixels(pixels);
            tex.Apply(true);
            tex.wrapMode = TextureWrapMode.Clamp;
            tex.anisoLevel = 4;
            return tex;
        }

        // ---------------- letreiros do ônibus urbano ----------------
        // Mesma fonte bitmap 5x7 do escolar (ela não tem o caractere
        // de bolinha, por isso a linha usa hífen): painel escuro com
        // letras âmbar, igual a letreiro eletrônico de verdade. Uma
        // textura só (frente em cima, lateral embaixo) e uma mesh só
        // com frente, laterais e traseira = 1 draw call.

        private static Material GetUrbanSignMaterial(string cityName)
        {
            string key = "urban_sign_" + cityName;
            Material cached;
            if (TextMaterialCache.TryGetValue(key, out cached)) return cached;
            var mat = new Material(MaterialFactory.Plain);
            mat.name = "Gemeo_LetreiroUrbano_" + cityName;
            if (mat.HasProperty("_MainTex"))
                mat.SetTexture("_MainTex", MakeUrbanSignTexture(cityName));
            if (mat.HasProperty("_Color")) mat.SetColor("_Color", Color.white);
            TextMaterialCache[key] = mat;
            return mat;
        }

        private static Mesh GetUrbanSignMesh(string cityName,
                                             BusVariant variant)
        {
            string key = "urban_sign_mesh_" + cityName + "_" + variant;
            Mesh cached;
            if (MeshCache.TryGetValue(key, out cached)) return cached;
            Dimensions d = Dims(CarType.Bus, variant);
            float halfW = d.Width * 0.5f;
            float halfL = d.Length * 0.5f;
            var b = new MeshBuilder();
            Color white = Color.white;
            // Faixas da textura (1024x352): destino v 0,449..1,
            // linha lateral v 0..0,449.
            const float bandV = 158f / 352f;
            // Destino frontal, acima do para-brisa grande
            float frontY = d.RoofY - 0.24f;
            float frontSignHalf = d.Width * 0.39f;
            b.AddQuadUv(new Vector3(-frontSignHalf, frontY - 0.18f, halfL + 0.035f),
                        new Vector3(frontSignHalf, frontY - 0.18f, halfL + 0.035f),
                        new Vector3(frontSignHalf, frontY + 0.18f, halfL + 0.035f),
                        new Vector3(-frontSignHalf, frontY + 0.18f, halfL + 0.035f),
                        white, Vector3.forward,
                        new Vector2(0f, bandV), new Vector2(1f, bandV),
                        new Vector2(1f, 1f), new Vector2(0f, 1f));
            // Traseira: recorte central da faixa do destino
            float rearY = d.RoofY - 0.20f;
            b.AddQuadUv(new Vector3(0.60f, rearY - 0.15f, -halfL - 0.022f),
                        new Vector3(-0.60f, rearY - 0.15f, -halfL - 0.022f),
                        new Vector3(-0.60f, rearY + 0.15f, -halfL - 0.022f),
                        new Vector3(0.60f, rearY + 0.15f, -halfL - 0.022f),
                        white, Vector3.back,
                        new Vector2(0.18f, bandV), new Vector2(0.82f, bandV),
                        new Vector2(0.82f, 1f), new Vector2(0.18f, 1f));
            // Laterais da linha, logo atrás da porta (direita) e no
            // mesmo lugar do outro lado; leitura como a do escolar.
            float sideY = 1.52f, sideH = 0.34f, sideLen = 2.20f,
                  sideZ = DoorCenterZ(d) - 1.85f;
            b.AddQuadUv(new Vector3(halfW + 0.012f, sideY - sideH / 2, sideZ + sideLen / 2),
                        new Vector3(halfW + 0.012f, sideY - sideH / 2, sideZ - sideLen / 2),
                        new Vector3(halfW + 0.012f, sideY + sideH / 2, sideZ - sideLen / 2),
                        new Vector3(halfW + 0.012f, sideY + sideH / 2, sideZ + sideLen / 2),
                        white, Vector3.right,
                        new Vector2(0f, 0f), new Vector2(1f, 0f),
                        new Vector2(1f, bandV), new Vector2(0f, bandV));
            b.AddQuadUv(new Vector3(-halfW - 0.012f, sideY - sideH / 2, sideZ - sideLen / 2),
                        new Vector3(-halfW - 0.012f, sideY - sideH / 2, sideZ + sideLen / 2),
                        new Vector3(-halfW - 0.012f, sideY + sideH / 2, sideZ + sideLen / 2),
                        new Vector3(-halfW - 0.012f, sideY + sideH / 2, sideZ - sideLen / 2),
                        white, Vector3.left,
                        new Vector2(0f, 0f), new Vector2(1f, 0f),
                        new Vector2(1f, bandV), new Vector2(0f, bandV));
            Mesh mesh = b.Finish()[0];
            MeshCache[key] = mesh;
            return mesh;
        }

        /// <summary>Maior escala da fonte bitmap que cabe na faixa
        /// (largura e altura, contando acento e cedilha).</summary>
        private static int FitSignScale(string text, int bandHeight)
        {
            int byWidth = (int)(1024f * 0.92f / (Mathf.Max(1, text.Length) * 6f));
            int byHeight = (bandHeight - 12) / 11; // folga da moldura
            int scale = Mathf.Min(byWidth, byHeight);
            return scale < 6 ? 6 : scale > 18 ? 18 : scale;
        }

        private static Texture2D MakeUrbanSignTexture(string cityName)
        {
            const int W = 1024, H = 352;
            const int frontBandH = 194; // faixa do destino (topo)
            var tex = new Texture2D(W, H, TextureFormat.RGBA32, true);
            var pixels = new Color[W * H];
            Color bg = new Color(0.05f, 0.04f, 0.03f); // painel apagado
            Color ink = new Color(1.00f, 0.62f, 0.08f); // LED âmbar
            Color frame = new Color(0.22f, 0.22f, 0.24f);
            for (int i = 0; i < pixels.Length; i++) pixels[i] = bg;
            // moldura fina nas duas faixas
            FillRect(pixels, W, H, 0, 0, W, 6, frame);
            FillRect(pixels, W, H, 0, frontBandH - 6, W, 6, frame);
            FillRect(pixels, W, H, 0, frontBandH, W, 6, frame);
            FillRect(pixels, W, H, 0, H - 6, W, 6, frame);

            // Destino: nome da cidade em maiúsculas, com o número da
            // linha numa caixinha à esquerda quando o nome é curto.
            string dest = cityName.ToUpperInvariant();
            int destScale = FitSignScale(dest, frontBandH);
            int destTop = (frontBandH - 11 * destScale) / 2;
            int destCenterX = W / 2;
            if (dest.Length <= 8)
            {
                destCenterX = W / 2 + 60;
                FillRect(pixels, W, H, 20, 30, 140, frontBandH - 60, frame);
                FillRect(pixels, W, H, 28, 38, 124, frontBandH - 76, bg);
                DrawBitmapText(pixels, W, H, "01", 90,
                               (frontBandH - 11 * 10) / 2, 10, ink);
            }
            DrawBitmapText(pixels, W, H, dest, destCenterX, destTop,
                           destScale, ink);

            // Lateral: a linha do ônibus do Vale
            const string line = "VALE - CENTRO";
            int sideBandH = H - frontBandH;
            int lineScale = FitSignScale(line, sideBandH);
            DrawBitmapText(pixels, W, H, line, W / 2,
                           frontBandH + (sideBandH - 11 * lineScale) / 2,
                           lineScale, ink);
            tex.SetPixels(pixels);
            tex.Apply(true);
            tex.wrapMode = TextureWrapMode.Clamp;
            tex.anisoLevel = 4;
            return tex;
        }

        // Coordenadas "de cima para baixo" convertidas para a Texture2D
        // (y=0 embaixo).
        private static void FillRect(Color[] pixels, int w, int h,
                                     int x, int topY, int rw, int rh, Color c)
        {
            for (int yy = 0; yy < rh; yy++)
                for (int xx = 0; xx < rw; xx++)
                {
                    int px = x + xx;
                    int py = h - 1 - (topY + yy);
                    if (px >= 0 && px < w && py >= 0 && py < h)
                        pixels[py * w + px] = c;
                }
        }

        private static void DrawBitmapText(Color[] pixels, int w, int h,
            string text, int centerX, int topY, int scale, Color ink)
        {
            int cellW = 6 * scale;
            int totalW = text.Length * cellW - scale;
            int startX = centerX - totalW / 2;
            for (int i = 0; i < text.Length; i++)
            {
                char baseChar;
                int accent; // 0 nenhum, 1 agudo, 2 til, 3 circunflexo, 4 cedilha, 5 grave
                StripAccent(text[i], out baseChar, out accent);
                string[] glyph = Glyph(baseChar);
                int gx = startX + i * cellW;
                int gy = topY + 2 * scale; // espaço do acento acima
                if (glyph != null)
                    for (int row = 0; row < 7; row++)
                        for (int col = 0; col < 5; col++)
                            if (glyph[row][col] == '1')
                                FillRect(pixels, w, h, gx + col * scale,
                                         gy + row * scale, scale, scale, ink);
                if (accent == 1) // agudo
                    for (int k = 0; k < 3; k++)
                        FillRect(pixels, w, h, gx + (2 + k) * scale,
                                 topY + (1 - k / 2) * scale, scale, scale, ink);
                else if (accent == 2 || accent == 3) // til / circunflexo
                {
                    FillRect(pixels, w, h, gx + scale, topY + scale, scale, scale, ink);
                    FillRect(pixels, w, h, gx + 2 * scale, topY, scale, scale, ink);
                    FillRect(pixels, w, h, gx + 3 * scale, topY + scale, scale, scale, ink);
                }
                else if (accent == 5) // grave
                    for (int k = 0; k < 3; k++)
                        FillRect(pixels, w, h, gx + (3 - k) * scale,
                                 topY + (1 - k / 2) * scale, scale, scale, ink);
                else if (accent == 4) // cedilha (abaixo)
                {
                    FillRect(pixels, w, h, gx + 2 * scale, gy + 7 * scale,
                             scale, scale, ink);
                    FillRect(pixels, w, h, gx + scale, gy + 8 * scale,
                             2 * scale, scale, ink);
                }
            }
        }

        private static void StripAccent(char c, out char baseChar, out int accent)
        {
            accent = 0;
            baseChar = c;
            switch (c)
            {
                case 'Á': case 'É': case 'Í': case 'Ó': case 'Ú':
                    accent = 1; break;
                case 'Ã': case 'Õ': accent = 2; break;
                case 'Â': case 'Ê': case 'Ô': accent = 3; break;
                case 'Ç': accent = 4; break;
                case 'À': accent = 5; break;
                default: return;
            }
            const string accented = "ÁÉÍÓÚÃÕÂÊÔÇÀ";
            const string plain = "AEIOUAOAEOCA";
            int idx = accented.IndexOf(c);
            if (idx >= 0) baseChar = plain[idx];
        }

        private static Dictionary<char, string[]> _glyphs;

        private static string[] Glyph(char c)
        {
            if (_glyphs == null)
            {
                _glyphs = new Dictionary<char, string[]>();
                AddGlyph('A', "01110/10001/10001/11111/10001/10001/10001");
                AddGlyph('B', "11110/10001/10001/11110/10001/10001/11110");
                AddGlyph('C', "01110/10001/10000/10000/10000/10001/01110");
                AddGlyph('D', "11100/10010/10001/10001/10001/10010/11100");
                AddGlyph('E', "11111/10000/10000/11110/10000/10000/11111");
                AddGlyph('F', "11111/10000/10000/11110/10000/10000/10000");
                AddGlyph('G', "01110/10001/10000/10111/10001/10001/01111");
                AddGlyph('H', "10001/10001/10001/11111/10001/10001/10001");
                AddGlyph('I', "01110/00100/00100/00100/00100/00100/01110");
                AddGlyph('J', "00111/00010/00010/00010/00010/10010/01100");
                AddGlyph('K', "10001/10010/10100/11000/10100/10010/10001");
                AddGlyph('L', "10000/10000/10000/10000/10000/10000/11111");
                AddGlyph('M', "10001/11011/10101/10101/10001/10001/10001");
                AddGlyph('N', "10001/11001/10101/10011/10001/10001/10001");
                AddGlyph('O', "01110/10001/10001/10001/10001/10001/01110");
                AddGlyph('P', "11110/10001/10001/11110/10000/10000/10000");
                AddGlyph('Q', "01110/10001/10001/10001/10101/10010/01101");
                AddGlyph('R', "11110/10001/10001/11110/10100/10010/10001");
                AddGlyph('S', "01111/10000/10000/01110/00001/00001/11110");
                AddGlyph('T', "11111/00100/00100/00100/00100/00100/00100");
                AddGlyph('U', "10001/10001/10001/10001/10001/10001/01110");
                AddGlyph('V', "10001/10001/10001/10001/10001/01010/00100");
                AddGlyph('W', "10001/10001/10001/10101/10101/11011/10001");
                AddGlyph('X', "10001/01010/00100/00100/00100/01010/10001");
                AddGlyph('Y', "10001/01010/00100/00100/00100/00100/00100");
                AddGlyph('Z', "11111/00001/00010/00100/01000/10000/11111");
                AddGlyph('0', "01110/10001/10011/10101/11001/10001/01110");
                AddGlyph('1', "00100/01100/00100/00100/00100/00100/01110");
                AddGlyph('2', "01110/10001/00001/00110/01000/10000/11111");
                AddGlyph('3', "11111/00010/00100/00010/00001/10001/01110");
                AddGlyph('4', "00010/00110/01010/10010/11111/00010/00010");
                AddGlyph('5', "11111/10000/11110/00001/00001/10001/01110");
                AddGlyph('6', "00110/01000/10000/11110/10001/10001/01110");
                AddGlyph('7', "11111/00001/00010/00100/01000/01000/01000");
                AddGlyph('8', "01110/10001/10001/01110/10001/10001/01110");
                AddGlyph('9', "01110/10001/10001/01111/00001/00010/01100");
                AddGlyph(' ', "00000/00000/00000/00000/00000/00000/00000");
                AddGlyph('-', "00000/00000/00000/01110/00000/00000/00000");
                AddGlyph('.', "00000/00000/00000/00000/00000/01100/01100");
                AddGlyph(',', "00000/00000/00000/00000/01100/00100/01000");
                AddGlyph(':', "00000/01100/01100/00000/01100/01100/00000");
                AddGlyph('/', "00001/00010/00010/00100/01000/01000/10000");
            }
            string[] glyph;
            return _glyphs.TryGetValue(c, out glyph) ? glyph : null;
        }

        private static void AddGlyph(char c, string rows)
        {
            _glyphs[c] = rows.Split('/');
        }
    }
}
