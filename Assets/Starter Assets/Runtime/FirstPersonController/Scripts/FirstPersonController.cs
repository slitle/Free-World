
using UnityEngine;

#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

namespace StarterAssets
{
    [RequireComponent(typeof(CharacterController))]
#if ENABLE_INPUT_SYSTEM
    [RequireComponent(typeof(PlayerInput))]
#endif
    public class FirstPersonController : MonoBehaviour
    {
        [Header("Player")]
        public float MoveSpeed = 4f;
        public float SprintSpeed = 8f;
        public float RotationSpeed = 1f;
        public float SpeedChangeRate = 5f;

        [Header("Movement Modes")]
        [Tooltip("Time needed to build up sprint speed")]
        public float SprintBuildUpTime = 1.2f;

        [Tooltip("Player can never enter Sprint Mode")]
        public bool AlwaysWalk = false;

        [SerializeField] private bool _walkMode;
        [SerializeField] private bool _isSprinting;
        [SerializeField] private float _movementTimer;

        [Header("Crouch")]
        public float CrouchHeight = 1.2f;
        public float CrouchCameraDrop = 0.4f;

        private bool _isCrouching;

        [Header("Slide")]
        public float SlideSpeed = 9f;
        public float SlideDuration = 0.9f;
        public float SlideHeight = 1f;
        public float SlideCameraDrop = 0.6f;

        private bool _isSliding;
        private float _slideTimer;
        private Vector3 _slideDirection;

        [Header("Jump")]
        public float JumpHeight = 1.2f;
        public float Gravity = -15f;
        public float JumpTimeout = 0.1f;
        public float FallTimeout = 0.15f;

        private float _verticalVelocity;
        private const float TerminalVelocity = -53f;
        private float _jumpTimeoutDelta;
        private float _fallTimeoutDelta;

        [Header("Ground Check")]
        public bool Grounded = true;
        public float GroundedOffset = -0.14f;
        public float GroundedRadius = 0.5f;
        public LayerMask GroundLayers;

        [Header("Camera")]
        public GameObject CinemachineCameraTarget;
        [SerializeField] private PlayerUI playerUI;
        public float TopClamp = 89f;
        public float BottomClamp = -89f;

        private float _cinemachineTargetPitch;
        private Vector3 _originalCameraPosition;

        [Header("Debug")]
        [SerializeField] private float _currentSpeed;

        private CharacterController _controller;
        private StarterAssetsInputs _input;

        private float _originalHeight;
        private Vector3 _originalCenter;

        private const float RotationThreshold = 0.01f;
        private const float MovementThreshold = 0.01f;
        private const float SlideStartSpeed = 3f;

        private void Start()
        {
            _controller = GetComponent<CharacterController>();
            _input = GetComponent<StarterAssetsInputs>();

            if (_input == null)
            {
                Debug.LogError(
                    "StarterAssetsInputs is missing from the Player.",
                    this
                );

                enabled = false;
                return;
            }

            if (CinemachineCameraTarget == null)
            {
                Debug.LogError(
                    "CinemachineCameraTarget is not assigned.",
                    this
                );

                enabled = false;
                return;
            }

            _originalHeight = _controller.height;
            _originalCenter = _controller.center;

            _originalCameraPosition =
                CinemachineCameraTarget.transform.localPosition;

            _walkMode = AlwaysWalk;

            _jumpTimeoutDelta = JumpTimeout;
            _fallTimeoutDelta = FallTimeout;
        }

        private void Update()
        {
            GroundedCheck();

            HandleMovementModes();
            HandleSlide();

            JumpAndGravity();
            Move();
        }

        private void LateUpdate()
        {
            CameraRotation();
        }

        // ------------------------------------------
        // INPUT
        // ------------------------------------------

        private bool ShiftPressed()
        {
#if ENABLE_INPUT_SYSTEM
            return Keyboard.current != null &&
                (Keyboard.current.leftShiftKey.wasPressedThisFrame ||
                 Keyboard.current.rightShiftKey.wasPressedThisFrame);
#else
            return false;
#endif
        }

        private bool CtrlPressed()
        {
#if ENABLE_INPUT_SYSTEM
            return Keyboard.current != null &&
                (Keyboard.current.leftCtrlKey.wasPressedThisFrame ||
                 Keyboard.current.rightCtrlKey.wasPressedThisFrame);
#else
            return false;
#endif
        }

        private bool CtrlHeld()
        {
#if ENABLE_INPUT_SYSTEM
            return Keyboard.current != null &&
                (Keyboard.current.leftCtrlKey.isPressed ||
                 Keyboard.current.rightCtrlKey.isPressed);
#else
            return false;
#endif
        }

        // ------------------------------------------
        // GROUND CHECK
        // ------------------------------------------

        private void GroundedCheck()
        {
            Vector3 spherePosition =
                transform.position + Vector3.up * GroundedOffset;

            Grounded = Physics.CheckSphere(
                spherePosition,
                GroundedRadius,
                GroundLayers,
                QueryTriggerInteraction.Ignore
            );
        }

        // ------------------------------------------
        // MOVEMENT MODES
        // ------------------------------------------

        private void HandleMovementModes()
        {
            if (!AlwaysWalk && ShiftPressed())
            {
                _walkMode = !_walkMode;
                _movementTimer = 0f;

                if (playerUI != null)
                    playerUI.ShowWalkModeMessage(_walkMode);
            }

            if (AlwaysWalk)
                _walkMode = true;

            bool hasMovement =
                _input.move.sqrMagnitude > MovementThreshold;

            if (hasMovement && Grounded)
            {
                _movementTimer += Time.deltaTime;
            }
            else if (!hasMovement)
            {
                _movementTimer = 0f;
            }

            _isSprinting =
                !AlwaysWalk &&
                !_walkMode &&
                hasMovement &&
                _movementTimer >= SprintBuildUpTime;

            // Do not change posture during a slide.
            if (_isSliding)
                return;

            if (_isSprinting && CtrlPressed() && Grounded)
            {
                Vector3 horizontalVelocity = _controller.velocity;
                horizontalVelocity.y = 0f;

                if (horizontalVelocity.magnitude > SlideStartSpeed)
                {
                    StartSlide();
                    return;
                }
            }

            bool shouldCrouch =
                !_isSprinting &&
                CtrlHeld() &&
                Grounded;

            SetCrouch(shouldCrouch);
        }

        // ------------------------------------------
        // CROUCH
        // ------------------------------------------

        private void SetCrouch(bool crouching)
        {
            if (_isCrouching == crouching)
                return;

            _isCrouching = crouching;

            if (crouching)
            {
                SetPlayerPosture(CrouchHeight, CrouchCameraDrop);
            }
            else
            {
                RestorePlayerPosture();
            }
        }

        // ------------------------------------------
        // SLIDE
        // ------------------------------------------

        private void StartSlide()
        {
            _isCrouching = false;
            _isSliding = true;
            _slideTimer = SlideDuration;

            Vector3 horizontalVelocity = _controller.velocity;
            horizontalVelocity.y = 0f;

            _slideDirection = horizontalVelocity.normalized;

            if (_slideDirection.sqrMagnitude < MovementThreshold)
                _slideDirection = transform.forward;

            SetPlayerPosture(SlideHeight, SlideCameraDrop);
        }

        private void HandleSlide()
        {
            if (!_isSliding)
                return;

            _slideTimer -= Time.deltaTime;

            if (_slideTimer <= 0f || !Grounded)
                StopSlide();
        }

        private void StopSlide()
        {
            _isSliding = false;
            RestorePlayerPosture();
        }

        // ------------------------------------------
        // PLAYER POSTURE
        // ------------------------------------------

        private void SetPlayerPosture(float height, float cameraDrop)
        {
            height = Mathf.Clamp(height, 0.5f, _originalHeight);

            _controller.height = height;

            _controller.center = new Vector3(
                _originalCenter.x,
                _originalCenter.y - (_originalHeight - height) / 2f,
                _originalCenter.z
            );

            CinemachineCameraTarget.transform.localPosition =
                _originalCameraPosition - Vector3.up * cameraDrop;
        }

        private void RestorePlayerPosture()
        {
            _controller.height = _originalHeight;
            _controller.center = _originalCenter;

            CinemachineCameraTarget.transform.localPosition =
                _originalCameraPosition;
        }

        // ------------------------------------------
        // MOVEMENT
        // ------------------------------------------

        private void Move()
        {
            if (_isSliding)
            {
                Vector3 slideMovement =
                    _slideDirection * SlideSpeed;

                slideMovement.y = _verticalVelocity;

                _controller.Move(slideMovement * Time.deltaTime);
                return;
            }

            float targetSpeed = _isSprinting
                ? SprintSpeed
                : MoveSpeed;

            if (_input.move == Vector2.zero)
                targetSpeed = 0f;

            Vector3 horizontalVelocity = _controller.velocity;
            horizontalVelocity.y = 0f;

            float currentHorizontalSpeed =
                horizontalVelocity.magnitude;

            float inputMagnitude = _input.analogMovement
                ? _input.move.magnitude
                : 1f;

            if (Mathf.Abs(currentHorizontalSpeed - targetSpeed) > 0.1f)
            {
                _currentSpeed = Mathf.Lerp(
                    currentHorizontalSpeed,
                    targetSpeed * inputMagnitude,
                    Time.deltaTime * SpeedChangeRate
                );
            }
            else
            {
                _currentSpeed = targetSpeed * inputMagnitude;
            }

            Vector3 inputDirection = new Vector3(
                _input.move.x,
                0f,
                _input.move.y
            ).normalized;

            if (_input.move != Vector2.zero)
            {
                inputDirection =
                    transform.right * _input.move.x +
                    transform.forward * _input.move.y;
            }

            Vector3 movement =
                inputDirection.normalized * _currentSpeed;

            movement.y = _verticalVelocity;

            _controller.Move(movement * Time.deltaTime);
        }

        // ------------------------------------------
        // JUMP AND GRAVITY
        // ------------------------------------------

        private void JumpAndGravity()
        {
            if (_isSliding)
                _input.jump = false;

            if (Grounded)
            {
                _fallTimeoutDelta = FallTimeout;

                if (_verticalVelocity < 0f)
                    _verticalVelocity = -2f;

                if (!_isSliding &&
                    _input.jump &&
                    _jumpTimeoutDelta <= 0f)
                {
                    _verticalVelocity = Mathf.Sqrt(
                        JumpHeight * -2f * Gravity
                    );
                }

                if (_jumpTimeoutDelta >= 0f)
                    _jumpTimeoutDelta -= Time.deltaTime;
            }
            else
            {
                _jumpTimeoutDelta = JumpTimeout;

                if (_fallTimeoutDelta >= 0f)
                    _fallTimeoutDelta -= Time.deltaTime;

                _input.jump = false;
            }

            if (_verticalVelocity > TerminalVelocity)
                _verticalVelocity += Gravity * Time.deltaTime;
        }

        // ------------------------------------------
        // CAMERA
        // ------------------------------------------

        private void CameraRotation()
        {
            if (_input.look.sqrMagnitude < RotationThreshold)
                return;

            float deltaTimeMultiplier =
                _input.lookFromTouch ? Time.deltaTime : 1f;

            _cinemachineTargetPitch +=
                _input.look.y * RotationSpeed * deltaTimeMultiplier;

            float rotationVelocity =
                _input.look.x * RotationSpeed * deltaTimeMultiplier;

            _cinemachineTargetPitch = ClampAngle(
                _cinemachineTargetPitch,
                BottomClamp,
                TopClamp
            );

            CinemachineCameraTarget.transform.localRotation =
                Quaternion.Euler(_cinemachineTargetPitch, 0f, 0f);

            transform.Rotate(Vector3.up * rotationVelocity);
        }

        // ------------------------------------------
        // UTILITIES
        // ------------------------------------------

        private static float ClampAngle(float angle, float min, float max)
        {
            if (angle < -360f)
                angle += 360f;

            if (angle > 360f)
                angle -= 360f;

            return Mathf.Clamp(angle, min, max);
        }

        private void OnDrawGizmosSelected()
        {
            Gizmos.color = Grounded
                ? new Color(0f, 1f, 0f, 0.35f)
                : new Color(1f, 0f, 0f, 0.35f);

            Vector3 spherePosition =
                transform.position + Vector3.up * GroundedOffset;

            Gizmos.DrawSphere(spherePosition, GroundedRadius);
        }
    }
}
