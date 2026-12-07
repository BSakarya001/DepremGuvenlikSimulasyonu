using System;
using UnityEngine;
using DepremSimulasyonu.Earthquake;

namespace DepremSimulasyonu.Interaction
{
    /// <summary>
    /// Deprem öncesi çıkış kapısı güvenliğini öğreten, E tuşuyla güvenli kenara kaldırılabilen çıkış engeli.
    /// Engel kaldırıldığında geçiş fiziksel olarak açılır; tekrarlı etkileşimlerde hata oluşmaz.
    /// </summary>
    public class ExitObstacleInteractable : InteractableObject
    {
        public static bool IsExitPathCleared { get; private set; }
        public static event Action<ExitObstacleInteractable> OnObstacleCleared;

        [Header("Çıkış Engeli Ayarları")]
        [SerializeField] private Vector3 clearedLocalPosition = new Vector3(+0.9200f, 0.0000f, -2.8200f);
        [SerializeField] private Vector3 clearedLocalEulerAngles = Vector3.zero;
        [SerializeField] private string clearActionText = "Güvenli Kenara Kaldır (Yolu Aç)";
        [SerializeField] private string clearedActionText = "Güvenli Kenarda (İncele)";
        [SerializeField] private string clearedFeedbackMessage =
            "Harika! Çıkış kapısı önündeki koli güvenli kenara kaldırıldı. Deprem sonrası hızlı tahliye için çıkış yolları daima açık tutulmalıdır.";
        [SerializeField] private string alreadyClearedFeedbackMessage =
            "Bu koli güvenli kenara alındı; ana çıkış kapısı önü tamamen açık.";

        private bool _isCleared;
        private Vector3 _initialLocalPosition;
        private Quaternion _initialLocalRotation;

        public bool IsCleared => _isCleared;

        protected override void Awake()
        {
            base.Awake();
            _initialLocalPosition = transform.localPosition;
            _initialLocalRotation = transform.localRotation;
            _isCleared = false;
            IsExitPathCleared = false;
            objectTitle = "Çıkış Yolundaki Koli";
            actionText = clearActionText;
            isInteractable = true;
        }

        /// <summary>
        /// F7 senaryo sıfırlamasında çıkış engelini başlangıç konumuna ve durumuna döndürür.
        /// </summary>
        public void ResetObstacleState()
        {
            _isCleared = false;
            IsExitPathCleared = false;
            objectTitle = "Çıkış Yolundaki Koli";
            actionText = clearActionText;
            isInteractable = true;

            transform.localPosition = _initialLocalPosition;
            transform.localRotation = _initialLocalRotation;
            Physics.SyncTransforms();
        }

        public void ConfigureClearedTransform(Vector3 targetLocalPos, Vector3 targetLocalEuler)
        {
            clearedLocalPosition = targetLocalPos;
            clearedLocalEulerAngles = targetLocalEuler;
        }

        public override string GetInteractionPrompt()
        {
            if (!isInteractable) return string.Empty;
            if (!_isCleared && IsShakingNow())
            {
                return string.Format("[E] {0} - (Sarsıntıda Kaldırılamaz)", objectTitle);
            }
            string act = _isCleared ? clearedActionText : clearActionText;
            return string.Format("[E] {0} - {1}", objectTitle, act);
        }

        public override void Interact()
        {
            if (!CanInteract()) return;

            if (_isCleared)
            {
                if (InteractionManager.Instance != null)
                {
                    InteractionManager.Instance.ShowFeedbackMessage(alreadyClearedFeedbackMessage, 3.5f);
                }
                return;
            }

            if (IsShakingNow())
            {
                if (InteractionManager.Instance != null)
                {
                    InteractionManager.Instance.ShowFeedbackMessage(
                        "Deprem sırasında koli kaldırmaya çalışmayın! Önce Çök-Kapan-Tutun ile kendinizi koruyun.",
                        4.5f);
                }
                return;
            }

            _isCleared = true;
            IsExitPathCleared = true;
            objectTitle = "Taşınmış Koli";
            actionText = clearedActionText;

            // Engeli ve collider'ını güvenli kenar konumuna taşıyarak çıkış yolunu fiziksel olarak aç
            transform.localPosition = clearedLocalPosition;
            transform.localRotation = Quaternion.Euler(clearedLocalEulerAngles);
            Physics.SyncTransforms();

            if (InteractionManager.Instance != null)
            {
                InteractionManager.Instance.ShowFeedbackMessage(clearedFeedbackMessage, 5.0f);
            }

            if (OnObstacleCleared != null)
            {
                OnObstacleCleared(this);
            }
        }

        private static bool IsShakingNow()
        {
            return EarthquakeManager.Instance != null &&
                   EarthquakeManager.Instance.CurrentPhase == EarthquakePhase.Shaking;
        }
    }
}
