using System.Collections.Generic;
using System.IO;
using Xunit;

namespace OmgWordsPtBr.Tests
{
    public class TraducaoTests
    {
        private static MotorTraducao CriarMotorExemplo(List<string> naoTraduzidos = null, List<string> avisos = null)
        {
            var refs = new Dictionary<string, Dictionary<string, string>>
            {
                ["CashCow"] = new Dictionary<string, string>
                {
                    ["Name"] = "Vaca Leiteira"
                }
            };

            var exatos = new Dictionary<string, string>
            {
                ["PLAY"] = "JOGAR",
                ["Must start on the star tile"] = "Comece na casa estrela",
                ["Score\n<size=2.5px>100\n<size=1.5px>To Win!"] = "Faça\n<size=2.5px>100\n<size=1.5px>Para vencer!"
            };

            var padroes = new List<EntradaPadraoJson>
            {
                new EntradaPadraoJson
                {
                    En = "^(.+) is not a valid word$",
                    Pt = "$1 não é uma palavra válida",
                    Contexto = "PlayValidator.Validate"
                },
                new EntradaPadraoJson
                {
                    En = "^Round (\\d+)\\nof (\\d+)$",
                    Pt = "Rodada $1\nde $2",
                    Contexto = "TournamentFactory.NextScene"
                },
                new EntradaPadraoJson
                {
                    En = "^When you score more than (\\d+) letter Points\\nx(\\d+) Multi$",
                    Pt = "Ao marcar mais de $1 pontos de letra\nx$2 Multi",
                    Contexto = "RefRelicWig.GetToolTipText"
                },
                new EntradaPadraoJson
                {
                    En = "^[regex_invalida($",
                    Pt = "nao deve quebrar",
                    Contexto = "TesteInvalido"
                }
            };

            return new MotorTraducao(
                refs,
                exatos,
                padroes,
                naoTraduzidos != null ? s => naoTraduzidos.Add(s) : null,
                avisos != null ? s => avisos.Add(s) : null);
        }

        [Fact]
        public void Traduzir_ExatosPadroesETagsRichText()
        {
            var avisos = new List<string>();
            MotorTraducao motor = CriarMotorExemplo(avisos: avisos);

            Assert.Equal(1, motor.PadroesInvalidos);
            Assert.Single(avisos);

            Assert.Equal("JOGAR", motor.Traduzir("PLAY"));
            Assert.Equal("Comece na casa estrela", motor.Traduzir("Must start on the star tile"));
            Assert.Equal(
                "Faça\n<size=2.5px>100\n<size=1.5px>Para vencer!",
                motor.Traduzir("Score\n<size=2.5px>100\n<size=1.5px>To Win!"));

            Assert.Equal("XYZ não é uma palavra válida", motor.Traduzir("XYZ is not a valid word"));
        }

        [Fact]
        public void Traduzir_NormalizaQuebraLinhaBarraNBarraRDoJogo()
        {
            MotorTraducao motor = CriarMotorExemplo();

            Assert.Equal("Rodada 2\nde 10", motor.Traduzir("Round 2\n\rof 10"));
            Assert.Equal(
                "Ao marcar mais de 20 pontos de letra\nx3 Multi",
                motor.Traduzir("When you score more than 20 letter Points\n\rx3 Multi"));
        }

        [Fact]
        public void Traduzir_NaoRetraduzTextoJaTraduzidoENaoEntraEmLoop()
        {
            var padroes = new List<EntradaPadraoJson>
            {
                new EntradaPadraoJson { En = "^Hello (.+)$", Pt = "Olá $1", Contexto = "Teste" },
                new EntradaPadraoJson { En = "^Olá (.+)$", Pt = "LOOP $1", Contexto = "TesteLoop" }
            };

            var motor = new MotorTraducao(null, null, padroes);
            string primeira = motor.Traduzir("Hello World");
            string segunda = motor.Traduzir(primeira);

            Assert.Equal("Olá World", primeira);
            Assert.Equal("Olá World", segunda);
        }

        [Fact]
        public void Traduzir_RegistraNaoTraduzidosSemDuplicarEIgnoraNumeros()
        {
            var naoTraduzidos = new List<string>();
            MotorTraducao motor = CriarMotorExemplo(naoTraduzidos: naoTraduzidos);

            Assert.Equal("123", motor.Traduzir("123"));
            Assert.Equal("$50", motor.Traduzir("$50"));
            Assert.Equal("+10", motor.Traduzir("+10"));
            Assert.Equal("Ç", motor.Traduzir("Ç"));
            Assert.Equal("Untranslated Label", motor.Traduzir("Untranslated Label"));
            Assert.Equal("Untranslated Label", motor.Traduzir("Untranslated Label"));

            Assert.Single(naoTraduzidos);
            Assert.Equal("Untranslated Label", naoTraduzidos[0]);
        }

        [Fact]
        public void PodeAplicarCampoRef_ProtegeIdentificadoresInternos()
        {
            Assert.False(MotorTraducao.PodeAplicarCampoRef("RefGlobalDefinition", "Name"));
            Assert.False(MotorTraducao.PodeAplicarCampoRef("RefSticker", "Name"));
            Assert.True(MotorTraducao.PodeAplicarCampoRef("RefSticker", "DisplayName"));
            Assert.True(MotorTraducao.PodeAplicarCampoRef("RefRelicLetterBonus", "Name"));
            Assert.True(MotorTraducao.PodeAplicarCampoRef("RefBoard", "BoardDescription"));
            Assert.True(MotorTraducao.PodeAplicarCampoRef("RefChat", "ChatText"));
        }

        [Fact]
        public void DadosReais_SeTraducoesExistirem_CarregaSemRegexInvalida()
        {
            string pastaTrad = AuxiliarCaminhos.CaminhoDadosMod("traducoes");
            if (!Directory.Exists(pastaTrad))
            {
                return;
            }

            var avisos = new List<string>();
            MotorTraducao motor = MotorTraducao.CarregarDePasta(pastaTrad, aoAvisar: s => avisos.Add(s));

            Assert.NotNull(motor);
            Assert.Equal(0, motor.PadroesInvalidos);
            Assert.Empty(avisos);
        }
    }
}
