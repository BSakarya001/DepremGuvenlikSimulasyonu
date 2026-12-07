namespace DepremSimulasyonu.Dialogue
{
    /// <summary>
    /// 9 konuşan nesne için sabit, sakin ve eğitici Gemini hazır ses profilleri.
    /// </summary>
    public static class ObjectVoiceProfiles
    {
        public static string GetVoiceForCategory(string objectCategory)
        {
            switch (objectCategory)
            {
                case "Wardrobe":
                    return "Charon";
                case "Monitor":
                    return "Puck";
                case "Television":
                    return "Orus";
                case "Bookshelf":
                    return "Fenrir";
                case "UpperCabinet":
                    return "Leda";
                case "EarthquakeKit":
                    return "Kore";
                case "MainExitDoor":
                    return "Aoede";
                default:
                    return "Kore";
            }
        }
    }
}
