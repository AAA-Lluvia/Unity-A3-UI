using UnityEngine;
using UnityEngine.UI;
namespace UIPlugin
{
    public class LightXRotationController : MonoBehaviour
    {
        public Light previewLight;
        public Slider xRotationSlider;

        void Start()
        {
            xRotationSlider.onValueChanged.AddListener(OnSliderChanged);
            OnSliderChanged(xRotationSlider.value);
        }

        void OnSliderChanged(float value)
        {
            Vector3 rot = previewLight.transform.eulerAngles;
            previewLight.transform.eulerAngles = new Vector3(
                value,
                rot.y,
                rot.z
            );
        }
    }
}