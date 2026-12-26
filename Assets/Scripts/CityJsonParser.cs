using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace GemeoDigital
{
    /// <summary>
    /// Leitura do JSON da cidade (OpenStreetMap) fora da thread
    /// principal (25/12/2026, streaming sem engasgo): o
    /// JsonUtility so roda na thread do jogo e o parse da cidade
    /// vizinha caia inteiro num frame da viagem. Este parser e
    /// C# puro (sem UnityEngine), conhece so o formato gerado
    /// para as cinco cidades e roda numa thread de fundo; o
    /// Bootstrap mantem o JsonUtility como reserva se algo vier
    /// fora do formato esperado. Mesmos dados, mesma ordem.
    /// </summary>
    public static class CityJsonParser
    {
        public static OsmCityData Parse(string json)
        {
            if (string.IsNullOrEmpty(json))
                throw new FormatException("JSON da cidade vazio");
            var reader = new Reader(json);
            OsmCityData data = reader.ReadCity();
            reader.SkipWhitespace();
            if (!reader.AtEnd)
                throw new FormatException("lixo apos o JSON da cidade");
            return data;
        }

        private class Reader
        {
            private readonly string _s;
            private int _i;

            public Reader(string s) { _s = s; }

            public bool AtEnd { get { return _i >= _s.Length; } }

            public void SkipWhitespace()
            {
                while (_i < _s.Length)
                {
                    char c = _s[_i];
                    if (c == ' ' || c == '\t' || c == '\n' || c == '\r')
                        _i++;
                    else break;
                }
            }

            private char Peek()
            {
                SkipWhitespace();
                if (_i >= _s.Length)
                    throw new FormatException("fim inesperado do JSON");
                return _s[_i];
            }

            private void Expect(char c)
            {
                if (Peek() != c)
                    throw new FormatException(
                        "esperava '" + c + "' na posicao " + _i);
                _i++;
            }

            private bool Consume(char c)
            {
                if (Peek() != c) return false;
                _i++;
                return true;
            }

            private bool ConsumeNull()
            {
                SkipWhitespace();
                if (_i + 4 <= _s.Length &&
                    _s.Substring(_i, 4) == "null")
                {
                    _i += 4;
                    return true;
                }
                return false;
            }

            public string ReadString()
            {
                Expect('"');
                var sb = new StringBuilder();
                while (true)
                {
                    if (_i >= _s.Length)
                        throw new FormatException("string sem fechar");
                    char c = _s[_i++];
                    if (c == '"') break;
                    if (c != '\\') { sb.Append(c); continue; }
                    if (_i >= _s.Length)
                        throw new FormatException("escape incompleto");
                    char e = _s[_i++];
                    switch (e)
                    {
                        case '"': sb.Append('"'); break;
                        case '\\': sb.Append('\\'); break;
                        case '/': sb.Append('/'); break;
                        case 'b': sb.Append('\b'); break;
                        case 'f': sb.Append('\f'); break;
                        case 'n': sb.Append('\n'); break;
                        case 'r': sb.Append('\r'); break;
                        case 't': sb.Append('\t'); break;
                        case 'u':
                            if (_i + 4 > _s.Length)
                                throw new FormatException(
                                    "escape \\u incompleto");
                            int code = int.Parse(
                                _s.Substring(_i, 4),
                                NumberStyles.HexNumber,
                                CultureInfo.InvariantCulture);
                            _i += 4;
                            sb.Append((char)code);
                            break;
                        default:
                            throw new FormatException(
                                "escape invalido: \\" + e);
                    }
                }
                return sb.ToString();
            }

            public double ReadNumber()
            {
                SkipWhitespace();
                int start = _i;
                while (_i < _s.Length)
                {
                    char c = _s[_i];
                    if ((c >= '0' && c <= '9') || c == '-' || c == '+' ||
                        c == '.' || c == 'e' || c == 'E')
                        _i++;
                    else break;
                }
                if (_i == start)
                    throw new FormatException(
                        "numero esperado na posicao " + _i);
                return double.Parse(_s.Substring(start, _i - start),
                                    NumberStyles.Float,
                                    CultureInfo.InvariantCulture);
            }

            private double[] ReadNumberArray()
            {
                if (ConsumeNull()) return null;
                Expect('[');
                var values = new List<double>();
                if (!Consume(']'))
                {
                    while (true)
                    {
                        values.Add(ReadNumber());
                        if (Consume(']')) break;
                        Expect(',');
                    }
                }
                return values.ToArray();
            }

            private void SkipValue()
            {
                char c = Peek();
                if (c == '"') { ReadString(); return; }
                if (c == '{')
                {
                    _i++;
                    if (Consume('}')) return;
                    while (true)
                    {
                        ReadString();
                        Expect(':');
                        SkipValue();
                        if (Consume('}')) return;
                        Expect(',');
                    }
                }
                if (c == '[')
                {
                    _i++;
                    if (Consume(']')) return;
                    while (true)
                    {
                        SkipValue();
                        if (Consume(']')) return;
                        Expect(',');
                    }
                }
                if (ConsumeNull()) return;
                SkipWhitespace();
                int start = _i;
                while (_i < _s.Length &&
                       ",}] \t\n\r".IndexOf(_s[_i]) < 0)
                    _i++;
                if (_i == start)
                    throw new FormatException(
                        "valor invalido na posicao " + _i);
            }

            // Le um objeto chamando onField(chave) para cada campo;
            // onField devolve true se consumiu o valor.
            private void ReadObject(Func<string, bool> onField)
            {
                Expect('{');
                if (Consume('}')) return;
                while (true)
                {
                    string key = ReadString();
                    Expect(':');
                    if (!onField(key)) SkipValue();
                    if (Consume('}')) return;
                    Expect(',');
                }
            }

            private OsmRoad ReadRoad()
            {
                var road = new OsmRoad();
                ReadObject(delegate (string key)
                {
                    switch (key)
                    {
                        case "name":
                            road.name = ConsumeNull()
                                ? null : ReadString();
                            return true;
                        case "type":
                            road.type = ConsumeNull()
                                ? null : ReadString();
                            return true;
                        case "pts":
                            road.pts = ReadNumberArray();
                            return true;
                        default:
                            return false;
                    }
                });
                return road;
            }

            private OsmBuilding ReadBuilding()
            {
                var building = new OsmBuilding();
                ReadObject(delegate (string key)
                {
                    switch (key)
                    {
                        case "name":
                            building.name = ConsumeNull()
                                ? null : ReadString();
                            return true;
                        case "levels":
                            building.levels = ConsumeNull()
                                ? 0.0 : ReadNumber();
                            return true;
                        case "height":
                            building.height = ConsumeNull()
                                ? 0.0 : ReadNumber();
                            return true;
                        case "pts":
                            building.pts = ReadNumberArray();
                            return true;
                        default:
                            return false;
                    }
                });
                return building;
            }

            private OsmPoi ReadPoi()
            {
                var poi = new OsmPoi();
                ReadObject(delegate (string key)
                {
                    switch (key)
                    {
                        case "name":
                            poi.name = ConsumeNull()
                                ? null : ReadString();
                            return true;
                        case "kind":
                            poi.kind = ConsumeNull()
                                ? null : ReadString();
                            return true;
                        case "lat":
                            poi.lat = ConsumeNull()
                                ? 0.0 : ReadNumber();
                            return true;
                        case "lon":
                            poi.lon = ConsumeNull()
                                ? 0.0 : ReadNumber();
                            return true;
                        default:
                            return false;
                    }
                });
                return poi;
            }

            private List<T> ReadList<T>(Func<T> readItem)
            {
                if (ConsumeNull()) return null;
                Expect('[');
                var list = new List<T>();
                if (!Consume(']'))
                {
                    while (true)
                    {
                        list.Add(readItem());
                        if (Consume(']')) break;
                        Expect(',');
                    }
                }
                return list;
            }

            public OsmCityData ReadCity()
            {
                var data = new OsmCityData();
                ReadObject(delegate (string key)
                {
                    switch (key)
                    {
                        case "city":
                            data.city = ConsumeNull()
                                ? null : ReadString();
                            return true;
                        case "slug":
                            data.slug = ConsumeNull()
                                ? null : ReadString();
                            return true;
                        case "centerLat":
                            data.centerLat = ConsumeNull()
                                ? 0.0 : ReadNumber();
                            return true;
                        case "centerLon":
                            data.centerLon = ConsumeNull()
                                ? 0.0 : ReadNumber();
                            return true;
                        case "attribution":
                            data.attribution = ConsumeNull()
                                ? null : ReadString();
                            return true;
                        case "roads":
                            data.roads = ReadList<OsmRoad>(ReadRoad);
                            return true;
                        case "buildings":
                            data.buildings =
                                ReadList<OsmBuilding>(ReadBuilding);
                            return true;
                        case "water":
                            data.water = ReadList<OsmRoad>(ReadRoad);
                            return true;
                        case "pois":
                            data.pois = ReadList<OsmPoi>(ReadPoi);
                            return true;
                        default:
                            return false;
                    }
                });
                return data;
            }
        }
    }
}
