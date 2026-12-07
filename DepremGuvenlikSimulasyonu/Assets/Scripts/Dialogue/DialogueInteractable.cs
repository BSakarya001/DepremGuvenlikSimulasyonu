using UnityEngine;
using DepremSimulasyonu.Earthquake;
using DepremSimulasyonu.Interaction;

namespace DepremSimulasyonu.Dialogue
{
    /// <summary>
    /// Mevcut etkileşimli nesnelere (Gardırop, Monitör, TV, Kitaplık, Üst Dolap, Deprem Çantası, Ana Çıkış Kapısı)
    /// F tuşuyla eğitici diyalog başlatma yeteneği kazandırır. Mevcut E etkileşimini bozmaz.
    /// </summary>
    public class DialogueInteractable : MonoBehaviour
    {
        [Header("Konuşan Nesne Kimliği")]
        [SerializeField] private string objectId = "object_default";
        [SerializeField] private string objectDisplayName = "Nesne";
        [SerializeField] private string objectCategory = "General";
        [SerializeField] private string roomName = "Ev";

        [Header("Karşılama ve Hazır Sorular")]
        [SerializeField, TextArea(2, 4)] private string greetingMessage =
            "Merhaba! Deprem güvenliği hakkında bana soru sorabilirsin.";
        [SerializeField] private string[] presetQuestionIds = new[]
        {
            "q_why_dangerous",
            "q_how_secure",
            "q_during_quake"
        };
        [SerializeField] private string[] presetQuestionTexts = new[]
        {
            "Deprem sırasında neden tehlikelisin?",
            "Seni nasıl güvenli hâle getirebilirim?",
            "Deprem başladığında ne yapmalıyım?"
        };

        private SecurableObject securableObject;
        private EarthquakeKitInteractable kitInteractable;

        public string ObjectId => objectId;
        public string ObjectDisplayName => objectDisplayName;
        public string ObjectCategory => objectCategory;
        public string RoomName => roomName;
        public string[] PresetQuestionIds => presetQuestionIds;
        public string[] PresetQuestionTexts => presetQuestionTexts;

        private void Awake()
        {
            securableObject = GetComponent<SecurableObject>();
            kitInteractable = GetComponent<EarthquakeKitInteractable>();
        }

        public void ConfigureDialogueProfile(
            string id,
            string displayName,
            string category,
            string room,
            string greeting,
            string[] questionIds,
            string[] questionTexts)
        {
            objectId = id;
            objectDisplayName = displayName;
            objectCategory = category;
            roomName = room;
            greetingMessage = greeting;
            presetQuestionIds = questionIds;
            presetQuestionTexts = questionTexts;
        }

        public bool CanStartDialogue()
        {
            if (!gameObject.activeInHierarchy)
            {
                return false;
            }

            if (DialogueManager.Instance == null || !DialogueManager.Instance.IsDialogueSystemEnabled)
            {
                return false;
            }

            if (kitInteractable != null && kitInteractable.Collected)
            {
                return false;
            }

            if (EarthquakeManager.Instance != null &&
                EarthquakeManager.Instance.CurrentPhase == EarthquakePhase.Shaking)
            {
                return false;
            }

            return true;
        }

        public string GetTalkPromptText()
        {
            return string.Format("[F] {0} - Konuş", objectDisplayName);
        }

        public DialogueContext BuildContext()
        {
            if (securableObject == null) securableObject = GetComponent<SecurableObject>();

            EarthquakePhase phase = EarthquakeManager.Instance != null
                ? EarthquakeManager.Instance.CurrentPhase
                : EarthquakePhase.Preparation;

            return new DialogueContext
            {
                ObjectId = objectId,
                ObjectDisplayName = objectDisplayName,
                ObjectCategory = objectCategory,
                RoomName = roomName,
                IsSecured = securableObject != null && securableObject.IsSecured,
                IsKitCollected = EarthquakeKitInteractable.IsKitCollected,
                IsExitPathCleared = ExitObstacleInteractable.IsExitPathCleared,
                CurrentPhase = phase,
                GreetingMessage = greetingMessage,
                SuggestedQuestions = presetQuestionTexts != null ? presetQuestionTexts : new string[0]
            };
        }
    }
}
