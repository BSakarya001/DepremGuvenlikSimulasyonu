using System;

namespace DepremSimulasyonu.Dialogue
{
    /// <summary>
    /// Diyalog yanıt servislerinin ortak sözleşmesi.
    /// Geri çağırma (callback) tabanlı tasarım sayesinde 5. gündeki OfflineDialogueService
    /// ve 6. gündeki asenkron LLM servisi aynı DialogueManager arayüzüyle çalışır.
    /// </summary>
    public interface IDialogueService
    {
        string ServiceName { get; }
        void RequestResponse(DialogueRequest request, Action<DialogueResponse> onCompleted);
    }
}
