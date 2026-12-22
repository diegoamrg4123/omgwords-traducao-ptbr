using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.Loader;
using HarmonyLib;
using Xunit;
using Xunit.Abstractions;

namespace OmgWordsPtBr.Tests
{
    internal static class AuxiliarCaminhos
    {
        public static string EncontrarRaizProjeto()
        {
            string dir = AppContext.BaseDirectory;
            for (int i = 0; i < 10 && !string.IsNullOrEmpty(dir); i++)
            {
                if (File.Exists(Path.Combine(dir, "AGENTS.md")))
                {
                    return dir;
                }

                dir = Directory.GetParent(dir)?.FullName;
            }

            return Directory.GetCurrentDirectory();
        }

        public static string CaminhoDadosMod(string relativo)
        {
            return Path.Combine(EncontrarRaizProjeto(), "mod", "dados", relativo);
        }

        public static string PastaManagedJogo()
        {
            string envDir = Environment.GetEnvironmentVariable("OmgWordsManagedDir");
            if (!string.IsNullOrWhiteSpace(envDir) && Directory.Exists(envDir))
            {
                return envDir;
            }

            if (OperatingSystem.IsLinux())
            {
                string home = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
                string[] candidatos =
                {
                    Path.Combine(home, ".var", "app", "com.valvesoftware.Steam", ".local", "share", "Steam", "steamapps", "common", "OMG Words", "OMG Words_Data", "Managed"),
                    Path.Combine(home, ".local", "share", "Steam", "steamapps", "common", "OMG Words", "OMG Words_Data", "Managed"),
                    Path.Combine(home, ".steam", "steam", "steamapps", "common", "OMG Words", "OMG Words_Data", "Managed")
                };

                foreach (string c in candidatos)
                {
                    if (Directory.Exists(c))
                    {
                        return c;
                    }
                }

                return candidatos[0];
            }

            return @"C:\Program Files (x86)\Steam\steamapps\common\OMG Words\OMG Words_Data\Managed";
        }
    }

    public class VerificacaoReflexaoTests
    {
        private static bool _resolvedorRegistrado;
        private readonly ITestOutputHelper _output;

        public VerificacaoReflexaoTests(ITestOutputHelper output)
        {
            _output = output;
        }

        private static void GarantirResolvedorAssembliesJogo()
        {
            if (_resolvedorRegistrado)
            {
                return;
            }

            _resolvedorRegistrado = true;
            string managedDir = AuxiliarCaminhos.PastaManagedJogo();
            AssemblyLoadContext.Default.Resolving += (ctx, nome) =>
            {
                string candidato = Path.Combine(managedDir, nome.Name + ".dll");
                if (File.Exists(candidato))
                {
                    return ctx.LoadFromAssemblyPath(candidato);
                }

                return null;
            };
        }

        [Fact]
        public void TodosOsPatchesHarmony_ExistemNosAssembliesDoJogoComAssinaturaExata()
        {
            GarantirResolvedorAssembliesJogo();

            Assembly pluginAsm = typeof(Plugin).Assembly;
            Type[] tipos = pluginAsm.GetTypes();

            int totalPatches = 0;
            var verificados = new List<string>();
            var falhas = new List<string>();

            foreach (Type tipo in tipos)
            {
                HarmonyPatch[] atributos = tipo.GetCustomAttributes<HarmonyPatch>(inherit: false).ToArray();
                if (atributos.Length == 0)
                {
                    continue;
                }

                Type alvo = null;
                string nomeMetodo = null;
                MethodType tipoMetodo = MethodType.Normal;
                Type[] argumentos = null;

                foreach (HarmonyPatch attr in atributos)
                {
                    HarmonyMethod info = attr.info;
                    if (info == null)
                    {
                        continue;
                    }

                    if (info.declaringType != null)
                    {
                        alvo = info.declaringType;
                    }

                    if (!string.IsNullOrEmpty(info.methodName))
                    {
                        nomeMetodo = info.methodName;
                    }

                    if (info.methodType.HasValue)
                    {
                        tipoMetodo = info.methodType.Value;
                    }

                    if (info.argumentTypes != null)
                    {
                        argumentos = info.argumentTypes;
                    }
                }

                if (alvo == null)
                {
                    continue;
                }

                totalPatches++;
                MethodBase metodoEncontrado = ResolverMetodoAlvo(alvo, nomeMetodo, tipoMetodo, argumentos);
                string assinatura = $"{alvo.FullName}.{nomeMetodo}({(argumentos != null ? string.Join(", ", argumentos.Select(a => a.Name)) : "")}) [{tipoMetodo}]";

                if (metodoEncontrado == null)
                {
                    falhas.Add($"Patch {tipo.Name}: alvo nao encontrado -> {assinatura}");
                }
                else
                {
                    verificados.Add($"OK {tipo.Name} -> {alvo.Assembly.GetName().Name}!{assinatura}");
                }
            }

            foreach (string linha in verificados)
            {
                _output.WriteLine(linha);
            }

            Assert.True(totalPatches >= 18, $"Esperado >= 18 classes de patch Harmony, encontrado {totalPatches}.");
            Assert.Empty(falhas);
            _output.WriteLine($"Total de patches verificados com sucesso: {totalPatches}");
        }

        [Fact]
        public void TodosOsCamposPrivadosAcessadosPorReflexao_ExistemComTipoEsperado()
        {
            GarantirResolvedorAssembliesJogo();

            string managedDir = AuxiliarCaminhos.PastaManagedJogo();
            Assembly gameAsm = AssemblyLoadContext.Default.LoadFromAssemblyPath(Path.Combine(managedDir, "Assembly-CSharp.dll"));

            var camposEsperados = new (string Tipo, string Campo, string TipoCampoEsperado)[]
            {
                ("UIWildChooser", "_UITilePrefab", "UITile"),
                ("UIWildChooser", "_Grid", "Transform"),
                ("UIWildChooser", "_Tile", "Tile"),
                ("ActionTileBoxChooser", "_InfoTiles", "List`1"),
                ("ActionTileBoxChooser", "_StampChances", "List`1"),
                ("GameAction", "_Initialised", "Boolean"),
                ("RefRelicAlphabetSoup", "Alphabet", "List`1"),
                ("LookupManager", "Dictionary", "HashSet`1"),
                ("LookupManager", "LetterPoints", "Dictionary`2"),
                ("RefTileFrequency", "TileFrequency", "List`1"),
                ("LetterFreqPoints", "letter", "String"),
                ("LetterFreqPoints", "frequency", "Int32"),
                ("InfoTournament", "BagState", "List`1"),
                ("InfoTournament", "SavedScene", "InfoScene"),
                ("InfoTournament", "InfoItems", "List`1"),
                ("InfoMatch", "SavedTiles", "List`1"),
                ("InfoMatch", "SavedItems", "List`1"),
                ("InfoTile", "OriginalLetter", "String"),
                ("InfoTile", "SavedLetter", "String"),
                ("InfoTile", "Points", "Int32"),
                ("InfoTile", "RefStamp", "RefStamp")
            };

            const BindingFlags flags = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;

            foreach (var item in camposEsperados)
            {
                Type t = gameAsm.GetType(item.Tipo, throwOnError: false);
                Assert.True(t != null, $"Tipo '{item.Tipo}' nao encontrado em Assembly-CSharp.dll.");

                FieldInfo fi = t.GetField(item.Campo, flags);
                Assert.True(fi != null, $"Campo '{item.Tipo}.{item.Campo}' nao encontrado em Assembly-CSharp.dll.");
                Assert.Equal(item.TipoCampoEsperado, fi.FieldType.Name);
                _output.WriteLine($"OK campo {item.Tipo}.{item.Campo} : {fi.FieldType.Name}");
            }
        }

        private static MethodBase ResolverMetodoAlvo(Type alvo, string nome, MethodType tipoMetodo, Type[] argumentos)
        {
            const BindingFlags flags = BindingFlags.Instance | BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic;

            if (tipoMetodo == MethodType.Getter)
            {
                PropertyInfo prop = alvo.GetProperty(nome, flags);
                return prop?.GetGetMethod(nonPublic: true);
            }

            if (tipoMetodo == MethodType.Setter)
            {
                PropertyInfo prop = alvo.GetProperty(nome, flags);
                return prop?.GetSetMethod(nonPublic: true);
            }

            if (tipoMetodo == MethodType.Constructor)
            {
                return argumentos != null
                    ? alvo.GetConstructor(flags, null, argumentos, null)
                    : alvo.GetConstructors(flags).FirstOrDefault();
            }

            if (argumentos != null)
            {
                return alvo.GetMethod(nome, flags, null, argumentos, null);
            }

            return alvo.GetMethod(nome, flags);
        }
    }
}
