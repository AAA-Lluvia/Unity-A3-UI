using UnityEngine;
using UnityEngine.InputSystem;

namespace CameraControl
{
    public class CameraRigControllerIntegrated : MonoBehaviour
    {
        // ================= 输入模式 =================
        public enum InputMode
        {
            UI,
            Camera
        }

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

        // ================= Move =================
        [Header("=== Move (WASD) ===")]
        public float moveSpeed = 5f;
        public float fastMultiplier = 2.0f;
        public bool moveOnXZPlaneOnly = true;

        // ================= Look =================
        [Header("=== Look (Yaw / Pitch) ===")]
        public float minPitch = -60f;
        public float maxPitch = 75f;
        public float smoothTimeLook = 0.05f;

        // ================= Distance =================
        [Header("=== Distance Control (reserved) ===")]
        public float minDistance = 0.3f;
        public float maxDistance = 3.0f;
        public float smoothTimeDistance = 0.08f;

        // ================= Internal State =================
        float yawTarget, pitchTarget;
        float yawCurrent, pitchCurrent;
        float yawVel, pitchVel;

        float distanceTarget = 1.0f;
        float distanceCurrent = 1.0f;
        float distanceVel;

        private IRotationInputProvider RotationProvider =>
            rotationProviderBehaviour as IRotationInputProvider;

        // ================= Unity Lifecycle =================

        void Start()
        {
            Vector3 euler = transform.eulerAngles;
            yawTarget = yawCurrent = euler.y;
            pitchTarget = pitchCurrent = NormalizeAngle(euler.x);

            if (cameraTransform != null)
            {
                distanceCurrent = distanceTarget =
                    cameraTransform.localPosition.magnitude;
            }

            ApplyInputMode(startMode);
        }

        void Update()
        {
            if (currentMode != InputMode.Camera)
                return;

            HandleMove();

            if (RotationProvider != null && mappingConfig != null)
            {
                Vector2 raw = RotationProvider.GetRawRotation();
                Vector2 deltaDeg =
                    mappingConfig.MapToDeltaDegrees(raw, Time.deltaTime);

                yawTarget += deltaDeg.x;
                pitchTarget += deltaDeg.y;
            }

            pitchTarget = Mathf.Clamp(pitchTarget, minPitch, maxPitch);
            distanceTarget = Mathf.Clamp(distanceTarget, minDistance, maxDistance);
        }

        void LateUpdate()
        {
            if (currentMode != InputMode.Camera)
                return;

            yawCurrent = Mathf.SmoothDampAngle(
                yawCurrent, yawTarget, ref yawVel, smoothTimeLook);

            pitchCurrent = Mathf.SmoothDampAngle(
                pitchCurrent, pitchTarget, ref pitchVel, smoothTimeLook);

            transform.rotation =
                Quaternion.Euler(pitchCurrent, yawCurrent, 0f);

            distanceCurrent = Mathf.SmoothDamp(
                distanceCurrent, distanceTarget, ref distanceVel, smoothTimeDistance);

            if (cameraTransform != null)
            {
                cameraTransform.localPosition =
                    new Vector3(0f, 0f, -distanceCurrent);
            }
        }

        // ================= 移动 =================

        private void HandleMove()
        {
            float h = 0f;
            float v = 0f;

            if (Keyboard.current == null)
                return;

            if (Keyboard.current.wKey.isPressed) v += 1f;
            if (Keyboard.current.sKey.isPressed) v -= 1f;
            if (Keyboard.current.dKey.isPressed) h += 1f;
            if (Keyboard.current.aKey.isPressed) h -= 1f;

            if (Mathf.Abs(h) < 0.001f && Mathf.Abs(v) < 0.001f)
                return;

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
                forward = forward.sqrMagnitude > 1e-6f
                    ? forward.normalized : Vector3.forward;
                right = right.sqrMagnitude > 1e-6f
                    ? right.normalized : Vector3.right;
            }

            Vector3 move = (forward * v + right * h).normalized;
            transform.position += move * speed * Time.deltaTime;
        }

        // ================= 对外接口（UI / 手势 / IMU） =================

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

