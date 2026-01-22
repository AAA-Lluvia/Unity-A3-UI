using UnityEngine;
using UnityEngine.InputSystem;

namespace CameraControl
{
    public class CameraRigControllerIntegrated : MonoBehaviour
    {
        // ================= 输入模式 =================
        public enum InputMode { UI, Camera }

        [Header("=== Input Mode ===")]
        public InputMode startMode = InputMode.Camera;
        private InputMode currentMode;

        // ================= Camera Rig =================
        [Header("=== Camera Rig References ===")]
        public Transform cameraTransform;
        public Transform target;

        // ================= Providers =================
        [Header("=== Providers ===")]
        public MonoBehaviour rotationProviderBehaviour; // IRotationInputProvider
        public RotationMappingConfig mappingConfig;

        private IRotationInputProvider RotationProvider =>
            rotationProviderBehaviour as IRotationInputProvider;

        // ================= Move =================
        [Header("=== Move (WASD) ===")]
        public float moveSpeed = 2.2f;
        public float fastMultiplier = 1.6f;
        public bool moveOnXZPlaneOnly = true;

        [Header("Move Smoothing")]
        public float moveSmoothTime = 0.12f;   // ⭐ 移动加速度/减速度
        private Vector3 moveVelocity;
        private Vector3 moveCurrent;

        // ================= Look =================
        [Header("=== Look (Yaw / Pitch) ===")]
        public float minPitch = -80f;
        public float maxPitch = 80f;

        [Tooltip("视角平滑时间（越小越灵敏）")]
        public float smoothTimeLook = 0.035f;

        [Header("Look Inertia")]
        [Tooltip("最大转头角速度（deg/s），限制猛甩头")]
        public float maxYawSpeed = 220f;
        public float maxPitchSpeed = 180f;

        // ================= Distance =================
        [Header("=== Distance (FPS-like) ===")]
        public float minDistance = 0.03f;
        public float maxDistance = 0.05f;
        public float smoothTimeDistance = 0.06f;

        // ================= Head Bob =================
        [Header("=== Head Bob ===")]
        public bool enableHeadBob = true;
        public float bobFrequency = 1.8f;
        public float bobAmplitude = 0.025f;
        public float bobSmooth = 8f;

        private float bobTime;
        private Vector3 camLocalBasePos;
        private Vector3 camBobOffset;

        // ================= Internal State =================
        float yawTarget, pitchTarget;
        float yawCurrent, pitchCurrent;
        float yawVel, pitchVel;

        float distanceTarget = 0.04f;
        float distanceCurrent = 0.04f;
        float distanceVel;

        // ================= Unity Lifecycle =================

        void Start()
        {
            Vector3 euler = transform.eulerAngles;
            yawTarget = yawCurrent = euler.y;
            pitchTarget = pitchCurrent = NormalizeAngle(euler.x);

            if (cameraTransform != null)
            {
                camLocalBasePos = cameraTransform.localPosition;
                distanceCurrent = distanceTarget = camLocalBasePos.magnitude;
            }

            ApplyInputMode(startMode);
        }

        void Update()
        {
            if (currentMode != InputMode.Camera)
                return;

            HandleMove();

            HandleRotationInput();

            pitchTarget = Mathf.Clamp(pitchTarget, minPitch, maxPitch);
            distanceTarget = Mathf.Clamp(distanceTarget, minDistance, maxDistance);
        }

        void LateUpdate()
        {
            if (currentMode != InputMode.Camera)
                return;

            // ===== Look smoothing + inertia =====
            yawCurrent = Mathf.SmoothDampAngle(
                yawCurrent, yawTarget, ref yawVel, smoothTimeLook, maxYawSpeed);

            pitchCurrent = Mathf.SmoothDampAngle(
                pitchCurrent, pitchTarget, ref pitchVel, smoothTimeLook, maxPitchSpeed);

            transform.rotation =
                Quaternion.Euler(pitchCurrent, yawCurrent, 0f);

            // ===== Distance =====
            distanceCurrent = Mathf.SmoothDamp(
                distanceCurrent, distanceTarget, ref distanceVel, smoothTimeDistance);

            // ===== Head Bob =====
            if (cameraTransform != null)
            {
                Vector3 bob = Vector3.zero;

                if (enableHeadBob && moveCurrent.magnitude > 0.05f)
                {
                    bobTime += Time.deltaTime * bobFrequency;
                    bob.y = Mathf.Sin(bobTime * Mathf.PI * 2f) * bobAmplitude;
                }
                else
                {
                    bobTime = 0f;
                }

                camBobOffset = Vector3.Lerp(
                    camBobOffset, bob, Time.deltaTime * bobSmooth);

                cameraTransform.localPosition =
                    new Vector3(0f, camLocalBasePos.y + camBobOffset.y, -distanceCurrent);
            }
        }

        // ================= 移动（带加速度） =================

        private void HandleMove()
        {
            if (Keyboard.current == null) return;

            float h = 0f, v = 0f;
            if (Keyboard.current.wKey.isPressed) v += 1f;
            if (Keyboard.current.sKey.isPressed) v -= 1f;
            if (Keyboard.current.dKey.isPressed) h += 1f;
            if (Keyboard.current.aKey.isPressed) h -= 1f;

            Vector3 input = new Vector3(h, 0f, v);
            input = Vector3.ClampMagnitude(input, 1f);

            bool fast =
                Keyboard.current.leftShiftKey.isPressed ||
                Keyboard.current.rightShiftKey.isPressed;

            float speed = moveSpeed * (fast ? fastMultiplier : 1f);

            Vector3 forward = transform.forward;
            Vector3 right = transform.right;

            if (moveOnXZPlaneOnly)
            {
                forward.y = 0f;
                right.y = 0f;
                forward.Normalize();
                right.Normalize();
            }

            Vector3 desired =
                (forward * input.z + right * input.x) * speed;

            moveCurrent = Vector3.SmoothDamp(
                moveCurrent, desired, ref moveVelocity, moveSmoothTime);

            transform.position += moveCurrent * Time.deltaTime;
        }

        // ================= 转头输入 =================

        private void HandleRotationInput()
        {
            if (RotationProvider == null || mappingConfig == null)
                return;

            Vector2 raw = RotationProvider.GetRawRotation();
            Vector2 deltaDeg =
                mappingConfig.MapToDeltaDegrees(raw, Time.deltaTime);

            yawTarget += deltaDeg.x;
            pitchTarget += deltaDeg.y;
        }

        // ================= 对外接口 =================

        public void ApplyInputMode(InputMode mode)
        {
            currentMode = mode;

            if (mode == InputMode.UI)
            {
                Cursor.lockState = CursorLockMode.None;
                Cursor.visible = true;
            }
            else
            {
                Cursor.lockState = CursorLockMode.Locked;
                Cursor.visible = false;
            }
        }

        public void AddRotationDelta(float yawDeltaDeg, float pitchDeltaDeg)
        {
            if (currentMode != InputMode.Camera)
                return;

            yawTarget += yawDeltaDeg;
            pitchTarget =
                Mathf.Clamp(pitchTarget + pitchDeltaDeg, minPitch, maxPitch);
        }

        public void AddDistanceDelta(float delta)
        {
            if (currentMode != InputMode.Camera)
                return;

            distanceTarget =
                Mathf.Clamp(distanceTarget + delta, minDistance, maxDistance);
        }

        private static float NormalizeAngle(float angle)
        {
            while (angle > 180f) angle -= 360f;
            while (angle < -180f) angle += 360f;
            return angle;
        }
    }
}
