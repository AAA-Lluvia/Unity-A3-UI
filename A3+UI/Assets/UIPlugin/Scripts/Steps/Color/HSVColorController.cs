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
        private Renderer _cachedRenderer;

        void Start()
        {
            sliderH.onValueChanged.AddListener(_ => UpdateColor());
            sliderS.onValueChanged.AddListener(_ => UpdateColor());
            sliderV.onValueChanged.AddListener(_ => UpdateColor());

            UpdateTargetMaterial();
            UpdateColor();
        }

        void Update()
        {
            // ✅ Slider 可能被 SetValueWithoutNotify 更新，所以每帧强制应用
            UpdateTargetMaterial();
            UpdateColor();
        }

        void UpdateTargetMaterial()
        {
            if (modelManager == null) return;

            Renderer r = modelManager.GetCurrentRenderer();
            if (r == null) return;

            if (_cachedRenderer != r || currentMaterial == null)
            {
                _cachedRenderer = r;
                currentMaterial = r.material; // 运行时实例材质
            }
        }

        void UpdateColor()
        {
            if (currentMaterial == null) return;

            float h = (sliderH != null ? sliderH.value : 0f) / 360f;
            float s = (sliderS != null ? sliderS.value : 0f);
            float v = (sliderV != null ? sliderV.value : 0f);

            Color rgb = Color.HSVToRGB(h, s, v);

            if (currentMaterial.HasProperty("_BaseColor"))
                currentMaterial.SetColor("_BaseColor", rgb);

            if (currentMaterial.HasProperty("_Color"))
                currentMaterial.SetColor("_Color", rgb);
        }

        public void OnModelChanged()
        {
            UpdateTargetMaterial();
            UpdateColor();
        }
    }
}
