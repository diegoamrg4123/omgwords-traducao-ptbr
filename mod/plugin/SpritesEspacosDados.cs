// Arquivo gerado automaticamente por scripts/gerar_sprites_espacos.py.
// Fonte de origem: Jersey 10 Regular (SIL OFL 1.1, mod/fontes/Jersey10-Regular.ttf).
// Nao editar manualmente; rode python -I scripts/gerar_sprites_espacos.py para atualizar.

using System;

namespace OmgWordsPtBr
{
    public static class SpritesEspacosDados
    {
        public const int Largura = 83;
        public const int Altura = 82;

        internal const string RelicFrameSpotPngBase64 =
            "iVBORw0KGgoAAAANSUhEUgAAAFMAAABSCAYAAAAo7uilAAABUUlEQVR42u3dQY6DIBgGUCTckTNyys5qktbRCooRnfetGkotff0h"
            + "xIVMYTmvIFuZthogHkCNIA/nNccE2QE0cug731Vlp6hMmDBhCkyYMAUmTJgwBSZMmAITJkyYAhMmTIEJEyZMgQkTpsCECVNgwoQJ"
            + "U2DChCkwYcKEKTBhwhSYMGHCFJgwYQpMmDBh3js5Z5hPgwwhhHTljy6l7LpOKeXjde9x7r1mGqGy9gy+J+KtKnMJYKlal9pq0b5N"
            + "+bVKfv9MKeXPd7WOJ46+/uWcV+F/23utnTXXXBvP5dN8T/We9dmaCty6ZhoF7glJo21lRtrutI4lXj3Y0faKR/7UNNp6ONrUb1mH"
            + "010qogb5jGWkpX8csQLm7VuQ8/eX+tf0OdI/hAc/wHm+IXejI3i0ePjP9zMnDH0K0zQ/Yc1UnR1OXonfzreRtiNsJocr9Ttc6Qfk"
            + "tXDbNcKJ9wAAAABJRU5ErkJggg==";

        internal const string BoonFrameSpotPngBase64 =
            "iVBORw0KGgoAAAANSUhEUgAAAFMAAABSCAYAAAAo7uilAAABRUlEQVR42u3dQQ6DIBQFQDDe0TNyynZlYgyCVEywzlsqhTj9IOmi"
            + "xJDPJ0gtsXYB4gXUCeTlfPaYIDuAThz6zndV2SkqEyZMmAITJkyBCRMmTIEJE6bAhAkTpsCECVNgwoQJU2DChCkwYcIUmDBhwhSY"
            + "MGEKTJgwYQpMmDAFJkyYMAUmTJgCEyZMmM/Ksiww/x0yhBDmEXFSSodtc/dqfaeUmj//OMwaxPbB70T4K8wV6qhSc9f3uLUlYNs+"
            + "92XtK/nsuMOumaXpnbu+3juzlm7bX1mCSv3Mo0+dFuCjSrt7XPvMt7yARtkStY47vRmytOb+Mu78FLje62EOMrdOtow7P6X6erXJ"
            + "gZa2PC19TqO+wdeH2z9krXpaNvhHY/zapz9w9hMczFdgRgxdElXmDdNcdXY4eWUqnW8jbUfYRIcr9Ttc6QsJ1nLbEHN1WgAAAABJ"
            + "RU5ErkJggg==";

        public static byte[] ObterRelicFrameSpotPng() => Convert.FromBase64String(RelicFrameSpotPngBase64);
        public static byte[] ObterBoonFrameSpotPng() => Convert.FromBase64String(BoonFrameSpotPngBase64);
    }
}
