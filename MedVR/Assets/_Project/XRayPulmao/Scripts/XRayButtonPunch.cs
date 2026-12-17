using DG.Tweening;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace MedTotemGames.MedFraturaRaioX
{
    /// <summary>Pequeno "punch" de escala ao clicar num botão (feedback visual).</summary>
    [RequireComponent(typeof(Button))]
    public class XRayButtonPunch : MonoBehaviour, IPointerClickHandler
    {
        [SerializeField] private float punch = 0.08f;
        [SerializeField] private float duration = 0.25f;

        private Button button;

        private void Awake() => button = GetComponent<Button>();

        public void OnPointerClick(PointerEventData eventData)
        {
            if (button != null && !button.IsInteractable()) return;
            transform.DOKill(true);
            transform.DOPunchScale(Vector3.one * punch, duration, 8, 0.8f);
        }

        private void OnDestroy() => transform.DOKill();
    }
}
