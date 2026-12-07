namespace DepremSimulasyonu.Earthquake
{
    /// <summary>
    /// Deprem güvenlik simülasyonunun temel senaryo aşamaları.
    /// </summary>
    public enum EarthquakePhase
    {
        /// <summary>Deprem öncesi hazırlık: mobilya sabitleme, çıkış yolunu açma, deprem çantasını inceleme.</summary>
        Preparation = 0,

        /// <summary>Aktif deprem sarsıntısı: Çök-Kapan-Tutun ve güvenli alanda korunma aşaması.</summary>
        Shaking = 1,

        /// <summary>Sarsıntı sonrası güvenli tahliye: ana çıkış kapısından binayı terk etme aşaması.</summary>
        Evacuation = 2,

        /// <summary>Güvenli tahliye başarıyla tamamlandı.</summary>
        Completed = 3
    }
}
