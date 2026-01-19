using UnityEngine;
using UnityEngine.UI;
namespace UIPlugin
{
    public class HSVColorController : MonoBehaviour
    {
        public Slider sliderH;
        public Slider sliderS;
        public Slider sliderV;

        public ModelManager modelManager;

        private Material currentMaterial;

        void Start()
        {
            sliderH.onValueChanged.AddListener(_ => UpdateColor());
            sliderS.onValueChanged.AddListener(_ => UpdateColor());
            sliderV.onValueChanged.AddListener(_ => UpdateColor());

            UpdateTargetMaterial();
            UpdateColor();
        }

        void UpdateTargetMaterial()
        {
            Renderer r = modelManager.GetCurrentRenderer();
            if (r != null)
            {
                currentMaterial = r.material;
            }
        }

        void UpdateColor()
        {
            if (currentMaterial == null) return;

            float h = sliderH.value / 360f;
            float s = sliderS.value;
            float v = sliderV.value;

            currentMaterial.color = Color.HSVToRGB(h, s, v);
        }

        // 👉 给 Shape 切换时调用
        public void OnModelChanged()
        {
            UpdateTargetMaterial();
            UpdateColor();
        }
    }
}