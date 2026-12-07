using UnityEngine;
using DepremSimulasyonu.Player;

namespace DepremSimulasyonu.Earthquake
{
    /// <summary>
    /// Sağlam masaların doğrudan altında konumlandırılan Çök-Kapan-Tutun güvenli alan tetikleyicisi (isTrigger = true).
    /// Kurallar:
    /// - Yalnızca sağlam masaların doğrudan altında bulunur (koltuk yanı, duvar kenarı veya masa yanı kabul edilmez).
    /// - Oyuncunun güvenli bölgede doğru davranışı sergilemesi için hem bu tetikleyici hacmin içinde olması
    ///   hem de çömelmiş (PlayerController.IsCrouching == true) durumda olması gerekir.
    /// - Ignore Raycast (Layer 2) katmanında çalışır; etkileşim ışınlarını ve hareketi engellemez.
    /// </summary>
    [RequireComponent(typeof(BoxCollider))]
    public class SafeZoneTrigger : MonoBehaviour
    {
        [Header("Güvenli Bölge Bilgileri")]
        [SerializeField] private string safeZoneId = "SafeZone_Bedroom_Desk";
        [SerializeField] private string roomName = "Yatak Odası";
        [SerializeField] private string displayDescription = "Yatak Odası Çalışma Masası Altı Güvenli Alanı";
        [SerializeField] private BoxCollider triggerCollider;
        [SerializeField] private PlayerController playerController;

        private bool isPlayerInsideTrigger;

        public string SafeZoneId => safeZoneId;
        public string RoomName => roomName;
        public string DisplayDescription => displayDescription;
        public BoxCollider TriggerCollider
        {
            get
            {
                if (triggerCollider == null)
                {
                    triggerCollider = GetComponent<BoxCollider>();
                }
                return triggerCollider;
            }
        }

        private void Awake()
        {
            EnsureConfigured();
        }

        public void ConfigureSafeZone(
            string id,
            string room,
            string description,
            BoxCollider col,
            PlayerController playerRef)
        {
            safeZoneId = id;
            roomName = room;
            displayDescription = description;
            triggerCollider = col != null ? col : GetComponent<BoxCollider>();
            playerController = playerRef;
            EnsureConfigured();
        }

        private void EnsureConfigured()
        {
            if (triggerCollider == null)
            {
                triggerCollider = GetComponent<BoxCollider>();
            }

            if (triggerCollider != null)
            {
                triggerCollider.isTrigger = true;
            }

            // Ignore Raycast (Layer 2)
            if (gameObject.layer != 2)
            {
                gameObject.layer = 2;
            }
        }

        private void OnTriggerEnter(Collider other)
        {
            if (IsPlayerCollider(other))
            {
                isPlayerInsideTrigger = true;
            }
        }

        private void OnTriggerStay(Collider other)
        {
            if (IsPlayerCollider(other))
            {
                isPlayerInsideTrigger = true;
            }
        }

        private void OnTriggerExit(Collider other)
        {
            if (IsPlayerCollider(other))
            {
                isPlayerInsideTrigger = false;
            }
        }

        private bool IsPlayerCollider(Collider col)
        {
            if (col == null)
            {
                return false;
            }

            if (playerController != null && col == playerController.Controller)
            {
                return true;
            }

            return col is CharacterController || col.CompareTag("Player");
        }

        /// <summary>
        /// Oyuncunun kapsül merkezinin bu masa altı SafeZoneTrigger sınırları içerisinde olup olmadığını
        /// hem fizik tetikleyicisi hem de deterministik lokal kutu (OBB/AABB) kontrolü ile doğrular.
        /// </summary>
        public bool IsPlayerInsideSafeZone()
        {
            BoxCollider col = TriggerCollider;
            if (col == null || !col.enabled)
            {
                return false;
            }

            if (!ResolveSinglePlayer(out PlayerController player))
            {
                return false;
            }

            CharacterController cc = player.Controller;
            if (cc == null || !cc.enabled)
            {
                return false;
            }

            Vector3 playerCapsuleWorldCenter = player.transform.TransformPoint(cc.center);
            Vector3 localPoint = transform.InverseTransformPoint(playerCapsuleWorldCenter) - col.center;
            Vector3 halfSize = col.size * 0.5f;

            bool insideGeometry =
                Mathf.Abs(localPoint.x) <= halfSize.x &&
                Mathf.Abs(localPoint.y) <= halfSize.y &&
                Mathf.Abs(localPoint.z) <= halfSize.z;

            return isPlayerInsideTrigger || insideGeometry;
        }

        /// <summary>
        /// Şartname Bölüm 8.3: Güvenli davranışın doğru sayılması için oyuncu hem çömelmiş (IsCrouching) olmalı
        /// hem de masa altındaki SafeZoneTrigger içerisinde bulunmalıdır.
        /// </summary>
        public bool IsPlayerSafelyCrouchingInside()
        {
            if (!ResolveSinglePlayer(out PlayerController player))
            {
                return false;
            }

            return player.IsCrouching && IsPlayerInsideSafeZone();
        }

        private bool ResolveSinglePlayer(out PlayerController resolvedPlayer)
        {
            if (playerController != null)
            {
                resolvedPlayer = playerController;
                return true;
            }

            PlayerController[] players = FindObjectsOfType<PlayerController>();
            if (players == null || players.Length != 1)
            {
                resolvedPlayer = null;
                return false;
            }

            playerController = players[0];
            resolvedPlayer = playerController;
            return true;
        }
    }
}
