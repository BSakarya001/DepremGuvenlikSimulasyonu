namespace DepremSimulasyonu.Dialogue
{
    /// <summary>
    /// Diyalog servisinden dönen standart yanıt modeli.
    /// </summary>
    public class DialogueResponse
    {
        public bool IsSuccess;
        public bool IsRecognizedQuestion;
        public string ResolvedTopicId;
        public string AnswerText;
        public string[] SuggestedFollowUpQuestions;
        public string SourceServiceName;
    }
}
