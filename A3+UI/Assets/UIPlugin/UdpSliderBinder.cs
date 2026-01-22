using UnityEngine;
using UnityEngine.UI;

namespace UIPlugin
{
    public class UdpSliderBinder : MonoBehaviour
    {
        [Header("Target UI")]
        public Slider targetSlider;

        [Header("Data Source (can be auto-found)")]
        public UdpHandReceiver handReceiver;

        public enum Source
        {
            // ✅ 建议：UI 上“Shape / Roughness / Light”的滑条都绑定到 Hue01
            Hue01,           // handReceiver.latestHue01 (0..1)

            // 颜色相关（可选）
            Sat01,           // handReceiver.latestSat01 (0..1)
            Val01,           // handReceiver.latestVal01 (0..1)

            // 兼容保留：如果你仍然想显示 controlSlider
            ControlSlider01  // handReceiver.latestControlSlider01 (0..1)
        }

        [Header("Select Which Value To Bind")]
        public Source source = Source.Hue01; // ✅ 默认改为 Hue01

        [Header("Optional: Bind 'Locked' to interactable")]
        [Tooltip("若开启：当对应 slider 的 locked=true 时，将 targetSlider.interactable=false（只读）")]
        public bool applyLockedToInteractable = false;

        [Header("Mapping  (value = clamp01(x)*multiply + add)")]
        public float multiply = 1f;
        public float add = 0f;

        [Header("Clamp To Slider Range")]
        public bool clampToSliderMinMax = true;

        [Header("Debug")]
        public bool debugLog = true;
        public float debugLogInterval = 1.0f;

        private float _tLastLog = -999f;

        void Awake()
        {
            if (targetSlider == null)
                targetSlider = GetComponent<Slider>();
        }

        void Start()
        {
            if (handReceiver == null)
                handReceiver = FindObjectOfType<UdpHandReceiver>(true);

            if (debugLog)
                Debug.Log($"[UdpSliderBinder] Start on {name} | slider={(targetSlider ? targetSlider.name : "NULL")} | receiver={(handReceiver ? handReceiver.name : "NULL")} | source={source}");
        }

        void Update()
        {
            if (handReceiver == null)
                handReceiver = FindObjectOfType<UdpHandReceiver>(true);

            if (targetSlider == null)
                targetSlider = GetComponent<Slider>();

            if (targetSlider == null || handReceiver == null)
            {
                MaybeLog($"[UdpSliderBinder] Missing refs on {name} | slider={(targetSlider ? "OK" : "NULL")} receiver={(handReceiver ? "OK" : "NULL")}");
                return;
            }

            float x01 = 0f;
            bool locked = false;

            switch (source)
            {
                case Source.Hue01:
                    x01 = handReceiver.latestHue01;
                    locked = handReceiver.latestHueLocked;
                    break;

                case Source.Sat01:
                    x01 = handReceiver.latestSat01;
                    locked = false; // S/V 通常不做 locked
                    break;

                case Source.Val01:
                    x01 = handReceiver.latestVal01;
                    locked = false;
                    break;

                case Source.ControlSlider01:
                default:
                    x01 = handReceiver.latestControlSlider01;
                    locked = handReceiver.latestControlSliderLocked;
                    break;
            }

            float value = Mathf.Clamp01(x01) * multiply + add;

            // 可选：限制到 Slider 组件的 min/max（避免 UI min/max 不是 0..1 时数值溢出）
            if (clampToSliderMinMax)
                value = Mathf.Clamp(value, targetSlider.minValue, targetSlider.maxValue);

            // ✅ 不触发 onValueChanged，避免回调循环
            targetSlider.SetValueWithoutNotify(value);

            // ✅ 可选：把 locked 映射为不可交互（只读）
            if (applyLockedToInteractable)
                targetSlider.interactable = !locked;

            MaybeLog($"[UdpSliderBinder] {name} <- {source} x01={x01:F3} locked={locked} value={value:F3} sliderRange=[{targetSlider.minValue},{targetSlider.maxValue}]");
        }

        void MaybeLog(string msg)
        {
            if (!debugLog) return;
            if (Time.time - _tLastLog < debugLogInterval) return;
            _tLastLog = Time.time;
            Debug.Log(msg);
        }
    }
}
