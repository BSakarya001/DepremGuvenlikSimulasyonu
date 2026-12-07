using UnityEngine;

namespace DepremSimulasyonu.Interaction
{
    /// <summary>
    /// Oyuncunun E tuşu ile etkileşime girebileceği tüm nesneler için temel arayüz.
    /// </summary>
    public interface IInteractable
    {
        /// <summary>
        /// Oyuncu nesneye baktığında ekranda gösterilecek Türkçe açıklama (Örn: "[E] Yatak Odası Kapısını Aç").
        /// </summary>
        string GetInteractionPrompt();

        /// <summary>
        /// Nesne şu anda etkileşime uygun mu?
        /// </summary>
        bool CanInteract();

        /// <summary>
        /// Oyuncu E tuşuna bastığında tetiklenen eylem.
        /// </summary>
        void Interact();
    }
}
