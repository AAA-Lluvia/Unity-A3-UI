using UnityEngine;
using UnityEngine.UI;
namespace UIPlugin
{
    public class ModelScaleController : MonoBehaviour
    {
        public Slider scaleXSlider;
        public ModelManager modelManager;

        void Start()
        {
            scaleXSlider.onValueChanged.AddListener(OnScaleXChanged);
            ApplyScale();
        }

        void OnScaleXChanged(float value)
        {
            ApplyScale();
        }

        void ApplyScale()
        {
            GameObject model = modelManager.gameObject
                .GetComponent<ModelManager>()
                .GetCurrentRenderer()
                .gameObject;

            Vector3 scale = model.transform.localScale;
            scale.x = scaleXSlider.value;
            model.transform.localScale = scale;
        }

        // 在切换模型后调用
        public void OnModelChanged()
        {
            ApplyScale();
        }
    }
}