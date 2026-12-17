using QRCoder;
using UnityEngine;

namespace MedTotemGames
{
    /// <summary>Gera o QR code de um link como textura, com a margem branca que os celulares precisam para ler.</summary>
    public static class QrCodeTexture
    {
        /// <summary>
        /// Um pixel por módulo: a RawImage amplia com filtro Point e o QR fica nítido em qualquer tamanho.
        /// O nível M de correção aguenta reflexo e um pouco de sujeira na tela.
        /// </summary>
        public static Texture2D Create(string text, Texture2D reuse = null)
        {
            using (var generator = new QRCodeGenerator())
            using (QRCodeData data = generator.CreateQrCode(text, QRCodeGenerator.ECCLevel.M))
            {
                var matrix = data.ModuleMatrix;
                int size = matrix.Count;
                Texture2D texture = reuse;
                if (texture == null || texture.width != size)
                {
                    if (texture != null)
                    {
                        Object.Destroy(texture);
                    }

                    texture = new Texture2D(size, size, TextureFormat.RGBA32, false)
                    {
                        filterMode = FilterMode.Point,
                        wrapMode = TextureWrapMode.Clamp,
                        name = "QR code"
                    };
                }

                var pixels = new Color32[size * size];
                var dark = new Color32(18, 22, 22, 255);
                var light = new Color32(255, 255, 255, 255);
                for (int row = 0; row < size; row++)
                {
                    // A textura começa embaixo; a matriz, em cima.
                    int offset = (size - 1 - row) * size;
                    for (int column = 0; column < size; column++)
                    {
                        pixels[offset + column] = matrix[row][column] ? dark : light;
                    }
                }

                texture.SetPixels32(pixels);
                texture.Apply(false);
                return texture;
            }
        }
    }
}
