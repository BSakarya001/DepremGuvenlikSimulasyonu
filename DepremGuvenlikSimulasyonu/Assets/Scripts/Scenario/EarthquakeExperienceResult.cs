using System.Collections.Generic;

namespace DepremSimulasyonu.Scenario
{
    /// <summary>
    /// Tamamlanan bir deprem deneyiminin (1. Hazırlıksız veya 2. Hazırlıklı) bağımsız sonuç kaydı.
    /// </summary>
    public class EarthquakeExperienceResult
    {
        public int ExperienceNumber;
        public int SecuredFurnitureCount;
        public int TotalSecurableCount;
        public int ToppledOrFallenCount;
        public int DisplacedObjectCount;
        public float ProtectedSeconds;
        public float DangerSeconds;
        public float ShakingDuration;
        public bool UsedSafeZoneDropCoverHold;
        public bool UsedInPlaceHeadNeckCover;
        public bool ExposedToDangerZone;
        public bool ExitPathClearedBeforeEarthquake;
        public bool ExitPathCleared;
        public bool EarthquakeKitCollected;
        public bool EvacuationCompleted;
        public int ValidQuestionsAnsweredCount;
        public int TotalScore;

        public readonly List<string> ToppledObjectNames = new List<string>();
        public readonly List<string> SecuredObjectNames = new List<string>();
        public readonly List<string> CorrectBehaviors = new List<string>();
        public readonly List<string> ImprovementAreas = new List<string>();
    }
}
