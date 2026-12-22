using System.Collections.Generic;
using System.IO;
using Xunit;

namespace OmgWordsPtBr.Tests
{
    public class LetrasTests
    {
        private const string JsonExemplo = @"
{
  ""versao"": 1,
  ""pontos"": {
    ""A"": 1, ""B"": 3, ""C"": 2, ""Ç"": 3, ""E"": 1, ""I"": 1, ""O"": 1, ""U"": 1,
    ""?"": 0, ""!"": 8, ""QU"": 4, ""CH"": 4, ""NH"": 5
  },
  ""frequencias"": {
    ""DefaultFrequency"": [
      { ""letter"": ""A"", ""frequency"": 7 },
      { ""letter"": ""Ç"", ""frequency"": 1 },
      { ""letter"": ""?"", ""frequency"": 2 }
    ],
    ""LinguistFrequency"": [
      { ""letter"": ""A"", ""frequency"": 5 },
      { ""letter"": ""QU"", ""frequency"": 1 },
      { ""letter"": ""CH"", ""frequency"": 1 }
    ]
  },
  ""alfabeto"": [""A"", ""B"", ""C"", ""Ç"", ""D"", ""E"", ""I"", ""O"", ""U""],
  ""vogais"": [""A"", ""E"", ""I"", ""O"", ""U""],
  ""remover_letras"": [""K"", ""W"", ""Y""]
}";

        [Fact]
        public void CarregarDeJson_AnalisaSchemaDoContrato()
        {
            DadosLetras dados = LogicaLetras.CarregarDeJson(JsonExemplo);

            Assert.NotNull(dados);
            Assert.Equal(1, dados.Versao);
            Assert.Equal(3, LogicaLetras.ObterPontosSeguro(dados.Pontos, "Ç"));
            Assert.Equal(0, LogicaLetras.ObterPontosSeguro(dados.Pontos, "?"));
            Assert.Equal(8, LogicaLetras.ObterPontosSeguro(dados.Pontos, "!"));
            Assert.Equal(4, LogicaLetras.ObterPontosSeguro(dados.Pontos, "QU"));
            Assert.Equal(0, LogicaLetras.ObterPontosSeguro(dados.Pontos, "K"));
            Assert.Equal(0, LogicaLetras.ObterPontosSeguro(dados.Pontos, "DESCONHECIDA"));

            Assert.Equal(2, dados.Frequencias.Count);
            Assert.Equal(3, dados.Frequencias["DefaultFrequency"].Count);
            Assert.Contains("Ç", dados.Alfabeto);
            Assert.DoesNotContain("K", dados.Alfabeto);
            Assert.Equal(3, dados.RemoverLetras.Count);
        }

        [Fact]
        public void EhVogal_RespeitaListaDeVogais()
        {
            DadosLetras dados = LogicaLetras.CarregarDeJson(JsonExemplo);
            Assert.True(LogicaLetras.EhVogal("A", dados.Vogais));
            Assert.True(LogicaLetras.EhVogal("e", dados.Vogais));
            Assert.True(LogicaLetras.EhVogal("U", dados.Vogais));
            Assert.False(LogicaLetras.EhVogal("B", dados.Vogais));
            Assert.False(LogicaLetras.EhVogal("Ç", dados.Vogais));
            Assert.False(LogicaLetras.EhVogal("?", dados.Vogais));
            Assert.False(LogicaLetras.EhVogal("QU", dados.Vogais));
        }

        [Fact]
        public void ObterBigramas_ExtraiDeLinguistFrequencyAutomaticamente()
        {
            DadosLetras dados = LogicaLetras.CarregarDeJson(JsonExemplo);
            List<string> bigramas = LogicaLetras.ObterBigramas(dados);

            Assert.Equal(2, bigramas.Count);
            Assert.Contains("QU", bigramas);
            Assert.Contains("CH", bigramas);
        }

        [Theory]
        [InlineData("ç", "Ç")]
        [InlineData("Ç", "Ç")]
        [InlineData("a", "A")]
        [InlineData("á", "A")]
        [InlineData("é", "E")]
        [InlineData("k", null)]
        [InlineData("1", null)]
        [InlineData(" ", null)]
        public void MapearEntradaTeclado_MapeiaCedilhaEAcentosComFiltroDeAlfabeto(string digitado, string esperado)
        {
            DadosLetras dados = LogicaLetras.CarregarDeJson(JsonExemplo);
            HashSet<string> alfabeto = new HashSet<string>(dados.Alfabeto);

            string resultado = LogicaLetras.MapearEntradaTeclado(digitado, alfabeto);
            Assert.Equal(esperado, resultado);
        }

        [Theory]
        [InlineData("casa", true)]
        [InlineData("caça", true)]
        [InlineData("kilo", false)]
        [InlineData("wifi", false)]
        [InlineData("yoga", false)]
        public void PalavraCompativelComAlfabeto_FiltraKWYEValidaCedilha(string palavra, bool esperado)
        {
            var alfabeto = new HashSet<string>
            {
                "A","B","C","Ç","D","E","F","G","H","I","J","L","M","N","O","P","Q","R","S","T","U","V","X","Z"
            };
            Assert.Equal(esperado, LogicaLetras.PalavraCompativelComAlfabeto(palavra, alfabeto));
        }

        [Fact]
        public void FormatarListaSufixos_FormataEmPortugues()
        {
            Assert.Equal("ar, ao, es ou em", LogicaLetras.FormatarListaSufixos(new[] { "AR", "AO", "ES", "EM" }, "ou"));
            Assert.Equal("ar", LogicaLetras.FormatarListaSufixos(new[] { "AR" }, "ou"));
        }

        [Fact]
        public void DadosReais_SeLetrasJsonExistir_ValidaIntegridade()
        {
            string caminho = AuxiliarCaminhos.CaminhoDadosMod("letras.json");
            if (!File.Exists(caminho))
            {
                return;
            }

            DadosLetras dados = LogicaLetras.CarregarDeArquivo(caminho);
            Assert.NotNull(dados);
            Assert.True(dados.Pontos.Count > 20);
            Assert.True(dados.Pontos.ContainsKey("?"));
            Assert.True(dados.Pontos.ContainsKey("!"));
            Assert.True(dados.Alfabeto.Count >= 23);
            Assert.Equal(11, dados.Frequencias.Count);
            Assert.True(dados.Frequencias.ContainsKey("DefaultFrequency"));
            Assert.NotEmpty(LogicaLetras.ObterBigramas(dados));
            Assert.NotEmpty(LogicaLetras.ObterSufixosTheMask(dados));
            Assert.NotNull(dados.Tutorial);
            Assert.Equal(4, dados.Tutorial.Palavra1.Length);
            Assert.Equal(5, dados.Tutorial.Palavra2.Length);

            foreach (KeyValuePair<string, List<EntradaFrequencia>> kv in dados.Frequencias)
            {
                foreach (EntradaFrequencia entrada in kv.Value)
                {
                    Assert.True(
                        dados.Pontos.ContainsKey(entrada.Letter),
                        $"Letra '{entrada.Letter}' em frequencia '{kv.Key}' nao tem pontuacao em 'pontos'.");
                }
            }
        }
    }
}
