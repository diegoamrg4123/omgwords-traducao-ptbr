using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Xunit;

namespace OmgWordsPtBr.Tests
{
    public sealed class PastaTemporaria : IDisposable
    {
        public string Caminho { get; }

        public PastaTemporaria()
        {
            Caminho = Path.Combine(Path.GetTempPath(), "omgw_teste_" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(Caminho);
        }

        public void Dispose()
        {
            try { Directory.Delete(Caminho, true); } catch { }
        }
    }

    public class BackupTests
    {
        private static void GravarSaves(string pasta, string conteudoTorneio, string conteudoVida = "vida")
        {
            File.WriteAllText(Path.Combine(pasta, "TournamentDataDemo"), conteudoTorneio);
            File.WriteAllText(Path.Combine(pasta, "LifeTimeDataDemo"), conteudoVida);
        }

        [Fact]
        public void CopiaOsDoisArquivosParaSubpastaComCarimboEMarcador()
        {
            using var tmp = new PastaTemporaria();
            GravarSaves(tmp.Caminho, "partida1");
            var log = new List<string>();

            ResultadoBackup r = LogicaBackup.Executar(tmp.Caminho, LogicaBackup.ArquivosPadrao,
                new DateTime(2026, 12, 18, 21, 45, 30), 20, log.Add);

            Assert.NotNull(r.PastaCriada);
            Assert.Equal("2026-12-18_21-45-30", Path.GetFileName(r.PastaCriada));
            Assert.Equal(Path.Combine(tmp.Caminho, "backups_mod_ptbr"), Path.GetDirectoryName(r.PastaCriada));
            Assert.Equal("partida1", File.ReadAllText(Path.Combine(r.PastaCriada, "TournamentDataDemo")));
            Assert.Equal("vida", File.ReadAllText(Path.Combine(r.PastaCriada, "LifeTimeDataDemo")));
            Assert.True(File.Exists(Path.Combine(r.PastaCriada, LogicaBackup.NomeMarcador)));
            Assert.Equal(2, r.Copiados.Count);
            Assert.Contains(log, l => l.Contains("[Backup]"));
            // Saves originais intactos.
            Assert.Equal("partida1", File.ReadAllText(Path.Combine(tmp.Caminho, "TournamentDataDemo")));
        }

        [Fact]
        public void PulaQuandoIdenticoAoUltimoBackup()
        {
            using var tmp = new PastaTemporaria();
            GravarSaves(tmp.Caminho, "igual");
            LogicaBackup.Executar(tmp.Caminho, LogicaBackup.ArquivosPadrao, new DateTime(2026, 1, 1, 0, 0, 0), 20);
            ResultadoBackup r2 = LogicaBackup.Executar(tmp.Caminho, LogicaBackup.ArquivosPadrao, new DateTime(2026, 1, 2, 0, 0, 0), 20);

            Assert.True(r2.PuladoIdentico);
            Assert.Null(r2.PastaCriada);
            Assert.Single(LogicaBackup.ListarBackups(Path.Combine(tmp.Caminho, "backups_mod_ptbr")));
        }

        [Fact]
        public void CriaNovoBackupQuandoSaveMudou()
        {
            using var tmp = new PastaTemporaria();
            GravarSaves(tmp.Caminho, "a");
            LogicaBackup.Executar(tmp.Caminho, LogicaBackup.ArquivosPadrao, new DateTime(2026, 1, 1, 0, 0, 0), 20);
            GravarSaves(tmp.Caminho, "b");
            ResultadoBackup r = LogicaBackup.Executar(tmp.Caminho, LogicaBackup.ArquivosPadrao, new DateTime(2026, 1, 2, 0, 0, 0), 20);

            Assert.NotNull(r.PastaCriada);
            Assert.Equal(2, LogicaBackup.ListarBackups(Path.Combine(tmp.Caminho, "backups_mod_ptbr")).Count);
        }

        [Fact]
        public void RotacaoMantemApenasAsUltimas20()
        {
            using var tmp = new PastaTemporaria();
            DateTime t0 = new DateTime(2026, 3, 1, 10, 0, 0);
            for (int i = 0; i < 25; i++)
            {
                GravarSaves(tmp.Caminho, "v" + i);
                LogicaBackup.Executar(tmp.Caminho, LogicaBackup.ArquivosPadrao, t0.AddMinutes(i), 20);
            }

            List<string> restantes = LogicaBackup.ListarBackups(Path.Combine(tmp.Caminho, "backups_mod_ptbr"));
            Assert.Equal(20, restantes.Count);
            // O mais novo (i=24) fica, o mais antigo que sobrou e o i=5.
            Assert.Equal("v24", File.ReadAllText(Path.Combine(restantes[0], "TournamentDataDemo")));
            Assert.Equal("v5", File.ReadAllText(Path.Combine(restantes[19], "TournamentDataDemo")));
        }

        [Fact]
        public void RotacaoNuncaApagaPastasQueNaoSaoDoPlugin()
        {
            using var tmp = new PastaTemporaria();
            string pb = Path.Combine(tmp.Caminho, "backups_mod_ptbr");
            Directory.CreateDirectory(Path.Combine(pb, "minha_copia_manual"));
            // Nome no padrao, mas sem marcador: nao e do plugin.
            Directory.CreateDirectory(Path.Combine(pb, "2020-01-01_00-00-00"));
            File.WriteAllText(Path.Combine(pb, "2020-01-01_00-00-00", "x"), "x");

            DateTime t0 = new DateTime(2026, 3, 1, 10, 0, 0);
            for (int i = 0; i < 4; i++)
            {
                GravarSaves(tmp.Caminho, "v" + i);
                LogicaBackup.Executar(tmp.Caminho, LogicaBackup.ArquivosPadrao, t0.AddMinutes(i), 2);
            }

            Assert.Equal(2, LogicaBackup.ListarBackups(pb).Count);
            Assert.True(Directory.Exists(Path.Combine(pb, "minha_copia_manual")));
            Assert.True(File.Exists(Path.Combine(pb, "2020-01-01_00-00-00", "x")));
        }

        [Fact]
        public void MesmoSegundoGeraSufixoSemSobrescrever()
        {
            using var tmp = new PastaTemporaria();
            DateTime t = new DateTime(2026, 5, 5, 5, 5, 5);
            GravarSaves(tmp.Caminho, "um");
            ResultadoBackup a = LogicaBackup.Executar(tmp.Caminho, LogicaBackup.ArquivosPadrao, t, 20);
            GravarSaves(tmp.Caminho, "dois");
            ResultadoBackup b = LogicaBackup.Executar(tmp.Caminho, LogicaBackup.ArquivosPadrao, t, 20);

            Assert.NotEqual(a.PastaCriada, b.PastaCriada);
            Assert.Equal("um", File.ReadAllText(Path.Combine(a.PastaCriada, "TournamentDataDemo")));
            Assert.Equal("dois", File.ReadAllText(Path.Combine(b.PastaCriada, "TournamentDataDemo")));
            Assert.True(LogicaBackup.EhNomeDeBackup(Path.GetFileName(b.PastaCriada)));
        }

        [Fact]
        public void SemSavesOuPastaInexistenteNaoFalhaNemCria()
        {
            using var tmp = new PastaTemporaria();
            ResultadoBackup vazio = LogicaBackup.Executar(tmp.Caminho, LogicaBackup.ArquivosPadrao, DateTime.Now, 20);
            Assert.Null(vazio.PastaCriada);
            Assert.False(Directory.Exists(Path.Combine(tmp.Caminho, "backups_mod_ptbr")));

            ResultadoBackup inexistente = LogicaBackup.Executar(Path.Combine(tmp.Caminho, "nao_existe"), LogicaBackup.ArquivosPadrao, DateTime.Now, 20);
            Assert.Null(inexistente.PastaCriada);
        }

        [Fact]
        public void CarimboNaoTemCaracteresInvalidosNoWindows()
        {
            string c = LogicaBackup.NomeCarimbo(new DateTime(2026, 12, 18, 9, 5, 7));
            Assert.Equal("2026-12-18_09-05-07", c);
            Assert.DoesNotContain(':', c);
            Assert.True(LogicaBackup.EhNomeDeBackup(c));
            Assert.False(LogicaBackup.EhNomeDeBackup("qualquer"));
        }
    }
}
