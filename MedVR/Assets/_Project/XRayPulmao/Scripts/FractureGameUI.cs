using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace MedTotemGames.MedFraturaRaioX
{
    /// <summary>
    /// Referências da UI do Fratura Raio X (prefab pbFraturaRaioXUI). Pode ser editada livremente no Editor:
    /// o <see cref="FractureGameManager"/> só usa estas referências e liga os eventos em tempo de execução.
    /// Para recriar do zero: menu MedGames > Fratura Raio X > Criar prefab da UI na cena.
    /// </summary>
    public class FractureGameUI : MonoBehaviour
    {
        [Header("Cabeçalho")]
        [SerializeField] internal CanvasGroup headerGroup;
        [SerializeField] internal TextMeshProUGUI counterText;
        [SerializeField] internal TextMeshProUGUI questionText;

        [Header("Resultado")]
        [SerializeField] internal RectTransform resultBanner;
        [SerializeField] internal TextMeshProUGUI resultTitle;
        [SerializeField] internal TextMeshProUGUI resultDetail;

        [Header("Visualizador")]
        [SerializeField] internal Image viewerFrame;
        [SerializeField] internal XRayViewer viewer;
        [SerializeField] internal Button annotationToggleButton;
        [SerializeField] internal TextMeshProUGUI annotationToggleLabel;

        [Header("Suspense")]
        [SerializeField] internal CanvasGroup suspenseGroup;
        [SerializeField] internal TextMeshProUGUI suspenseText;
        [SerializeField] internal RectTransform scanLine;

        [Header("Ferramentas")]
        [SerializeField] internal CanvasGroup toolsGroup;
        [SerializeField] internal Button zoomOutButton;
        [SerializeField] internal Button zoomInButton;
        [SerializeField] internal Button rotateButton;
        [SerializeField] internal Button flipButton;
        [SerializeField] internal Button invertButton;
        [SerializeField] internal Button resetButton;
        [SerializeField] internal Slider brightnessSlider;
        [SerializeField] internal Slider contrastSlider;

        [Header("Respostas")]
        [SerializeField] internal CanvasGroup answerGroup;
        [SerializeField] internal Button yesButton;
        [SerializeField] internal Button noButton;
        [SerializeField] internal Button confirmButton;
        [SerializeField] internal Button nextButton;
        [SerializeField] internal TextMeshProUGUI nextButtonLabel;
    }
}
