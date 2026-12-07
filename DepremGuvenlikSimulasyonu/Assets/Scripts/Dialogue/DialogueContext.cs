using DepremSimulasyonu.Earthquake;

namespace DepremSimulasyonu.Dialogue
{
    /// <summary>
    /// Konuşan nesnenin kimlik, oda, sabitleme ve simülasyon aşaması bağlamı.
    /// Hem OfflineDialogueService hem de 6. günde eklenecek LLM servisi tarafından ortak kullanılır.
    /// </summary>
    public class DialogueContext
    {
        public string ObjectId;
        public string ObjectDisplayName;
        public string ObjectCategory;
        public string RoomName;
        public bool IsSecured;
        public bool IsKitCollected;
        public bool IsExitPathCleared;
        public EarthquakePhase CurrentPhase;
        public string GreetingMessage;
        public string[] SuggestedQuestions;
    }
}
