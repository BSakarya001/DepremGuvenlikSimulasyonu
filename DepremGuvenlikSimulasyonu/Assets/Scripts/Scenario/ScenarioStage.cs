namespace DepremSimulasyonu.Scenario
{
    /// <summary>
    /// İki aşamalı deprem güvenlik deneyiminin ana akış aşamaları.
    /// </summary>
    public enum ScenarioStage
    {
        /// <summary>1/2: Önlem alınmamış ev ve ilk deprem deneyimi.</summary>
        Experience1_Unprepared = 0,

        /// <summary>1. deneyim sonrası gözlemlenen risklerin ve sonuçların özeti.</summary>
        Experience1_Results = 1,

        /// <summary>2/2: Konuşan nesneler, sabitleme, güvenlik görevleri ve puanlı ikinci deneyim.</summary>
        Experience2_Prepared = 2,

        /// <summary>İki deneyimin yan yana karşılaştırıldığı nihai sonuç ekranı.</summary>
        Experience2_Comparison = 3
    }
}
