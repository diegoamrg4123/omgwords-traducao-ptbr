using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Threading;
using Xunit;

namespace OmgWordsPtBr.Tests
{
    public class DicionarioTests
    {
        [Theory]
        [InlineData("CASA", "casa")]
        [InlineData("caça", "caça")]
        [InlineData("CAÇA", "caça")]
        [InlineData("Cação", "caçao")]
        [InlineData("AÇÚCAR", "açucar")]
        [InlineData("coração", "coraçao")]
        [InlineData("CORAÇÃO", "coraçao")]
        [InlineData("pão", "pao")]
        [InlineData("é", "e")]
        [InlineData("Às", "as")]
        [InlineData("ümlaut", "umlaut")]
        [InlineData("  caça \r\n", "caça")]
        [InlineData("c\u0327a\u0301", "ça")]
        [InlineData("C\u0327A\u0303O", "çao")]
        public void NormalizarPalavra_RemoveAcentosEPreservaCedilha(string entrada, string esperado)
        {
            Assert.Equal(esperado, LogicaDicionario.NormalizarPalavra(entrada));
        }

        [Fact]
        public void NormalizarPalavra_IndependenteDeCultura()
        {
            CultureInfo anterior = Thread.CurrentThread.CurrentCulture;
            try
            {
                foreach (string cultura in new[] { "", "pt-BR", "en-US", "tr-TR" })
                {
                    Thread.CurrentThread.CurrentCulture = new CultureInfo(cultura);
                    Assert.Equal("caça", LogicaDicionario.NormalizarPalavra("CAÇA"));
                    Assert.Equal("inicio", LogicaDicionario.NormalizarPalavra("INÍCIO"));
                    Assert.Equal("açai", LogicaDicionario.NormalizarPalavra("AÇAÍ"));
                }
            }
            finally
            {
                Thread.CurrentThread.CurrentCulture = anterior;
            }
        }

        [Fact]
        public void CarregarDeLinhas_FiltraInvalidasEDuplicatas()
        {
            string[] linhas =
            {
                "casa",
                "CAÇA",
                "caça",
                "a",
                "",
                "   ",
                "guarda-chuva",
                "d'agua",
                "123",
                "coração",
                "coracao",
                "açúcar",
                "bola"
            };

            ResultadoCargaDicionario res = LogicaDicionario.CarregarDeLinhas(linhas);

            Assert.Equal(13, res.TotalLinhas);
            Assert.Equal(6, res.PalavrasValidas);
            Assert.Equal(6, res.LinhasIgnoradas);
            Assert.Equal(1, res.Duplicatas);

            Assert.Contains("casa", res.Palavras);
            Assert.Contains("CAÇA", res.Palavras);
            Assert.Contains("caça", res.Palavras);
            Assert.Contains("caçá", res.Palavras);
            Assert.Contains("AÇÚCAR", res.Palavras);
            Assert.Contains("coraçao", res.Palavras);
            Assert.Contains("coracao", res.Palavras);
            Assert.DoesNotContain("guarda-chuva", res.Palavras);
            Assert.DoesNotContain("a", res.Palavras);
        }

        [Fact]
        public void ComparadorPalavraPtBr_GaranteToLowerDeCedilhaEmHashSet()
        {
            ResultadoCargaDicionario res = LogicaDicionario.CarregarDeLinhas(new[] { "caça", "maça", "poço" });
            HashSet<string> dict = res.Palavras;

            Assert.Contains("CAÇA".ToLower(), dict);
            Assert.Contains("CAÇA".ToLowerInvariant(), dict);
            Assert.Contains("MAÇÃ".ToLower(), dict);
            Assert.Contains("POÇO", dict);
            Assert.DoesNotContain("caca", dict);
        }

        [Fact]
        public void DadosReais_SeWordlistExistir_CarregaSemErros()
        {
            string caminho = AuxiliarCaminhos.CaminhoDadosMod("wordlist_ptbr.txt");
            if (!File.Exists(caminho))
            {
                return;
            }

            ResultadoCargaDicionario res = LogicaDicionario.CarregarDeArquivo(caminho);
            Assert.NotNull(res);
            Assert.True(res.PalavrasValidas > 1000, $"Esperado > 1000 palavras em wordlist_ptbr.txt, encontrado {res.PalavrasValidas}.");
            Assert.Contains("casa", res.Palavras);
        }
    }
}
