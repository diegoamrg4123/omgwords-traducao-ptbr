using System.Linq;
using Xunit;

namespace OmgWordsPtBr.Tests
{
    public class AutoAjusteTests
    {
        [Fact]
        public void ExtrairPalavras_IgnoraTagsDeRichText()
        {
            var p = LogicaAutoAjuste.ExtrairPalavras("<color=#fff>CONTINUAR</color> <sprite=3>jogo<br>NOVO");
            Assert.Equal(new[] { "CONTINUAR", "jogo", "NOVO" }, p.ToArray());
        }

        [Fact]
        public void ExtrairPalavras_HifenicaContaComoUmaPalavraSo()
        {
            var p = LogicaAutoAjuste.ExtrairPalavras("DESIS-TIR agora");
            Assert.Equal(new[] { "DESIS-TIR", "agora" }, p.ToArray());
        }

        [Fact]
        public void Decidir_SeCabeMantemOriginal()
        {
            DecisaoAutoAjuste d = LogicaAutoAjuste.Decidir(10f, 10f, 80f, 100f, 0.6f, 1f);
            Assert.False(d.Reduziu);
            Assert.Equal(10f, d.Tamanho);
        }

        [Fact]
        public void Decidir_ReduzParaInteiroQueCabe()
        {
            // Palavra de 120 no tamanho 10; cabem 100 => alvo 8.33 => 8.
            DecisaoAutoAjuste d = LogicaAutoAjuste.Decidir(10f, 10f, 120f, 100f, 0.6f, 1f);
            Assert.True(d.Reduziu);
            Assert.Equal(8f, d.Tamanho);
            Assert.False(d.NaoCabeNoMinimo);
        }

        [Fact]
        public void Decidir_MedidaEmTamanhoJaReduzidoVoltaAoOriginalSeCouber()
        {
            // Medido a 8 (largura 80); no original 10 seria 100, que cabe em 100.
            DecisaoAutoAjuste d = LogicaAutoAjuste.Decidir(10f, 8f, 80f, 100f, 0.6f, 1f);
            Assert.Equal(10f, d.Tamanho);
            Assert.False(d.Reduziu);
        }

        [Fact]
        public void Decidir_RespeitaMinimoEAvisaQuandoNaoCabe()
        {
            DecisaoAutoAjuste d = LogicaAutoAjuste.Decidir(10f, 10f, 300f, 100f, 0.6f, 1f);
            Assert.True(d.Reduziu);
            Assert.True(d.NaoCabeNoMinimo);
            Assert.Equal(6f, d.Tamanho);
        }

        [Fact]
        public void Decidir_PassoMeioParaFontesPequenas()
        {
            Assert.Equal(0.5f, LogicaAutoAjuste.PassoPara(4f, 0f));
            Assert.Equal(1f, LogicaAutoAjuste.PassoPara(12f, 0f));
            Assert.Equal(2f, LogicaAutoAjuste.PassoPara(12f, 2f));

            DecisaoAutoAjuste d = LogicaAutoAjuste.Decidir(4f, 4f, 5f, 4f, 0.6f, 0.5f);
            Assert.Equal(3f, d.Tamanho); // alvo 3.2 => 3.0
        }

        [Fact]
        public void Decidir_NuncaAumentaNemRetornaNaoNumero()
        {
            Assert.Equal(10f, LogicaAutoAjuste.Decidir(10f, 10f, 0f, 100f, 0.6f, 1f).Tamanho);
            Assert.Equal(10f, LogicaAutoAjuste.Decidir(10f, 10f, 50f, 0f, 0.6f, 1f).Tamanho);
            Assert.Equal(10f, LogicaAutoAjuste.Decidir(10f, 10f, 50f, 100f, 0.6f, 1f).Tamanho);
        }

        [Fact]
        public void Excecoes_CasamPorTrechoSemDistinguirCaixa()
        {
            Assert.True(LogicaAutoAjuste.CorrespondeExcecao("Canvas/Menu/ResignButton/Text", "foo, resignbutton"));
            Assert.False(LogicaAutoAjuste.CorrespondeExcecao("Canvas/Menu/Play/Text", "foo, resignbutton"));
            Assert.False(LogicaAutoAjuste.CorrespondeExcecao("a/b", ""));
            Assert.False(LogicaAutoAjuste.CorrespondeExcecao("a/b", " , "));
        }
    }
}
