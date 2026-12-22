using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.IO.Compression;
using System.Linq;
using Xunit;

namespace OmgWordsPtBr.Tests
{
    /// <summary>Roda scripts/empacotar_mod.py de verdade (com uma DLL falsa e saida em pasta temporaria).</summary>
    public class EmpacotamentoTests
    {
        private static string RaizProjeto()
        {
            string dir = AppContext.BaseDirectory;
            while (dir != null && !File.Exists(Path.Combine(dir, "scripts", "empacotar_mod.py")))
            {
                dir = Path.GetDirectoryName(dir);
            }

            return dir;
        }

        private static string AcharPython()
        {
            foreach (string exe in new[] { "python", "python3", "py" })
            {
                try
                {
                    var psi = new ProcessStartInfo(exe, "-I -c \"print(1)\"") { RedirectStandardOutput = true, RedirectStandardError = true, UseShellExecute = false };
                    using Process p = Process.Start(psi);
                    p.WaitForExit(15000);
                    if (p.ExitCode == 0)
                    {
                        return exe;
                    }
                }
                catch (Exception)
                {
                    // tenta o proximo
                }
            }

            return null;
        }

        [Fact]
        public void ZipTemBarrasNormaisPastaRaizLicencasEApenasUmaDll()
        {
            string raiz = RaizProjeto();
            Assert.NotNull(raiz);
            string py = AcharPython();
            if (py == null)
            {
                return; // sem Python no PATH: o teste nao tem como rodar neste ambiente
            }

            using var tmp = new PastaTemporaria();
            string dllFalsa = Path.Combine(tmp.Caminho, "OmgWordsPtBr.dll");
            File.WriteAllBytes(dllFalsa, new byte[] { 1, 2, 3 });
            string saida = Path.Combine(tmp.Caminho, "pasta", "OmgWordsPtBr");
            string zip = Path.Combine(tmp.Caminho, "pkg.zip");

            var psi = new ProcessStartInfo(py,
                $"-I \"{Path.Combine(raiz, "scripts", "empacotar_mod.py")}\" --dll \"{dllFalsa}\" --saida \"{saida}\" --zip \"{zip}\"")
            {
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                UseShellExecute = false,
                WorkingDirectory = raiz
            };
            using Process proc = Process.Start(psi);
            string stdout = proc.StandardOutput.ReadToEnd();
            string stderr = proc.StandardError.ReadToEnd();
            proc.WaitForExit(60000);
            Assert.True(proc.ExitCode == 0, stdout + stderr);

            using ZipArchive z = ZipFile.OpenRead(zip);
            List<string> nomes = z.Entries.Select(e => e.FullName).ToList();
            Assert.NotEmpty(nomes);
            Assert.All(nomes, n =>
            {
                Assert.DoesNotContain('\\', n);
                Assert.StartsWith("OmgWordsPtBr/", n);
            });
            Assert.Contains("OmgWordsPtBr/OmgWordsPtBr.dll", nomes);
            Assert.Contains("OmgWordsPtBr/licencas/OFL-Jersey10.txt", nomes);
            Assert.Contains("OmgWordsPtBr/licencas/LICENCAS.md", nomes);
            Assert.Contains("OmgWordsPtBr/manifesto_pacote.json", nomes);
            Assert.Equal(new[] { "OmgWordsPtBr/OmgWordsPtBr.dll" }, nomes.Where(n => n.EndsWith(".dll", StringComparison.OrdinalIgnoreCase)).ToArray());
        }
    }
}
