using System;
using System.Collections.Generic;
using UnityEngine;

namespace MedTotemGames.MedFraturaRaioX
{
    /// <summary>
    /// Estrutura do JSON "fratura_raiox_dataset.json" (Resources/FraturaRaioX).
    /// Coordenadas normalizadas (0..1) com origem no canto SUPERIOR esquerdo da imagem.
    /// </summary>
    [Serializable]
    public class FractureDataset
    {
        public string description;
        public int version;
        public List<FractureImageData> images = new List<FractureImageData>();

        public static FractureDataset LoadFromResources(string resourcePath)
        {
            TextAsset asset = Resources.Load<TextAsset>(resourcePath);
            if (asset == null)
            {
                Debug.LogError($"[FraturaRaioX] JSON não encontrado em Resources/{resourcePath}");
                return null;
            }

            FractureDataset dataset = JsonUtility.FromJson<FractureDataset>(asset.text);
            if (dataset == null || dataset.images == null || dataset.images.Count == 0)
                Debug.LogError("[FraturaRaioX] JSON vazio ou inválido.");
            return dataset;
        }
    }

    [Serializable]
    public class FractureImageData
    {
        [Tooltip("Identificador (nome do arquivo sem extensão).")]
        public string id;
        [Tooltip("Caminho dentro de Resources, sem extensão.")]
        public string resourcePath;
        public bool fractured;
        [Tooltip("Tamanho original (px) usado na anotação.")]
        public int width;
        public int height;
        public List<FractureRegion> fractures = new List<FractureRegion>();
    }

    [Serializable]
    public class FractureRegion
    {
        // Bounding box normalizada (origem no topo-esquerdo).
        public float x;
        public float y;
        public float width;
        public float height;
        // Contorno (máscara) normalizado da fratura. Pode estar vazio.
        public List<NormalizedPoint> polygon = new List<NormalizedPoint>();

        public Rect Rect => new Rect(x, y, width, height);
        public Vector2 Center => new Vector2(x + width * 0.5f, y + height * 0.5f);
    }

    [Serializable]
    public struct NormalizedPoint
    {
        public float x;
        public float y;

        public Vector2 ToVector2() => new Vector2(x, y);
    }
}
