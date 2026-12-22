using System;
using System.IO;
using Xunit;

namespace OmgWordsPtBr.Tests
{
    public class NumerosSpritesTests
    {
        [Theory]
        [InlineData(0, "<mspace=0.6em>0")]
        [InlineData(42, "<mspace=0.6em>42")]
        [InlineData(999, "<mspace=0.6em>999")]
        [InlineData(1000, "<mspace=0.6em>1<mspace=0.3em>.<mspace=0.6em>000")]
        [InlineData(1100, "<mspace=0.6em>1<mspace=0.3em>.<mspace=0.6em>100")]
        [InlineData(12345, "<mspace=0.6em>12<mspace=0.3em>.<mspace=0.6em>345")]
        [InlineData(1234567, "<mspace=0.6em>1<mspace=0.3em>.<mspace=0.6em>234<mspace=0.3em>.<mspace=0.6em>567")]
        [InlineData(10000000, "10 Million")]
        [InlineData(25000000, "25 Million")]
        public void FormatarGrande_Int_UsaPontoDeMilhar(int entrada, string esperado)
        {
            Assert.Equal(esperado, LogicaNumeros.FormatarGrande(entrada));
        }

        [Theory]
        [InlineData(0f, "<mspace=0.6em>0")]
        [InlineData(999f, "<mspace=0.6em>999")]
        [InlineData(1100f, "<mspace=0.6em>1<mspace=0.3em>.<mspace=0.6em>100")]
        [InlineData(1234567f, "<mspace=0.6em>1<mspace=0.3em>.<mspace=0.6em>234<mspace=0.3em>.<mspace=0.6em>567")]
        [InlineData(12500000f, "12,5 Million")]
        [InlineData(1500000000f, "1,5 Billion")]
        [InlineData(2750000000000f, "2,75 Trillion")]
        [InlineData(float.PositiveInfinity, "Infinity")]
        [InlineData(float.NaN, "Infinity")]
        public void FormatarGrande_Float_UsaPontoDeMilharEVirgulaDecimal(float entrada, string esperado)
        {
            Assert.Equal(esperado, LogicaNumeros.FormatarGrande(entrada));
        }

        [Fact]
        public void FormatarGrande_FloatMilhoes_CasaComPadroesReais()
        {
            string pastaTrad = AuxiliarCaminhos.CaminhoDadosMod("traducoes");
            if (!Directory.Exists(pastaTrad))
            {
                return;
            }

            MotorTraducao motor = MotorTraducao.CarregarDePasta(pastaTrad);
            string fmt = LogicaNumeros.FormatarGrande(12500000f);
            Assert.Equal("12,5 Million", fmt);
            Assert.Equal("12,5 Milhões", motor.Traduzir(fmt));

            string meta = "Score\n<size=2.5px>" + LogicaNumeros.FormatarGrande(1100f) + "\n<size=1.5px><mspace=0em>To Earn $5";
            Assert.Equal("Meta\n<size=2.5px><mspace=0.6em>1<mspace=0.3em>.<mspace=0.6em>100\n<size=1.5px><mspace=0em>Ganha $5", motor.Traduzir(meta));
        }

        [Fact]
        public void SpritesEspacosDados_PngsEmbutidosValidosComDimensoes83x82()
        {
            byte[] relic = SpritesEspacosDados.ObterRelicFrameSpotPng();
            byte[] boon = SpritesEspacosDados.ObterBoonFrameSpotPng();

            VerificarCabecalhoPng(relic, 83, 82);
            VerificarCabecalhoPng(boon, 83, 82);
        }

        private static void VerificarCabecalhoPng(byte[] bytes, int larguraEsperada, int alturaEsperada)
        {
            Assert.NotNull(bytes);
            Assert.True(bytes.Length >= 24);
            // Assinatura PNG: 89 50 4E 47 0D 0A 1A 0A
            Assert.Equal(0x89, bytes[0]);
            Assert.Equal(0x50, bytes[1]);
            Assert.Equal(0x4E, bytes[2]);
            Assert.Equal(0x47, bytes[3]);

            // Dimensoes no chunk IHDR (big-endian bytes 16..23)
            int w = (bytes[16] << 24) | (bytes[17] << 16) | (bytes[18] << 8) | bytes[19];
            int h = (bytes[20] << 24) | (bytes[21] << 16) | (bytes[22] << 8) | bytes[23];
            Assert.Equal(larguraEsperada, w);
            Assert.Equal(alturaEsperada, h);
        }
    }
}
