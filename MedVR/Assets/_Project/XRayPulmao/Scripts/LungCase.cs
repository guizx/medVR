using System;
using System.Collections.Generic;
using MedTotemGames.MedFraturaRaioX;
using UnityEngine;

namespace MedTotemGames.MedPulmaoRaioX
{
    /// <summary>Falas por achado (Resources/PulmaoRaioX/pulmao_falas.json).</summary>
    [Serializable]
    public class LungSpeechDatabase
    {
        public string description;
        public List<LungSpeechCase> cases = new List<LungSpeechCase>();

        public LungSpeechCase Get(string finding)
        {
            foreach (LungSpeechCase c in cases)
                if (c.finding == finding) return c;
            return null;
        }
    }

    [Serializable]
    public class LungSpeechCase
    {
        public string finding;
        public string emergencyCode = "Verde";
        public string[] triage;
        public string[] phrases;
    }

    /// <summary>Um caso sorteado: imagem + achado + fala do paciente com a localização do problema.</summary>
    public class LungCase
    {
        public LungImageData Image;
        public LungFinding Finding;
        public string Phrase;
        public string Triage;
        public DiseaseData.EmergencyCodeType EmergencyCode;

        public const string DatasetPath = "PulmaoRaioX/pulmao_raiox_dataset";
        public const string SpeechPath = "PulmaoRaioX/pulmao_falas";

        private static LungDataset dataset;
        private static LungSpeechDatabase speech;
        private static string lastImageId;

        public static LungDataset Dataset
        {
            get
            {
                if (dataset == null) dataset = LungDataset.LoadFromResources(DatasetPath);
                return dataset;
            }
        }

        private static LungSpeechDatabase Speech
        {
            get
            {
                if (speech != null) return speech;
                TextAsset asset = Resources.Load<TextAsset>(SpeechPath);
                speech = asset != null ? JsonUtility.FromJson<LungSpeechDatabase>(asset.text) : new LungSpeechDatabase();
                if (asset == null) Debug.LogError($"[PulmaoRaioX] Falas não encontradas em Resources/{SpeechPath}");
                return speech;
            }
        }

        /// <summary>Sorteia uma imagem (sorteia o achado primeiro, para não pender para os mais frequentes).</summary>
        /// <param name="sex">"F" ou "M": usa só imagens marcadas com esse sexo, se houver alguma; senão usa todas.</param>
        /// <param name="includeNormal">false = só imagens com achado (o jogador sempre precisa marcar uma área).</param>
        public static LungCase CreateRandom(string sex = null, bool includeNormal = false)
        {
            LungDataset ds = Dataset;
            if (ds == null || ds.images.Count == 0) return null;

            var candidates = new List<LungImageData>();
            foreach (LungImageData img in ds.images)
                if (includeNormal || !img.IsNormal) candidates.Add(img);

            if (!string.IsNullOrEmpty(sex))
            {
                var sameSex = candidates.FindAll(i => string.Equals(i.sex, sex, StringComparison.OrdinalIgnoreCase));
                if (sameSex.Count > 0) candidates = sameSex;
            }
            if (candidates.Count == 0) return null;

            var byFinding = new Dictionary<string, List<LungImageData>>();
            foreach (LungImageData img in candidates)
            {
                if (img.id == lastImageId && candidates.Count > 1) continue;
                if (!byFinding.TryGetValue(img.finding, out List<LungImageData> list))
                    byFinding[img.finding] = list = new List<LungImageData>();
                list.Add(img);
            }
            var keys = new List<string>(byFinding.Keys);
            List<LungImageData> pool = byFinding[keys[UnityEngine.Random.Range(0, keys.Count)]];
            return Create(pool[UnityEngine.Random.Range(0, pool.Count)]);
        }

        public static LungCase Create(LungImageData image)
        {
            lastImageId = image.id;
            LungSpeechCase s = Speech.Get(image.finding);
            var c = new LungCase
            {
                Image = image,
                Finding = Dataset.GetFinding(image.finding),
                Triage = Pick(s?.triage, "Raio-X de tórax solicitado."),
                Phrase = Pick(s?.phrases, "Doutor, estou sentindo um incômodo {local}.").Replace("{local}", DescribeLocation(image)),
                EmergencyCode = DiseaseData.EmergencyCodeType.Verde
            };
            if (s != null && Enum.TryParse(s.emergencyCode, true, out DiseaseData.EmergencyCodeType code)) c.EmergencyCode = code;
            return c;
        }

        /// <summary>
        /// Região do achado em palavras, do ponto de vista do paciente.
        /// Raio-X em PA: o lado esquerdo da imagem é o lado direito do paciente.
        /// </summary>
        public static string DescribeLocation(LungImageData image)
        {
            if (image.regions == null || image.regions.Count == 0) return "no peito";

            // Só o lado (o aluno descobre a altura). Achado central não dá lado.
            float xMin = 1f, xMax = 0f;
            foreach (FractureRegion r in image.regions)
            {
                xMin = Mathf.Min(xMin, r.x);
                xMax = Mathf.Max(xMax, r.x + r.width);
            }
            float cx = (xMin + xMax) * 0.5f;
            return cx < 0.44f ? "do lado direito do peito"
                : cx > 0.56f ? "do lado esquerdo do peito"
                : "no peito";
        }

        private static string Pick(string[] options, string fallback)
        {
            if (options == null || options.Length == 0) return fallback;
            return options[UnityEngine.Random.Range(0, options.Length)];
        }

        /// <summary>DiseaseData em memória para o fluxo existente (triagem, código e a fala sem áudio).</summary>
        public DiseaseData ToDiseaseData()
        {
            var d = ScriptableObject.CreateInstance<DiseaseData>();
            d.name = "Pulmao_" + Image.id;
            d.DiseaseName = Finding != null ? Finding.name : Image.finding;
            d.DiseaseTriage = new[] { Triage };
            d.EmergencyCode = EmergencyCode;
            d.Phrases = new List<PatientPhrase> { new PatientPhrase { Phrase = Phrase, Options = new SymptomOption[0] } };
            return d;
        }
    }
}
