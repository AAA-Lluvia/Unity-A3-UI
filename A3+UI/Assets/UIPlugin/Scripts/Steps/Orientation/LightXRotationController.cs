using UnityEngine;
using UnityEngine.UI;

namespace UIPlugin
{
    public class LightXRotationController : MonoBehaviour
    {
        [Header("Target")]
        public Light previewLight;

        [Header("UI")]
        public Slider xRotationSlider;

        void Awake()
        {
            if (xRotationSlider == null)
                xRotationSlider = GetComponent<Slider>();
        }

        void Start()
        {
            if (xRotationSlider != null)
            {
                xRotationSlider.onValueChanged.AddListener(OnSliderChanged);
                OnSliderChanged(xRotationSlider.value); // 初始化一次
            }
        }

        void OnDestroy()
        {
            if (xRotationSlider != null)
                xRotationSlider.onValueChanged.RemoveListener(OnSliderChanged);
        }

        void OnSliderChanged(float value)
        {
            if (previewLight == null) return;

            Vector3 rot = previewLight.transform.eulerAngles;
            previewLight.transform.eulerAngles = new Vector3(
                value,
                rot.y,
                rot.z
            );
        }
    }
}
