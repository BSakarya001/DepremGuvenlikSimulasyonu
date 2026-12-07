namespace DepremSimulasyonu.Dialogue
{
    /// <summary>
    /// Oyuncunun konuşan nesneye yönelttiği hazır veya serbest metin sorusunu taşır.
    /// </summary>
    public class DialogueRequest
    {
        public DialogueContext Context;
        public string QuestionId;
        public string UserQuestionText;
        public bool IsPresetQuestion;
    }
}
