using System;
using UnityEngine;
using DepremSimulasyonu.Earthquake;

namespace DepremSimulasyonu.Interaction
{
    /// <summary>
    /// Deprem öncesi hazırlık aşamasında E tuşuyla incelenip duvara/zemine sabitlenebilen riskli mobilya sınıfı.
    /// Dekoratif L-braketten bağımsız olarak gerçek sabitleme durumunu (IsSecured) tutar.
    /// </summary>
    public class SecurableObject : InteractableObject
    {
        public static bool IsSecuringEnabled = true;
        public static event Action<SecurableObject> OnObjectSecured;

        [Header("Sabitleme Ayarları")]
        [SerializeField] private string riskExplanationMessage =
            "Bu eşya sabitlenmemiş; deprem sırasında devrilerek yaralanma veya kaçış yolunu kapatma riski oluşturur. Sabitlemek için tekrar [E] tuşuna bas.";
        [SerializeField] private string securedFeedbackMessage =
            "Eşya güvenli şekilde sabitlendi! Deprem sarsıntısında devrilmeyecek.";
        [SerializeField] private string alreadySecuredMessage =
            "Bu eşya zaten güvenli şekilde sabitlenmiş durumda.";
        [SerializeField] private string shakingBlockedMessage =
            "Deprem sırasında eşya sabitlemeye çalışmayın! Hemen sağlam bir masanın altında Çök-Kapan-Tutun yapın.";
        [SerializeField] private string postQuakeMessage =
            "Sarsıntı sona erdi. Eşya sabitleme işlemi deprem öncesi hazırlık aşamasında yapılmalıdır.";

        private bool hasInspectedRisk;
        private bool isSecured;
        private Rigidbody cachedRigidbody;

        public string ObjectTitle => objectTitle;
        public bool IsSecured => isSecured;
        public bool HasInspectedRisk => hasInspectedRisk;

        protected override void Awake()
        {
            base.Awake();
            cachedRigidbody = GetComponent<Rigidbody>();
            hasInspectedRisk = false;
            isSecured = false;
        }

        public void ConfigureSecurable(string title, string riskMessage, string securedMessage)
        {
            objectTitle = title;
            actionText = "Riski İncele";
            riskExplanationMessage = riskMessage;
            securedFeedbackMessage = securedMessage;
            inspectionFeedbackMessage = riskMessage;
            isInteractable = true;
        }

        public void ResetSecuredState()
        {
            hasInspectedRisk = false;
            isSecured = false;
            actionText = "Riski İncele";
        }

        public override string GetInteractionPrompt()
        {
            if (!CanInteract())
            {
                return string.Empty;
            }

            EarthquakePhase phase = EarthquakeManager.Instance != null
                ? EarthquakeManager.Instance.CurrentPhase
                : EarthquakePhase.Preparation;

            if (isSecured)
            {
                return string.Format("[E] {0} - Sabitlendi (Kontrol Et)", objectTitle);
            }

            if (phase == EarthquakePhase.Preparation)
            {
                if (!IsSecuringEnabled)
                {
                    return string.Format("[E] {0} - İncele", objectTitle);
                }

                string verb = hasInspectedRisk ? "Duvara Sabitle" : "Riski İncele";
                return string.Format("[E] {0} - {1}", objectTitle, verb);
            }

            if (phase == EarthquakePhase.Shaking)
            {
                return string.Format("[E] {0} - (Sarsıntıda Sabitlenemez)", objectTitle);
            }

            return string.Format("[E] {0} - İncele", objectTitle);
        }

        public override void Interact()
        {
            if (!CanInteract())
            {
                return;
            }

            EarthquakePhase phase = EarthquakeManager.Instance != null
                ? EarthquakeManager.Instance.CurrentPhase
                : EarthquakePhase.Preparation;

            if (isSecured)
            {
                ShowMessage(alreadySecuredMessage, 3.5f);
                return;
            }

            if (phase == EarthquakePhase.Shaking)
            {
                ShowMessage(shakingBlockedMessage, 4.5f);
                return;
            }

            if (phase != EarthquakePhase.Preparation)
            {
                ShowMessage(postQuakeMessage, 4.0f);
                return;
            }

            if (!IsSecuringEnabled)
            {
                ShowMessage(
                    string.Format("{0}: Bu aşamada mobilya sabitleme devre dışı. Sabitlenmemiş eşyaların depremdeki etkisini gözlemleyeceksin.", objectTitle),
                    4.5f);
                return;
            }

            if (!hasInspectedRisk)
            {
                hasInspectedRisk = true;
                actionText = "Duvara Sabitle";
                ShowMessage(riskExplanationMessage, 5.5f);
                return;
            }

            // İkinci E basışında eşyayı gerçek durum olarak sabitle (tekrarlı ödüllendirme olmaz)
            isSecured = true;
            actionText = "Sabitlendi";

            if (cachedRigidbody == null)
            {
                cachedRigidbody = GetComponent<Rigidbody>();
            }
            if (cachedRigidbody != null)
            {
                if (!cachedRigidbody.isKinematic)
                {
                    cachedRigidbody.velocity = Vector3.zero;
                    cachedRigidbody.angularVelocity = Vector3.zero;
                }
                cachedRigidbody.isKinematic = true;
            }

            ShowMessage(securedFeedbackMessage, 4.5f);

            if (OnObjectSecured != null)
            {
                OnObjectSecured(this);
            }
        }

        private static void ShowMessage(string message, float duration)
        {
            if (!string.IsNullOrEmpty(message) && InteractionManager.Instance != null)
            {
                InteractionManager.Instance.ShowFeedbackMessage(message, duration);
            }
        }
    }
}
