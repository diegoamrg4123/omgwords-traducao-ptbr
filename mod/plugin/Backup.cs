using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using UnityEngine;

namespace OmgWordsPtBr
{
    public sealed class ResultadoBackup
    {
        public string PastaBackups { get; set; }
        public string PastaCriada { get; set; }
        public List<string> Copiados { get; } = new List<string>();
        public List<string> Removidos { get; } = new List<string>();
        public bool PuladoIdentico { get; set; }
        public string Motivo { get; set; }
    }

    /// <summary>
    /// Logica pura (sem Unity) do backup automatico dos saves com rotacao.
    /// So apaga pastas que combinam com o padrao de data e que contem o arquivo marcador
    /// gravado por este proprio plugin; nunca toca nos saves originais.
    /// </summary>
    public static class LogicaBackup
    {
        public const string NomePastaBackups = "backups_mod_ptbr";
        public const string NomeMarcador = ".criado_por_omgwords_ptbr";
        public static readonly string[] ArquivosPadrao = { "TournamentDataDemo", "LifeTimeDataDemo" };

        private static readonly Regex PadraoNome = new Regex(
            @"^\d{4}-\d{2}-\d{2}_\d{2}-\d{2}-\d{2}(_\d+)?$", RegexOptions.CultureInvariant);

        public static string NomeCarimbo(DateTime agora)
        {
            // Sem dois-pontos: invalido em nomes de arquivo do Windows.
            return agora.ToString("yyyy-MM-dd_HH-mm-ss", CultureInfo.InvariantCulture);
        }

        public static bool EhNomeDeBackup(string nome)
        {
            return !string.IsNullOrEmpty(nome) && PadraoNome.IsMatch(nome);
        }

        public static ResultadoBackup Executar(
            string pastaSaves,
            IEnumerable<string> nomes,
            DateTime agora,
            int manter,
            Action<string> log = null)
        {
            var res = new ResultadoBackup();
            if (manter < 1)
            {
                manter = 1;
            }

            if (string.IsNullOrEmpty(pastaSaves) || !Directory.Exists(pastaSaves))
            {
                res.Motivo = "pasta de saves inexistente";
                return res;
            }

            string pastaBackups = Path.Combine(pastaSaves, NomePastaBackups);
            res.PastaBackups = pastaBackups;

            List<string> origens = (nomes ?? ArquivosPadrao)
                .Select(n => Path.Combine(pastaSaves, n))
                .Where(File.Exists)
                .ToList();

            if (origens.Count == 0)
            {
                res.Motivo = "nenhum arquivo de save encontrado";
                Rotacionar(pastaBackups, manter, res, log);
                return res;
            }

            string maisRecente = ListarBackups(pastaBackups).FirstOrDefault();
            if (maisRecente != null && ConteudoIdentico(origens, maisRecente))
            {
                res.PuladoIdentico = true;
                res.Motivo = "saves identicos ao backup mais recente (" + Path.GetFileName(maisRecente) + ")";
                Rotacionar(pastaBackups, manter, res, log);
                return res;
            }

            Directory.CreateDirectory(pastaBackups);
            string nome = NomeCarimbo(agora);
            string destino = Path.Combine(pastaBackups, nome);
            int sufixo = 1;
            while (Directory.Exists(destino))
            {
                sufixo++;
                destino = Path.Combine(pastaBackups, nome + "_" + sufixo.ToString(CultureInfo.InvariantCulture));
            }

            Directory.CreateDirectory(destino);
            foreach (string origem in origens)
            {
                string alvo = Path.Combine(destino, Path.GetFileName(origem));
                File.Copy(origem, alvo, overwrite: false);
                res.Copiados.Add(Path.GetFileName(origem));
            }

            File.WriteAllText(Path.Combine(destino, NomeMarcador), "Backup criado pelo mod OMG Words PT-BR.\n");
            res.PastaCriada = destino;
            log?.Invoke($"[Backup] {res.Copiados.Count} arquivo(s) copiado(s) para {destino}");

            Rotacionar(pastaBackups, manter, res, log);
            return res;
        }

        /// <summary>Backups validos (nome no padrao e marcador presente), do mais novo para o mais antigo.</summary>
        public static List<string> ListarBackups(string pastaBackups)
        {
            if (string.IsNullOrEmpty(pastaBackups) || !Directory.Exists(pastaBackups))
            {
                return new List<string>();
            }

            List<string> lista = Directory.GetDirectories(pastaBackups)
                .Where(d => EhNomeDeBackup(Path.GetFileName(d)) && File.Exists(Path.Combine(d, NomeMarcador)))
                .ToList();
            lista.Sort((a, b) => string.CompareOrdinal(Path.GetFileName(b), Path.GetFileName(a)));
            return lista;
        }

        private static void Rotacionar(string pastaBackups, int manter, ResultadoBackup res, Action<string> log)
        {
            List<string> lista = ListarBackups(pastaBackups);
            for (int i = manter; i < lista.Count; i++)
            {
                try
                {
                    Directory.Delete(lista[i], recursive: true);
                    res.Removidos.Add(Path.GetFileName(lista[i]));
                    log?.Invoke($"[Backup] Copia antiga removida pela rotacao: {Path.GetFileName(lista[i])}");
                }
                catch (Exception ex)
                {
                    log?.Invoke($"[Backup] Nao consegui remover {lista[i]}: {ex.Message}");
                }
            }
        }

        private static bool ConteudoIdentico(List<string> origens, string pastaBackup)
        {
            foreach (string origem in origens)
            {
                string copia = Path.Combine(pastaBackup, Path.GetFileName(origem));
                if (!File.Exists(copia))
                {
                    return false;
                }

                if (new FileInfo(origem).Length != new FileInfo(copia).Length)
                {
                    return false;
                }

                if (!File.ReadAllBytes(origem).SequenceEqual(File.ReadAllBytes(copia)))
                {
                    return false;
                }
            }

            return true;
        }
    }

    public static class BackupSaves
    {
        public static ResultadoBackup Resultado { get; private set; }

        /// <summary>Roda o mais cedo possivel (Plugin.Awake), antes de qualquer outro modulo.</summary>
        public static void ExecutarNaInicializacao()
        {
            if (Plugin.Configuracao == null || !Plugin.Configuracao.BackupSavesAtivo.Value)
            {
                Plugin.Log?.LogInfo("[Backup] Desativado por configuracao.");
                return;
            }

            try
            {
                string pasta = Application.persistentDataPath;
                Resultado = LogicaBackup.Executar(
                    pasta,
                    LogicaBackup.ArquivosPadrao,
                    DateTime.Now,
                    Plugin.Configuracao.BackupSavesManter.Value,
                    msg => Plugin.Log?.LogInfo(msg));

                if (Resultado.PastaCriada == null)
                {
                    Plugin.Log?.LogInfo($"[Backup] Nada copiado: {Resultado.Motivo}. Pasta de saves: {pasta}");
                }
            }
            catch (Exception ex)
            {
                // Falha de backup nunca pode impedir o jogo de abrir.
                Plugin.Log?.LogError($"[Backup] Falha ao fazer backup dos saves: {ex}");
            }
        }
    }
}
