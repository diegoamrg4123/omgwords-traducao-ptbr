using System.Collections.Generic;
using Xunit;

namespace OmgWordsPtBr.Tests
{
    public class TecladoCoberturaTests
    {
        private static readonly HashSet<string> Alfabeto = new HashSet<string> { "A", "B", "C", "\u00C7", "D" };

        [Fact]
        public void Abnt2_CedilhaChegaPorInputString()
        {
            DecisaoTeclado d = LogicaTeclado.Decidir("\u00E7", false, false, false, Alfabeto, true);
            Assert.Equal("\u00C7", d.Letra);
            Assert.Equal("inputString nao ASCII", d.Origem);
        }

        [Fact]
        public void Abnt2_CedilhaMaiusculaComShiftTambem()
        {
            Assert.Equal("\u00C7", LogicaTeclado.Decidir("\u00C7", false, false, false, Alfabeto, true).Letra);
        }

        [Fact]
        public void ReservaPorKeyCodeSemicolonSoQuandoConfigurado()
        {
            Assert.Equal("\u00C7", LogicaTeclado.Decidir("", true, false, false, Alfabeto, true).Letra);
            Assert.Null(LogicaTeclado.Decidir("", true, false, false, Alfabeto, false).Letra);
        }

        [Fact]
        public void SemCedilhaNoAlfabetoNaoForcaCedilha()
        {
            var sem = new HashSet<string> { "A", "B" };
            Assert.Null(LogicaTeclado.Decidir("\u00E7", true, false, false, sem, true).Letra);
        }

        [Fact]
        public void InterrogacaoEExclamacaoRespeitamTeclasDoJogo()
        {
            Assert.Equal("?", LogicaTeclado.Decidir("?", false, false, false, Alfabeto, true).Letra);
            Assert.Null(LogicaTeclado.Decidir("?", false, true, false, Alfabeto, true).Letra);
            Assert.Equal("!", LogicaTeclado.Decidir("!", false, false, false, Alfabeto, true).Letra);
            Assert.Null(LogicaTeclado.Decidir("!", false, false, true, Alfabeto, true).Letra);
        }

        [Fact]
        public void LetraAsciiComumNaoEDecididaPeloMod()
        {
            Assert.Null(LogicaTeclado.Decidir("a", false, false, false, Alfabeto, true).Letra);
        }

        [Fact]
        public void Escapar_MostraCodigosDeCaracteresNaoAscii()
        {
            Assert.Equal("U+00E7", LogicaTeclado.Escapar("\u00E7"));
            Assert.Equal("aU+000A", LogicaTeclado.Escapar("a\n"));
            Assert.Equal("null", LogicaTeclado.Escapar(null));
        }

        private static MotorTraducao Criar()
        {
            var exatos = new Dictionary<string, string>
            {
                ["Relic"] = "Rel\u00EDquia",
                ["BOON"] = "D\u00C1DIVA",
                ["Boon"] = "D\u00E1diva"
            };
            return new MotorTraducao(null, exatos, null);
        }

        [Fact]
        public void Tolerante_EspacosENovasLinhasNasPontas()
        {
            MotorTraducao m = Criar();
            Assert.Equal("Rel\u00EDquia ", m.Traduzir("Relic "));
            Assert.Equal("\nRel\u00EDquia\n", m.Traduzir("\nRelic\n"));
        }

        [Fact]
        public void Tolerante_VariacaoDeCaixaAdaptaOResultado()
        {
            MotorTraducao m = Criar();
            Assert.Equal("REL\u00CDQUIA", m.Traduzir("RELIC"));
            Assert.Equal("rel\u00EDquia", m.Traduzir("relic"));
            Assert.Equal("D\u00E1diva", m.Traduzir("Boon"));
        }

        [Fact]
        public void EhTextoTraduzido_ReconheceSaidaDoMotor()
        {
            MotorTraducao m = Criar();
            string t = m.Traduzir("Relic");
            Assert.True(m.EhTextoTraduzido(t));
            Assert.False(m.EhTextoTraduzido("algo nunca visto"));
        }

        [Fact]
        public void VersaoDoMenu_TraduzPorPadraoComQuebraFinal()
        {
            var padroes = new List<EntradaPadraoJson>
            {
                new EntradaPadraoJson { En = "^Version (\\S+)\\nNew Challenge: (.+)\\n$", Pt = "Vers\u00E3o $1\nNovo desafio: $2\n", Contexto = "teste" }
            };
            var m = new MotorTraducao(null, null, padroes);
            Assert.Equal("Vers\u00E3o 1.14\nNovo desafio: Boss Rush Rush\n", m.Traduzir("Version 1.14\nNew Challenge: Boss Rush Rush\n"));
        }
    }
}
