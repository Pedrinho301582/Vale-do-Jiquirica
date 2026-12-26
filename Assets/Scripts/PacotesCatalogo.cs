namespace GemeoDigital
{
    /// <summary>Catalogo dos pacotes de download das 5
    /// cidades (gerado por gerar_pacotes_download.py a
    /// partir da fonte 2 GB; nao editar na mao). O
    /// instalador confere tamanho e SHA-256 do zip e de
    /// cada arquivo extraido antes de considerar o pacote
    /// instalado. A URL base fica em InstaladorPacotes.
    /// </summary>
    public static class PacotesCatalogo
    {
        public class Pacote
        {
            public string Slug;
            public string Nome;
            public string ArquivoZip;
            public long BytesZip;
            public string Sha256Zip;
            public long BytesExtraido;
            public int Arquivos;
        }

        public static readonly Pacote[] Pacotes =
        {
            new Pacote { Slug = "Mutuipe", Nome = "Mutuípe",
                ArquivoZip = "ValeSimulador-V1.0.1-pacote-Mutuipe.zip",
                BytesZip = 394383097L,
                Sha256Zip = "19ca54fe297419187fefc2e1cd5e2ef3ddbe419ac10db9b2ac172db14860d7cc",
                BytesExtraido = 409471607L, Arquivos = 94 },
            new Pacote { Slug = "Amargosa", Nome = "Amargosa",
                ArquivoZip = "ValeSimulador-V1.0.1-pacote-Amargosa.zip",
                BytesZip = 385218178L,
                Sha256Zip = "df2ef06a4ed6bb47d8b38e97ee8f3ff31682cb2898898b78dbae78d872eb3dc9",
                BytesExtraido = 407003334L, Arquivos = 92 },
            new Pacote { Slug = "Jiquirica", Nome = "Jiquiriçá",
                ArquivoZip = "ValeSimulador-V1.0.1-pacote-Jiquirica.zip",
                BytesZip = 380819710L,
                Sha256Zip = "7c544b5808394efe9a4d63bde15795a3f3bb645449c6b93ff78633a5f5152813",
                BytesExtraido = 407009451L, Arquivos = 97 },
            new Pacote { Slug = "Laje", Nome = "Laje",
                ArquivoZip = "ValeSimulador-V1.0.1-pacote-Laje.zip",
                BytesZip = 379769280L,
                Sha256Zip = "2c26ca7962a37a2f14b43df8460ea40daae0f5824802a888696aa5586f761631",
                BytesExtraido = 407013752L, Arquivos = 100 },
            new Pacote { Slug = "Ubaira", Nome = "Ubaíra",
                ArquivoZip = "ValeSimulador-V1.0.1-pacote-Ubaira.zip",
                BytesZip = 377893392L,
                Sha256Zip = "fadd51fa68718432e37e55034fdc6048bc16f6af8f88acb6843314f4c3afeea7",
                BytesExtraido = 407050724L, Arquivos = 95 },
        };

        public const long TotalBytesZip = 1918083657L;
        public const long TotalBytesExtraido = 2037548868L;
    }
}
