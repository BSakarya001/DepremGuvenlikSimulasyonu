using System;
using UnityEngine;

namespace DepremSimulasyonu.Interaction
{
    /// <summary>
    /// Etkileşimli Deprem Acil Durum Çantası (E tuşuyla önce içeriği incelenir, ardından tahliyeye hazırlanır/alınır).
    /// Sonraki puanlama ve deprem simülasyonu sistemine olaylar ve durum bayraklarıyla doğrudan bağlanır.
    /// </summary>
    public class EarthquakeKitInteractable : InteractableObject
    {
        public static bool IsKitInspected { get; private set; }
        public static bool IsKitCollected { get; private set; }

        public static event Action<EarthquakeKitInteractable> OnKitInspected;
        public static event Action<EarthquakeKitInteractable> OnKitCollected;

        [Header("Deprem Çantası İçerik ve Mesajları")]
        [SerializeField] private string inspectActionText = "İçeriği İncele";
        [SerializeField] private string collectActionText = "Çantayı Al (Tahliyeye Hazırla)";
        [SerializeField] private string contentsFeedbackMessage =
            "Deprem Çantası İçeriği: İçme suyu, el feneri, yedek pil, düdük, ilk yardım malzemeleri, toz maskesi ve önemli belgeler. " +
            "Not: Sarsıntı anında çanta için koşmayın; önce Çök-Kapan-Tutun yapın, tahliye aşamasında yanınıza alın.";
        [SerializeField] private string collectedFeedbackMessage =
            "Deprem çantası alındı ve tahliyeye hazır! Sarsıntı bittiğinde güvenli tahliye için yanınızda olacak.";

        private bool _inspected;
        private bool _collected;

        public bool Inspected => _inspected;
        public bool Collected => _collected;

        protected override void Awake()
        {
            base.Awake();
            _inspected = false;
            _collected = false;
            IsKitInspected = false;
            IsKitCollected = false;
            objectTitle = "Deprem Çantası";
            actionText = inspectActionText;
            isInteractable = true;
        }

        public override bool CanInteract()
        {
            return !_collected && base.CanInteract();
        }

        public override string GetInteractionPrompt()
        {
            if (_collected || !isInteractable) return string.Empty;
            string act = _inspected ? collectActionText : inspectActionText;
            return string.Format("[E] {0} - {1}", objectTitle, act);
        }

        public override void Interact()
        {
            if (!CanInteract()) return;

            if (!_inspected)
            {
                _inspected = true;
                IsKitInspected = true;
                actionText = collectActionText;

                if (InteractionManager.Instance != null)
                {
                    InteractionManager.Instance.ShowFeedbackMessage(contentsFeedbackMessage, 6.0f);
                }

                if (OnKitInspected != null)
                {
                    OnKitInspected(this);
                }
                return;
            }

            // İkinci etkileşim: çantayı al / tahliyeye hazırla
            _collected = true;
            IsKitCollected = true;
            isInteractable = false;

            if (InteractionManager.Instance != null)
            {
                InteractionManager.Instance.ShowFeedbackMessage(collectedFeedbackMessage, 4.5f);
            }

            if (OnKitCollected != null)
            {
                OnKitCollected(this);
            }

            // Görsel ve collider'ı temiz şekilde gizle (tekrarlı etkileşimde hata oluşmaz)
            Collider[] cols = GetComponentsInChildren<Collider>(true);
            for (int i = 0; i < cols.Length; i++)
            {
                if (cols[i] != null) cols[i].enabled = false;
            }
            Renderer[] rends = GetComponentsInChildren<Renderer>(true);
            for (int i = 0; i < rends.Length; i++)
            {
                if (rends[i] != null) rends[i].enabled = false;
            }

            // Alınmış çanta üzerinde Rigidbody varsa fiziksel olarak da dondur
            Rigidbody rb = GetComponent<Rigidbody>();
            if (rb != null)
            {
                if (!rb.isKinematic)
                {
                    rb.velocity = Vector3.zero;
                    rb.angularVelocity = Vector3.zero;
                }
                rb.isKinematic = true;
            }
        }

        /// <summary>
        /// F7 senaryo sıfırlamasında deprem çantasının görsel, collider ve etkileşim durumunu başlangıca döndürür.
        /// </summary>
        public void ResetKitState()
        {
            _inspected = false;
            _collected = false;
            IsKitInspected = false;
            IsKitCollected = false;
            objectTitle = "Deprem Çantası";
            actionText = inspectActionText;
            isInteractable = true;

            Collider[] cols = GetComponentsInChildren<Collider>(true);
            for (int i = 0; i < cols.Length; i++)
            {
                if (cols[i] != null) cols[i].enabled = true;
            }
            Renderer[] rends = GetComponentsInChildren<Renderer>(true);
            for (int i = 0; i < rends.Length; i++)
            {
                if (rends[i] != null) rends[i].enabled = true;
            }
        }
    }
}
