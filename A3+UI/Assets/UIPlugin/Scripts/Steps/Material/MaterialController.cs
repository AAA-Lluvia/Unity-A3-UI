using UnityEngine;
namespace UIPlugin
{
    public class MaterialController : MonoBehaviour
    {
        [Header("Target Renderers")]
        public Renderer[] targetRenderers;

        private Material currentMaterial;

        // ⭐ 核心：供 MaterialItem 调用
        public void ApplyMaterial(Material mat)
        {
            if (mat == null) return;

            currentMaterial = mat;

            foreach (var r in targetRenderers)
            {
                r.material = currentMaterial;
            }
        }

        // ⭐ Rough → Smooth Slider 调用
        public void SetSmoothness(float value)
        {
            if (currentMaterial == null) return;

            // URP / Standard 通用
            if (currentMaterial.HasProperty("_Smoothness"))
            {
                currentMaterial.SetFloat("_Smoothness", value);
            }
        }
    }
}