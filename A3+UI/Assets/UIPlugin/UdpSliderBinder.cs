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
            ControlSlider01, // handReceiver.latestControlSlider01 (0..1)  —— 给 Shape/Material/Light 用
            Hue01,           // handReceiver.latestHue01 (0..1)
            Sat01,           // handReceiver.latestSat01 (0..1)
            Val01            // handReceiver.latestVal01 (0..1)
        }

        [Header("Select Which Value To Bind")]
        public Source source = Source.ControlSlider01;

        [Header("Mapping  (value = clamp01(x)*multiply + add)")]
        public float multiply = 1f;
        public float add = 0f;

        [Header("Debug")]
        public bool debugLog = true;
        public float debugLogInterval = 1.0f;

        private float _tLastLog = -999f;

        void Awake()
        {
            // Auto bind slider if not assigned
            if (targetSlider == null)
                targetSlider = GetComponent<Slider>();
        }

        void Start()
        {
            // Auto find receiver if not assigned
            if (handReceiver == null)
                handReceiver = FindObjectOfType<UdpHandReceiver>(true);

            if (debugLog)
                Debug.Log($"[UdpSliderBinder] Start on {name} | slider={(targetSlider ? targetSlider.name : "NULL")} | receiver={(handReceiver ? handReceiver.name : "NULL")} | source={source}");
        }

        void Update()
        {
            // In Auto UI, receiver might appear after instantiation; try again if null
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

            switch (source)
            {
                case Source.Hue01:
                    x01 = handReceiver.latestHue01;
                    break;
                case Source.Sat01:
                    x01 = handReceiver.latestSat01;
                    break;
                case Source.Val01:
                    x01 = handReceiver.latestVal01;
                    break;

                case Source.ControlSlider01:
                default:
                    // ⚠️ 如果你的 UdpHandReceiver 里还没有 latestControlSlider01，这里会编译报错
                    // 那就说明你的 Receiver 版本和 InteractionManager 用的字段不一致（见下方“必查点#2”）
                    x01 = handReceiver.latestControlSlider01;
                    break;
            }

            float value = Mathf.Clamp01(x01) * multiply + add;

            // ✅ 不触发 onValueChanged，避免回调循环
            targetSlider.SetValueWithoutNotify(value);

            MaybeLog($"[UdpSliderBinder] {name} <- {source} x01={x01:F3} value={value:F3} sliderRange=[{targetSlider.minValue},{targetSlider.maxValue}]");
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
