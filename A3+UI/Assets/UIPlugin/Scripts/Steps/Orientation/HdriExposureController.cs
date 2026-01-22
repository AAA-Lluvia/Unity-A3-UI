using UnityEngine;
using UnityEngine.UI;

namespace UIPlugin
{
    public class HdriExposureController : MonoBehaviour
    {
        [Header("Target")]
        public HdriLightController hdriController;

        [Header("UI")]
        public Slider exposureSlider;

        [Header("Mapping")]
        public float minExposure = 0f;
        public float maxExposure = 8f;

        void Awake()
        {
            if (exposureSlider == null)
                exposureSlider = GetComponent<Slider>();
        }

        void Start()
        {
            if (hdriController == null)
                hdriController = Object.FindFirstObjectByType<HdriLightController>();

            if (exposureSlider != null)
            {
                exposureSlider.minValue = minExposure;
                exposureSlider.maxValue = maxExposure;

                exposureSlider.onValueChanged.AddListener(OnSliderChanged);
                OnSliderChanged(exposureSlider.value);
            }
        }

        void OnDestroy()
        {
            if (exposureSlider != null)
                exposureSlider.onValueChanged.RemoveListener(OnSliderChanged);
        }

        void OnSliderChanged(float value)
        {
            if (hdriController == null) return;

            // 这里用你 HdriLightController 的“绝对值”接口（如果你只有 normalized 接口，见下方备注）
            hdriController.SetExposureAbsolute(value);
        }
    }
}
