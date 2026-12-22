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

        [Theory]
        [InlineData("TTipFirstWord", true)]
        [InlineData("TTipFirstWord(Clone)", true)]
        [InlineData("TTipSecondWord(Clone)", true)]
        [InlineData("TTipStampsExplained(Clone)", true)]
        [InlineData("TTipMedalsExplained(Clone)", true)]
        [InlineData("TTipPointsExplained(Clone)", true)]
        [InlineData("TTipBoonsActivated(Clone)", true)]
        [InlineData("TTipDiscardsExplained(Clone)", true)]
        [InlineData("TTipRelicsExplained(Clone)", true)]
        [InlineData("TTipBoonsExplained(Clone)", true)]
        [InlineData("TTipBluePrintsExplained(Clone)", true)]
        [InlineData("ToolTipPanel", false)]
        [InlineData("ContinueButton", false)]
        [InlineData("", false)]
        [InlineData(null, false)]
        public void BalaoTutorial_IdentificaApenasPrefabsTTip(string nomePai, bool esperado)
        {
            Assert.Equal(esperado, LogicaAlturaBalaoTutorial.EhBalaoTutorial(nomePai));
        }

        [Fact]
        public void BalaoTutorial_DirecaoExpansaoEvitaPecasEBaloesVizinhos()
        {
            Assert.Equal(DirecaoExpansaoBalao.ParaCima, LogicaAlturaBalaoTutorial.DirecaoExpansaoPara("TTipFirstWord(Clone)"));
            Assert.Equal(DirecaoExpansaoBalao.ParaCima, LogicaAlturaBalaoTutorial.DirecaoExpansaoPara("TTipSecondWord(Clone)"));
            Assert.Equal(DirecaoExpansaoBalao.ParaCima, LogicaAlturaBalaoTutorial.DirecaoExpansaoPara("TTipStampsExplained(Clone)"));
            Assert.Equal(DirecaoExpansaoBalao.ParaCima, LogicaAlturaBalaoTutorial.DirecaoExpansaoPara("TTipMedalsExplained(Clone)"));
            Assert.Equal(DirecaoExpansaoBalao.ParaBaixo, LogicaAlturaBalaoTutorial.DirecaoExpansaoPara("TTipPointsExplained(Clone)"));
            Assert.Equal(DirecaoExpansaoBalao.ParaCima, LogicaAlturaBalaoTutorial.DirecaoExpansaoPara("TTipBoonsActivated(Clone)"));
            Assert.Equal(DirecaoExpansaoBalao.ParaCima, LogicaAlturaBalaoTutorial.DirecaoExpansaoPara("TTipDiscardsExplained(Clone)"));
            Assert.Equal(DirecaoExpansaoBalao.ParaCima, LogicaAlturaBalaoTutorial.DirecaoExpansaoPara("TTipRelicsExplained(Clone)"));
            Assert.Equal(DirecaoExpansaoBalao.ParaCima, LogicaAlturaBalaoTutorial.DirecaoExpansaoPara("TTipBoonsExplained(Clone)"));
            Assert.Equal(DirecaoExpansaoBalao.ParaCima, LogicaAlturaBalaoTutorial.DirecaoExpansaoPara("TTipBluePrintsExplained(Clone)"));
        }

        [Fact]
        public void BalaoTutorial_TextoQueCabeNaoReduzFonteNemExpandeFundo()
        {
            // Geometria real de TTipFirstWord: sr.y = 1.18, ay = 0.55 => disponivel = 1.12.
            DecisaoAlturaBalao d = LogicaAlturaBalaoTutorial.Decidir(
                tamanhoOriginal: 1.6f,
                alturaFundoOriginal: 1.18f,
                anchoredYOriginal: 0.55f,
                direcao: DirecaoExpansaoBalao.ParaCima,
                medirAlturaNoTamanho: tam => 1.11f * (tam / 1.6f));

            Assert.False(d.ReduziuFonte);
            Assert.False(d.ExpandiuFundo);
            Assert.Equal(1.6f, d.TamanhoFonte, 3);
            Assert.Equal(1.18f, d.AlturaFundo, 3);
            Assert.Equal(0f, d.DeslocamentoYRaiz, 4);
            Assert.Equal(0.55f, d.NovoAnchoredYTexto, 4);
        }

        [Fact]
        public void BalaoTutorial_TextoUmPoucoAltoReduzFonteEmPassosSemExpandirFundo()
        {
            // Em 1.6 mede 1.28 (vaza de 1.12); em 1.4 mede 1.12 (cabe!).
            DecisaoAlturaBalao d = LogicaAlturaBalaoTutorial.Decidir(
                tamanhoOriginal: 1.6f,
                alturaFundoOriginal: 1.18f,
                anchoredYOriginal: 0.55f,
                direcao: DirecaoExpansaoBalao.ParaCima,
                medirAlturaNoTamanho: tam => 1.28f * (tam / 1.6f));

            Assert.True(d.ReduziuFonte);
            Assert.False(d.ExpandiuFundo);
            Assert.Equal(1.4f, d.TamanhoFonte, 3);
            Assert.Equal(1.18f, d.AlturaFundo, 3);
            Assert.Equal(0f, d.DeslocamentoYRaiz, 4);
        }

        [Fact]
        public void BalaoTutorial_TextoMuitoAltoReduzAteMinimoEExpandeParaCimaMantendoBaseFixa()
        {
            // Mesmo no minimo (1.2 = 75% de 1.6), mede 1.50 > disponivel (1.12) => excesso 0.38.
            DecisaoAlturaBalao d = LogicaAlturaBalaoTutorial.Decidir(
                tamanhoOriginal: 1.6f,
                alturaFundoOriginal: 1.18f,
                anchoredYOriginal: 0.55f,
                direcao: DirecaoExpansaoBalao.ParaCima,
                medirAlturaNoTamanho: tam => 2.0f * (tam / 1.6f));

            Assert.True(d.ReduziuFonte);
            Assert.True(d.ExpandiuFundo);
            Assert.Equal(1.2f, d.TamanhoFonte, 3);
            Assert.Equal(1.18f + 0.38f, d.AlturaFundo, 3);
            Assert.Equal(0.19f, d.DeslocamentoYRaiz, 3);
            Assert.Equal(0.55f + 0.19f, d.NovoAnchoredYTexto, 3);

            // Base no mundo permanece fixa: (y0 + desloc) - H'/2 == y0 - H0/2.
            float y0 = 1.31f;
            float baseAntes = y0 - 1.18f * 0.5f;
            float baseDepois = (y0 + d.DeslocamentoYRaiz) - d.AlturaFundo * 0.5f;
            Assert.Equal(baseAntes, baseDepois, 4);
        }

        [Fact]
        public void BalaoTutorial_ExpansaoParaBaixoMantemTopoFixo()
        {
            // Geometria real de TTipPointsExplained: sr.y = 0.85, ay = 0.40 => margemTopo = 0.025, margemInf = 0.0125, disponivel = 0.8125.
            DecisaoAlturaBalao d = LogicaAlturaBalaoTutorial.Decidir(
                tamanhoOriginal: 1.6f,
                alturaFundoOriginal: 0.85f,
                anchoredYOriginal: 0.40f,
                direcao: DirecaoExpansaoBalao.ParaBaixo,
                medirAlturaNoTamanho: tam => 1.40f * (tam / 1.6f));

            Assert.True(d.ReduziuFonte);
            Assert.True(d.ExpandiuFundo);
            Assert.Equal(1.2f, d.TamanhoFonte, 3);
            Assert.True(d.DeslocamentoYRaiz < 0f);

            // Topo no mundo permanece fixo: (y0 + desloc) + H'/2 == y0 + H0/2.
            float y0 = -0.20f;
            float topoAntes = y0 + 0.85f * 0.5f;
            float topoDepois = (y0 + d.DeslocamentoYRaiz) + d.AlturaFundo * 0.5f;
            Assert.Equal(topoAntes, topoDepois, 4);

            // Topo do texto no mundo tambem permanece fixo: (y0 + desloc) + ay' == y0 + ay.
            Assert.Equal(y0 + 0.40f, (y0 + d.DeslocamentoYRaiz) + d.NovoAnchoredYTexto, 4);
        }

        [Fact]
        public void BalaoTutorial_EntradasInvalidasNaoAlteramNada()
        {
            DecisaoAlturaBalao d = LogicaAlturaBalaoTutorial.Decidir(0f, 1.0f, 0.4f, DirecaoExpansaoBalao.ParaCima, _ => 5f);
            Assert.False(d.ReduziuFonte);
            Assert.False(d.ExpandiuFundo);

            DecisaoAlturaBalao d2 = LogicaAlturaBalaoTutorial.Decidir(1.6f, 0f, 0.4f, DirecaoExpansaoBalao.ParaCima, _ => 5f);
            Assert.False(d2.ReduziuFonte);
            Assert.False(d2.ExpandiuFundo);

            DecisaoAlturaBalao d3 = LogicaAlturaBalaoTutorial.Decidir(1.6f, 1.0f, 0.4f, DirecaoExpansaoBalao.ParaCima, null);
            Assert.False(d3.ReduziuFonte);
            Assert.False(d3.ExpandiuFundo);
        }
    }
}
