using System.Collections.Generic;
using Xunit;

namespace OmgWordsPtBr.Tests
{
    public class SavesTests
    {
        private static DadosLetras CriarDadosExemplo()
        {
            return new DadosLetras
            {
                Versao = 1,
                Pontos = new Dictionary<string, int>
                {
                    ["A"] = 1,
                    ["B"] = 3,
                    ["Ç"] = 3,
                    ["?"] = 0,
                    ["!"] = 8
                },
                Alfabeto = new List<string> { "A", "B", "Ç" },
                RemoverLetras = new List<string> { "K", "W", "Y" }
            };
        }

        [Fact]
        public void SanitizarPeca_PreservaPecaValidaComPontosMelhorados()
        {
            DadosLetras dados = CriarDadosExemplo();
            ResultadoSanitizacaoPeca res = LogicaSaves.SanitizarPeca("A", 12, dados, ModoPecasRemovidas.ZerarPontos);

            Assert.False(res.Alterada);
            Assert.Equal("A", res.Letra);
            Assert.Equal(12, res.Pontos);
        }

        [Fact]
        public void SanitizarPeca_ModoZerarPontos_ZeraPecasRemovidasEDesconhecidas()
        {
            DadosLetras dados = CriarDadosExemplo();

            ResultadoSanitizacaoPeca k = LogicaSaves.SanitizarPeca("K", 5, dados, ModoPecasRemovidas.ZerarPontos);
            Assert.True(k.Alterada);
            Assert.Equal("K", k.Letra);
            Assert.Equal(0, k.Pontos);

            ResultadoSanitizacaoPeca ing = LogicaSaves.SanitizarPeca("ING", 6, dados, ModoPecasRemovidas.ZerarPontos);
            Assert.True(ing.Alterada);
            Assert.Equal("ING", ing.Letra);
            Assert.Equal(0, ing.Pontos);
        }

        [Fact]
        public void SanitizarPeca_ModoConverterParaCuringa_ConverteKWYParaInterrogacao()
        {
            DadosLetras dados = CriarDadosExemplo();

            ResultadoSanitizacaoPeca w = LogicaSaves.SanitizarPeca("W", 5, dados, ModoPecasRemovidas.ConverterParaCuringa);
            Assert.True(w.Alterada);
            Assert.Equal("?", w.Letra);
            Assert.Equal(0, w.Pontos);
        }

        [Fact]
        public void SanitizarPeca_ModoManter_NaoAlteraPecaRemovida()
        {
            DadosLetras dados = CriarDadosExemplo();

            ResultadoSanitizacaoPeca y = LogicaSaves.SanitizarPeca("Y", 5, dados, ModoPecasRemovidas.Manter);
            Assert.False(y.Alterada);
            Assert.Equal("Y", y.Letra);
            Assert.Equal(5, y.Pontos);
        }

        [Theory]
        [InlineData(0f, 24, 0f)]
        [InlineData(23f, 24, 23f)]
        [InlineData(24f, 24, 0f)]
        [InlineData(25f, 24, 0f)]
        [InlineData(-1f, 24, 0f)]
        public void AjustarIndiceAlfabeto_ImpedeEstouroQuandoAlfabetoDiminui(float indice, int tamanho, float esperado)
        {
            Assert.Equal(esperado, LogicaSaves.AjustarIndiceAlfabeto(indice, tamanho));
        }
    }
}
