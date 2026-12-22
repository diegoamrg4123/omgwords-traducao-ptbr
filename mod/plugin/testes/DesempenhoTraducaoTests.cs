using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Text;
using Newtonsoft.Json;
using Xunit;
using Xunit.Abstractions;

namespace OmgWordsPtBr.Tests
{
    public class DesempenhoTraducaoTests
    {
        private readonly ITestOutputHelper _output;

        public DesempenhoTraducaoTests(ITestOutputHelper output)
        {
            _output = output;
        }

        private sealed class ExemploPadrao
        {
            [JsonProperty("idx")]
            public int Idx { get; set; }

            [JsonProperty("en")]
            public string En { get; set; }

            [JsonProperty("pt")]
            public string Pt { get; set; }

            [JsonProperty("exemplo")]
            public string Exemplo { get; set; }
        }

        [Fact]
        public void ExtrairFiltroLiteral_CasosComuns()
        {
            MotorTraducao.ExtrairFiltroLiteral("^Score\\n(.+)\\nTo Earn (.+)$", out string p1, out string a1);
            Assert.Equal("Score\n", p1);
            Assert.Equal("\nTo Earn ", a1);

            MotorTraducao.ExtrairFiltroLiteral("^(.+) is not a valid word$", out string p2, out string a2);
            Assert.Equal(string.Empty, p2);
            Assert.Equal(" is not a valid word", a2);

            MotorTraducao.ExtrairFiltroLiteral("^\\+(\\d+) points each turn\\.$", out string p3, out string a3);
            Assert.Equal("+", p3);
            Assert.Equal(" points each turn.", a3);

            // Alternancia no nivel 0: nao deve extrair filtro que cause falso negativo.
            MotorTraducao.ExtrairFiltroLiteral("^Foo|Bar$", out string p4, out string a4);
            Assert.Equal(string.Empty, p4);
            Assert.Equal(string.Empty, a4);
        }

        [Fact]
        public void EhNaoTraduzivel_IgnoraTagsMspaceDeNumeros()
        {
            Assert.True(MotorTraducao.EhNaoTraduzivel("<mspace=0.6em>0"));
            Assert.True(MotorTraducao.EhNaoTraduzivel("<mspace=0.6em>1<mspace=0.3em>.<mspace=0.6em>136"));
            Assert.True(MotorTraducao.EhNaoTraduzivel("<mspace=0.6em>1<mspace=0.3em>,<mspace=0.6em>100"));
            Assert.False(MotorTraducao.EhNaoTraduzivel("<color=#fff>Play</color>"));
            Assert.False(MotorTraducao.EhNaoTraduzivel("Score\n<size=2.5px>100\n<size=1.5px>To Win!"));
        }

        [Fact]
        public void Benchmark_TextosReaisDoLogEPadroes()
        {
            string raiz = AuxiliarCaminhos.EncontrarRaizProjeto();
            string pastaTrad = AuxiliarCaminhos.CaminhoDadosMod("traducoes");
            string arqLog = Path.Combine(raiz, "dados", "logs teste 2026-12-18 prototipo 0.2.0", "nao_traduzidos.txt");
            string arqExemplos = Path.Combine(raiz, "traducao", "auditoria", "padroes_exemplos.json");

            if (!Directory.Exists(pastaTrad) || !File.Exists(arqLog) || !File.Exists(arqExemplos))
            {
                return;
            }

            string[] linhasCruas = File.ReadAllLines(arqLog, Encoding.UTF8);
            var textosLog = new List<string>(linhasCruas.Length);
            foreach (string l in linhasCruas)
            {
                string limpo = l.TrimStart('\uFEFF').Replace("\\r", "\r").Replace("\\n", "\n").Replace("\\\\", "\\");
                if (!string.IsNullOrEmpty(limpo))
                {
                    textosLog.Add(limpo);
                }
            }

            List<ExemploPadrao> exemplos = JsonConvert.DeserializeObject<List<ExemploPadrao>>(
                File.ReadAllText(arqExemplos, Encoding.UTF8));

            var swCarga = Stopwatch.StartNew();
            MotorTraducao motor = MotorTraducao.CarregarDePasta(pastaTrad);
            swCarga.Stop();
            Assert.Equal(0, motor.PadroesInvalidos);

            // 1. Passada fria nos textos reais do log (650 entradas, maioria <mspace=0.6em>N)
            var swLogFrio = Stopwatch.StartNew();
            for (int i = 0; i < textosLog.Count; i++)
            {
                motor.Traduzir(textosLog[i]);
            }
            swLogFrio.Stop();

            // 2. Passada fria nos 737 exemplos reais de padroes.json (inclui JIT inicial de cada regex)
            int traduzidos = 0;
            var swPadroesFrio = Stopwatch.StartNew();
            for (int i = 0; i < exemplos.Count; i++)
            {
                string orig = exemplos[i].Exemplo;
                string res = motor.Traduzir(orig);
                if (!string.Equals(res, orig, StringComparison.Ordinal))
                {
                    traduzidos++;
                }
            }
            swPadroesFrio.Stop();

            // 3. Passada fria com 500 textos novos nao-traduziveis mistos (pior caso sem casamento)
            var textosDesconhecidos = new List<string>(500);
            for (int i = 0; i < 500; i++)
            {
                textosDesconhecidos.Add($"PalavraJogador{i} XYZ");
            }
            var swMissFrio = Stopwatch.StartNew();
            for (int i = 0; i < textosDesconhecidos.Count; i++)
            {
                motor.Traduzir(textosDesconhecidos[i]);
            }
            swMissFrio.Stop();

            // 4. Passada quente (cache) x10 sobre todos os textos (log + exemplos)
            var swQuente = Stopwatch.StartNew();
            for (int rep = 0; rep < 10; rep++)
            {
                for (int i = 0; i < textosLog.Count; i++)
                {
                    motor.Traduzir(textosLog[i]);
                }
                for (int i = 0; i < exemplos.Count; i++)
                {
                    motor.Traduzir(exemplos[i].Exemplo);
                }
            }
            swQuente.Stop();

            _output.WriteLine($"Padroes: total={motor.TotalPadroes}, comPrefixo={motor.PadroesComPrefixo}, comAncora={motor.PadroesComAncora}");
            _output.WriteLine($"Carga+compilacao ({motor.TotalPadroes} padroes): {swCarga.Elapsed.TotalMilliseconds:F2} ms");
            _output.WriteLine($"Log real frio ({textosLog.Count} textos): {swLogFrio.Elapsed.TotalMilliseconds:F2} ms");
            _output.WriteLine($"Exemplos padroes frio ({exemplos.Count} textos, traduzidos={traduzidos}): {swPadroesFrio.Elapsed.TotalMilliseconds:F2} ms");
            _output.WriteLine($"Miss frio ({textosDesconhecidos.Count} textos sem casamento): {swMissFrio.Elapsed.TotalMilliseconds:F2} ms");
            _output.WriteLine($"Cache quente (10x {textosLog.Count + exemplos.Count} chamadas): {swQuente.Elapsed.TotalMilliseconds:F2} ms");

            Assert.Equal(exemplos.Count, traduzidos);
        }
    }
}
