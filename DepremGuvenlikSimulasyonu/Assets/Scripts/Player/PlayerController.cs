using UnityEngine;

namespace DepremSimulasyonu.Player
{
    /// <summary>
    /// Birinci şahıs oyuncu hareketi, kamera bakışı ve çömelme (0.65m masa altı geçişi) kontrolcüsü.
    /// Kurallar:
    /// - Player ana nesnesinin ölçeği (1, 1, 1) olmalıdır; farklı ölçek tespit edilirse hata bildirir.
    /// - Player ana nesnesi daima dikey (X=0, Z=0 rotasyonunda) kalır; dikey bakış yalnızca alt kamera nesnesini döndürür.
    /// - Ayağa kalkarken (0.65m -> 1.75m) hedef ayakta kapsül hacminin tamamı OverlapCapsuleNonAlloc ile kontrol edilir.
    /// </summary>
    [RequireComponent(typeof(CharacterController))]
    public class PlayerController : MonoBehaviour
    {
        [Header("Hareket Hızları")]
        [SerializeField] private float walkSpeed = 3.5f;
        [SerializeField] private float crouchSpeed = 1.8f;
        [SerializeField] private float gravity = -9.81f;

        [Header("Kamera ve Bakış")]
        [SerializeField] private Transform cameraTransform;
        [SerializeField] private float mouseSensitivity = 2.0f;
        [SerializeField] private float maxLookPitch = 80.0f;

        [Header("Ayakta ve Çömelme Kapsül Ölçüleri (Metre)")]
        [SerializeField] private float capsuleRadius = 0.28f;
        [SerializeField] private float standingHeight = 1.75f;
        [SerializeField] private float crouchingHeight = 0.65f;
        [SerializeField] private float standingEyeHeight = 1.60f;
        [SerializeField] private float crouchingEyeHeight = 0.55f;
        [SerializeField] private float crouchTransitionSpeed = 10.0f;
        [SerializeField] private KeyCode crouchKey = KeyCode.C;
        [SerializeField] private LayerMask standObstacleMask = ~0;

        private CharacterController characterController;
        private readonly Collider[] standOverlapBuffer = new Collider[16];
        private Vector3 initialWorldPosition;
        private Quaternion initialWorldRotation;
        private float currentPitch;
        private float verticalVelocity;
        private float currentEyeHeight;
        private bool isCrouching;
        private bool controlEnabled = true;
        private bool scaleValid = true;

        public bool IsCrouching => isCrouching;
        public CharacterController Controller
        {
            get
            {
                if (characterController == null)
                {
                    characterController = GetComponent<CharacterController>();
                }
                return characterController;
            }
        }

        private void Awake()
        {
            characterController = GetComponent<CharacterController>();
            ValidateUnitScale();
            EnforceUprightCapsuleOrientation();

            initialWorldPosition = transform.position;
            initialWorldRotation = Quaternion.Euler(0f, transform.eulerAngles.y, 0f);

            ApplyCapsuleDimensions(false);
            currentEyeHeight = standingEyeHeight;

            if (cameraTransform == null && Camera.main != null)
            {
                cameraTransform = Camera.main.transform;
            }

            if (cameraTransform != null)
            {
                cameraTransform.localPosition = new Vector3(0f, currentEyeHeight, 0f);
            }
        }

        /// <summary>
        /// F7 senaryo sıfırlamasında oyuncuyu CharacterController ile uyumlu biçimde
        /// güvenli başlangıç konumuna, bakış yönüne ve ayakta duruşa döndürür.
        /// </summary>
        public void ResetPlayerToInitialState()
        {
            if (characterController == null)
            {
                characterController = GetComponent<CharacterController>();
            }

            bool wasEnabled = characterController != null && characterController.enabled;
            if (wasEnabled)
            {
                characterController.enabled = false;
            }

            transform.position = initialWorldPosition;
            transform.rotation = initialWorldRotation;

            isCrouching = false;
            verticalVelocity = 0f;
            currentPitch = 0f;
            currentEyeHeight = standingEyeHeight;
            ApplyCapsuleDimensions(false);

            if (cameraTransform != null)
            {
                cameraTransform.localPosition = new Vector3(0f, currentEyeHeight, 0f);
                cameraTransform.localRotation = Quaternion.identity;
            }

            if (wasEnabled)
            {
                characterController.enabled = true;
            }

            Physics.SyncTransforms();
        }

        private void Start()
        {
            LockCursor(true);
        }

        private void Update()
        {
            if (!ValidateUnitScale())
            {
                return;
            }

            EnforceUprightCapsuleOrientation();

            if (!controlEnabled)
            {
                return;
            }

            if (Input.GetKeyDown(KeyCode.Escape))
            {
                LockCursor(Cursor.lockState != CursorLockMode.Locked);
            }

            HandleMouseLook();
            HandleCrouchInput();
            HandleMovement();
        }

        /// <summary>
        /// Kural 4: Player nesnesinin ölçeğinin (1, 1, 1) olduğunu doğrular.
        /// Desteklenmeyen ölçek tespit edilirse sessizce telafi etmez, Console üzerinden açık hata bildirir.
        /// </summary>
        public bool ValidateUnitScale()
        {
            Vector3 local = transform.localScale;
            Vector3 lossy = transform.lossyScale;

            bool isLocalUnit = Mathf.Abs(local.x - 1f) <= 0.0001f &&
                               Mathf.Abs(local.y - 1f) <= 0.0001f &&
                               Mathf.Abs(local.z - 1f) <= 0.0001f;

            bool isLossyUnit = Mathf.Abs(lossy.x - 1f) <= 0.0001f &&
                               Mathf.Abs(lossy.y - 1f) <= 0.0001f &&
                               Mathf.Abs(lossy.z - 1f) <= 0.0001f;

            if (!isLocalUnit || !isLossyUnit)
            {
                if (scaleValid)
                {
                    scaleValid = false;
                    Debug.LogError(string.Format(
                        "[PlayerController] HATA: Player nesnesinin ölçeği (1,1,1) olmalıdır! Mevcut localScale: {0}, lossyScale: {1}. Desteklenmeyen ölçek tespit edildi.",
                        local, lossy));
                }
                return false;
            }

            scaleValid = true;
            return true;
        }

        /// <summary>
        /// Kural 5: CharacterController kapsülünü taşıyan Player ana nesnesi daima dikey kalır.
        /// </summary>
        private void EnforceUprightCapsuleOrientation()
        {
            Vector3 euler = transform.eulerAngles;
            if (Mathf.Abs(euler.x) > 0.001f || Mathf.Abs(euler.z) > 0.001f)
            {
                transform.rotation = Quaternion.Euler(0f, euler.y, 0f);
            }
        }

        private void HandleMouseLook()
        {
            if (Cursor.lockState != CursorLockMode.Locked)
            {
                return;
            }

            float mouseX = Input.GetAxis("Mouse X") * mouseSensitivity;
            float mouseY = Input.GetAxis("Mouse Y") * mouseSensitivity;

            // Yatay bakış (Yaw): Sadece Y ekseninde döndürür, kapsül dikey kalır.
            transform.Rotate(0f, mouseX, 0f, Space.Self);

            // Dikey bakış (Pitch): Sadece alt kamera nesnesini döndürür, kapsülü eğmez.
            currentPitch = Mathf.Clamp(currentPitch - mouseY, -maxLookPitch, maxLookPitch);
            if (cameraTransform != null)
            {
                cameraTransform.localRotation = Quaternion.Euler(currentPitch, 0f, 0f);
            }
        }

        private void HandleCrouchInput()
        {
            bool crouchTogglePressed = Input.GetKeyDown(crouchKey) ||
                                       Input.GetKeyDown(KeyCode.LeftControl) ||
                                       Input.GetKeyDown(KeyCode.RightControl);

            if (crouchTogglePressed)
            {
                if (!isCrouching)
                {
                    SetCrouchState(true);
                }
                else
                {
                    if (CanStandUp())
                    {
                        SetCrouchState(false);
                    }
                }
            }

            float targetEye = isCrouching ? crouchingEyeHeight : standingEyeHeight;
            currentEyeHeight = Mathf.Lerp(currentEyeHeight, targetEye, Time.deltaTime * crouchTransitionSpeed);

            if (cameraTransform != null)
            {
                cameraTransform.localPosition = new Vector3(0f, currentEyeHeight, 0f);
            }
        }

        private void SetCrouchState(bool crouch)
        {
            isCrouching = crouch;
            ApplyCapsuleDimensions(isCrouching);
        }

        private void ApplyCapsuleDimensions(bool crouch)
        {
            float targetHeight = crouch ? crouchingHeight : standingHeight;
            characterController.radius = capsuleRadius;
            characterController.height = targetHeight;
            characterController.center = new Vector3(0f, targetHeight * 0.5f, 0f);
        }

        /// <summary>
        /// Çömelmiş kapsülden (0.65m) ayakta kapsüle (1.75m) geçişin tamamını OverlapCapsuleNonAlloc ile kontrol eder.
        /// </summary>
        public bool CanStandUp()
        {
            if (!ValidateUnitScale())
            {
                return false;
            }

            float checkRadius = Mathf.Max(0.05f, capsuleRadius - 0.02f);
            float bottomOffset = checkRadius + 0.05f;
            float topOffset = standingHeight - checkRadius;

            Vector3 localBottom = new Vector3(0f, bottomOffset, 0f);
            Vector3 localTop = new Vector3(0f, topOffset, 0f);

            Vector3 worldBottom = transform.TransformPoint(localBottom);
            Vector3 worldTop = transform.TransformPoint(localTop);

            int hitCount = Physics.OverlapCapsuleNonAlloc(
                worldBottom,
                worldTop,
                checkRadius,
                standOverlapBuffer,
                standObstacleMask,
                QueryTriggerInteraction.Ignore);

            for (int i = 0; i < hitCount; i++)
            {
                Collider col = standOverlapBuffer[i];
                if (col == null)
                {
                    continue;
                }

                if (col == characterController || col.transform.IsChildOf(transform))
                {
                    continue;
                }

                return false;
            }

            return true;
        }

        private void HandleMovement()
        {
            float moveX = Input.GetAxisRaw("Horizontal");
            float moveZ = Input.GetAxisRaw("Vertical");

            Vector3 moveDir = (transform.right * moveX + transform.forward * moveZ);
            if (moveDir.sqrMagnitude > 1f)
            {
                moveDir.Normalize();
            }

            float activeSpeed = isCrouching ? crouchSpeed : walkSpeed;
            Vector3 horizontalVelocity = moveDir * activeSpeed;

            if (characterController.isGrounded && verticalVelocity < 0f)
            {
                verticalVelocity = -2.0f;
            }
            verticalVelocity += gravity * Time.deltaTime;

            Vector3 finalDisplacement = (horizontalVelocity + Vector3.up * verticalVelocity) * Time.deltaTime;
            characterController.Move(finalDisplacement);
        }

        public void SetControlEnabled(bool enabled)
        {
            controlEnabled = enabled;
            LockCursor(enabled);
        }

        private void LockCursor(bool locked)
        {
            Cursor.lockState = locked ? CursorLockMode.Locked : CursorLockMode.None;
            Cursor.visible = !locked;
        }
    }
}
