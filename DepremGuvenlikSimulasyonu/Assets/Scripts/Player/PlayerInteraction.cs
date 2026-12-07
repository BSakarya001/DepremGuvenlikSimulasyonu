using UnityEngine;
using DepremSimulasyonu.Dialogue;
using DepremSimulasyonu.Interaction;

namespace DepremSimulasyonu.Player
{
    /// <summary>
    /// Birinci şahıs kamerasından ileri doğru Raycast göndererek etkileşime uygun nesneleri (IInteractable)
    /// ve konuşan nesneleri (DialogueInteractable) tespit eder; E ile etkileşimi, F ile diyaloğu başlatır.
    /// Zemindeki alçak çıkış engeli (ExitObstacleInteractable) için ayaktayken de çalışan görüş hattı doğrulamalı
    /// nişan kontrolü içerir.
    /// </summary>
    public class PlayerInteraction : MonoBehaviour
    {
        [Header("Etkileşim Menzili ve Katman")]
        [SerializeField] private float interactionRange = 2.4f;
        [SerializeField] private LayerMask interactableLayerMask = ~0;
        [SerializeField] private KeyCode interactKey = KeyCode.E;
        [SerializeField] private KeyCode talkKey = KeyCode.F;

        private const float ExitObstacleMaxHorizontalDistance = 2.65f;
        private const float ExitObstacleMaxRayDistance = 3.20f;
        private const float ExitObstacleBoundsPadding = 0.10f;

        private Camera playerCamera;
        private Transform playerRoot;
        private ExitObstacleInteractable cachedExitObstacle;
        private BoxCollider cachedExitObstacleCollider;
        private readonly RaycastHit[] lineOfSightHits = new RaycastHit[8];

        private IInteractable currentInteractable;
        private DialogueInteractable currentDialogueTarget;

        private void Awake()
        {
            playerCamera = GetComponent<Camera>();
            if (playerCamera == null)
            {
                playerCamera = Camera.main;
            }

            PlayerController pc = GetComponentInParent<PlayerController>();
            playerRoot = pc != null ? pc.transform : transform.root;
        }

        private void Start()
        {
            cachedExitObstacle = FindObjectOfType<ExitObstacleInteractable>();
            if (cachedExitObstacle != null)
            {
                cachedExitObstacleCollider = cachedExitObstacle.GetComponent<BoxCollider>();
            }
        }

        private void Update()
        {
            if (DialogueManager.Instance != null && DialogueManager.Instance.IsDialogueOpen)
            {
                ClearCurrentTargets();
                return;
            }

            PerformInteractionRaycast();

            if (currentInteractable != null && Input.GetKeyDown(interactKey))
            {
                if (currentInteractable.CanInteract())
                {
                    currentInteractable.Interact();
                }
            }

            if (currentDialogueTarget != null && Input.GetKeyDown(talkKey))
            {
                if (DialogueManager.Instance != null && currentDialogueTarget.CanStartDialogue())
                {
                    DialogueManager.Instance.OpenDialogue(currentDialogueTarget);
                }
            }
        }

        private void PerformInteractionRaycast()
        {
            if (playerCamera == null)
            {
                return;
            }

            Ray ray = new Ray(playerCamera.transform.position, playerCamera.transform.forward);
            RaycastHit hit;

            IInteractable resolvedInteractable = null;
            DialogueInteractable resolvedDialogue = null;

            if (Physics.Raycast(ray, out hit, interactionRange, interactableLayerMask, QueryTriggerInteraction.Ignore))
            {
                IInteractable interactable = hit.collider.GetComponentInParent<IInteractable>();
                DialogueInteractable dialogueTarget = hit.collider.GetComponentInParent<DialogueInteractable>();

                if (interactable != null && interactable.CanInteract())
                {
                    resolvedInteractable = interactable;
                }

                if (dialogueTarget != null && dialogueTarget.CanStartDialogue())
                {
                    resolvedDialogue = dialogueTarget;
                }
            }

            // Ayakta dururken kamera (1.60m) ile zemindeki alçak koli (0.22m) arasındaki 3B hipotenüs mesafesi
            // 2.40m'yi aştığında doğrudan Raycast yetişmeyebilir; yalnızca koli için nişan + görüş hattı kontrolü yap.
            if (resolvedInteractable == null)
            {
                resolvedInteractable = TryDetectAimedExitObstacle(ray);
            }

            ApplyResolvedTargets(resolvedInteractable, resolvedDialogue);
        }

        private IInteractable TryDetectAimedExitObstacle(Ray ray)
        {
            if (cachedExitObstacle == null || cachedExitObstacleCollider == null)
            {
                return null;
            }

            if (!cachedExitObstacle.CanInteract() || !cachedExitObstacleCollider.enabled)
            {
                return null;
            }

            Vector3 playerPos = playerRoot != null ? playerRoot.position : ray.origin;
            Bounds bounds = cachedExitObstacleCollider.bounds;

            // 1. Yatay mesafe kontrolü (uzaktan etkileşimi engeller)
            Vector3 flatDelta = bounds.center - playerPos;
            flatDelta.y = 0f;
            if (flatDelta.sqrMagnitude > ExitObstacleMaxHorizontalDistance * ExitObstacleMaxHorizontalDistance)
            {
                return null;
            }

            // 2. Nişangâh gerçekten kolinin üzerine bakıyor mu?
            Bounds aimBounds = bounds;
            aimBounds.Expand(ExitObstacleBoundsPadding * 2f);
            float enterDist;
            if (!aimBounds.IntersectRay(ray, out enterDist) || enterDist < 0f || enterDist > ExitObstacleMaxRayDistance)
            {
                return null;
            }

            // 3. Duvar veya kapalı kapı arkasından etkileşimi engelleyen görüş hattı kontrolü (oyuncunun kendi collider'ını yok sayar)
            Vector3 targetPoint = bounds.center + Vector3.up * (bounds.extents.y * 0.5f);
            if (!HasUnobstructedLineOfSight(ray.origin, targetPoint, cachedExitObstacle.transform))
            {
                return null;
            }

            return cachedExitObstacle;
        }

        private bool HasUnobstructedLineOfSight(Vector3 origin, Vector3 targetPoint, Transform allowedTargetRoot)
        {
            Vector3 toTarget = targetPoint - origin;
            float dist = toTarget.magnitude;
            if (dist <= 0.01f)
            {
                return true;
            }

            int hitCount = Physics.RaycastNonAlloc(
                origin,
                toTarget / dist,
                lineOfSightHits,
                dist,
                interactableLayerMask,
                QueryTriggerInteraction.Ignore);

            for (int i = 0; i < hitCount; i++)
            {
                Collider col = lineOfSightHits[i].collider;
                if (col == null) continue;

                // Oyuncunun kendi CharacterController / alt collider'ını yok say
                if (playerRoot != null && (col.transform == playerRoot || col.transform.IsChildOf(playerRoot)))
                {
                    continue;
                }

                // Hedef kolinin kendisine çarptıysa yol açıktır
                if (col.transform == allowedTargetRoot || col.transform.IsChildOf(allowedTargetRoot))
                {
                    continue;
                }

                // Arada duvar, kapı veya başka engel var
                return false;
            }

            return true;
        }

        private void ApplyResolvedTargets(IInteractable interactable, DialogueInteractable dialogueTarget)
        {
            if (currentInteractable != interactable)
            {
                currentInteractable = interactable;
                if (InteractionManager.Instance != null)
                {
                    InteractionManager.Instance.SetCurrentTarget(currentInteractable);
                }
            }
            else if (currentInteractable != null && InteractionManager.Instance != null)
            {
                InteractionManager.Instance.SetCurrentTarget(currentInteractable);
            }

            if (currentDialogueTarget != dialogueTarget)
            {
                currentDialogueTarget = dialogueTarget;
                if (DialogueManager.Instance != null)
                {
                    DialogueManager.Instance.SetHoveredDialogueTarget(currentDialogueTarget);
                }
            }
        }

        private void ClearCurrentTargets()
        {
            ApplyResolvedTargets(null, null);
        }
    }
}
