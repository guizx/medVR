using System;
using System.Collections.Generic;
using MedTotemGames.MedFraturaRaioX;
using UnityEngine;

namespace MedTotemGames.MedPulmaoRaioX
{
    /// <summary>
    /// Estrutura do JSON "pulmao_raiox_dataset.json" (Resources/PulmaoRaioX), gerado a partir do ChestX-Det.
    /// Coordenadas normalizadas (0..1) com origem no canto SUPERIOR esquerdo da imagem.
    /// </summary>
    [Serializable]
    public class LungDataset
    {
        public const string NormalKey = "normal";

        public string description;
        public int version;
        [Tooltip("Catálogo de achados (nome e descrição). 'playable' = existe imagem para ele; os outros só aparecem como alternativa errada.")]
        public List<LungFinding> findings = new List<LungFinding>();
        public List<LungImageData> images = new List<LungImageData>();

        public LungFinding GetFinding(string key)
        {
            foreach (LungFinding f in findings)
                if (f.key == key) return f;
            return null;
        }

        public static LungDataset LoadFromResources(string resourcePath)
        {
            TextAsset asset = Resources.Load<TextAsset>(resourcePath);
            if (asset == null)
            {
                Debug.LogError($"[PulmaoRaioX] JSON não encontrado em Resources/{resourcePath}");
                return null;
            }

            LungDataset dataset = JsonUtility.FromJson<LungDataset>(asset.text);
            if (dataset == null || dataset.images == null || dataset.images.Count == 0)
                Debug.LogError("[PulmaoRaioX] JSON vazio ou inválido.");
            return dataset;
        }
    }

    [Serializable]
    public class LungFinding
    {
        public string key;
        public string name;
        public bool playable;
        public string description;
    }

    [Serializable]
    public class LungImageData
    {
        [Tooltip("Identificador (nome do arquivo sem extensão).")]
        public string id;
        [Tooltip("Caminho dentro de Resources, sem extensão.")]
        public string resourcePath;
        [Tooltip("Chave do achado em LungDataset.findings ('normal' = sem problema).")]
        public string finding;
        [Tooltip("Sexo do paciente da imagem: \"F\", \"M\" ou vazio (desconhecido). Usado para casar com o personagem.")]
        public string sex;
        [Tooltip("Tamanho original (px) usado na anotação.")]
        public int width;
        public int height;
        public List<FractureRegion> regions = new List<FractureRegion>();

        public bool IsNormal => finding == LungDataset.NormalKey;
    }
}
