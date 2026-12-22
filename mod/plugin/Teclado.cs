using System;
using System.Collections.Generic;
using System.Text;
using UnityEngine;

namespace OmgWordsPtBr
{
    public sealed class DecisaoTeclado
    {
        public string Letra { get; set; }
        public string Origem { get; set; }
    }

    /// <summary>
    /// Decisao pura (sem Unity) de qual letra o mod deve jogar a partir da entrada de teclado.
    ///
    /// Fonte (kbdlayout.info/KBDBR, layout Windows ABNT2): a tecla do Ç e a VK_OEM_1, que no teclado
    /// americano e a tecla ; (ponto e virgula); no ABNT2 o ; fica na VK_OEM_2 e a barra/interrogacao
    /// na VK_ABNT_C1. Fonte (documentacao do Unity): KeyCode.Semicolon e a tecla ';' e, sem "Use Physical
    /// Keys" (so existe a partir do Unity 2021.x/2022.1; este jogo e 2021.3.8), o mapeamento depende da
    /// plataforma e do idioma e "nao pode ser garantido".
    /// Deducao: por isso o caractere em Input.inputString ('ç') e a fonte principal; KeyCode.Semicolon
    /// fica so como reserva.
    /// </summary>
    public static class LogicaTeclado
    {
        public static DecisaoTeclado Decidir(
            string inputString,
            bool semicolonPressionado,
            bool slashPressionado,
            bool alpha1Pressionado,
            ICollection<string> alfabeto,
            bool pontoVirgulaComoCedilha)
        {
            var nada = new DecisaoTeclado { Letra = null, Origem = "nenhuma" };
            if (alfabeto == null || alfabeto.Count == 0)
            {
                return nada;
            }

            if (!string.IsNullOrEmpty(inputString))
            {
                if (inputString.IndexOf('?') >= 0 && !slashPressionado)
                {
                    return new DecisaoTeclado { Letra = "?", Origem = "inputString '?'" };
                }

                if (inputString.IndexOf('!') >= 0 && !alpha1Pressionado)
                {
                    return new DecisaoTeclado { Letra = "!", Origem = "inputString '!'" };
                }

                bool naoAscii = false;
                for (int i = 0; i < inputString.Length; i++)
                {
                    if (inputString[i] > 127)
                    {
                        naoAscii = true;
                        break;
                    }
                }

                if (naoAscii)
                {
                    string letra = LogicaLetras.MapearEntradaTeclado(inputString, alfabeto);
                    if (!string.IsNullOrEmpty(letra))
                    {
                        return new DecisaoTeclado { Letra = letra, Origem = "inputString nao ASCII" };
                    }
                }
            }

            if (semicolonPressionado && pontoVirgulaComoCedilha && alfabeto.Contains("\u00C7"))
            {
                return new DecisaoTeclado { Letra = "\u00C7", Origem = "KeyCode.Semicolon" };
            }

            return nada;
        }

        /// <summary>Texto seguro para log: caracteres nao ASCII e de controle viram U+XXXX.</summary>
        public static string Escapar(string s)
        {
            if (s == null)
            {
                return "null";
            }

            var sb = new StringBuilder();
            foreach (char c in s)
            {
                if (c >= 32 && c < 127)
                {
                    sb.Append(c);
                }
                else
                {
                    sb.Append("U+").Append(((int)c).ToString("X4"));
                }
            }

            return sb.ToString();
        }
    }

    public static class TecladoDepuracao
    {
        private static KeyCode[] _todas;

        public static bool Ativo => Plugin.Configuracao != null && Plugin.Configuracao.DepurarTeclado.Value;

        public static void Log(string msg)
        {
            if (Ativo)
            {
                Plugin.Log?.LogInfo("[Teclado] " + msg);
            }
        }

        /// <summary>Chamado por Plugin.Update: registra toda tecla pressionada neste quadro.</summary>
        public static void Atualizar()
        {
            if (!Ativo || !Input.anyKeyDown)
            {
                return;
            }

            if (_todas == null)
            {
                _todas = (KeyCode[])Enum.GetValues(typeof(KeyCode));
            }

            var teclas = new List<string>();
            foreach (KeyCode k in _todas)
            {
                // Ignora botoes de mouse e joystick para nao poluir o log.
                if (k >= KeyCode.Mouse0)
                {
                    continue;
                }

                if (Input.GetKeyDown(k))
                {
                    teclas.Add(k.ToString());
                }
            }

            string camada = Orchestrator.I != null ? Orchestrator.I.InteractionLayer.ToString() : "?";
            Log($"anyKeyDown KeyCodes=[{string.Join(",", teclas)}] inputString='{LogicaTeclado.Escapar(Input.inputString)}' camadaDeInteracao={camada}");
        }
    }
}
