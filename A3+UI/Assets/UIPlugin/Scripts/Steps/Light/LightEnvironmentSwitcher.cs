using UnityEngine;
namespace UIPlugin
{
    public class LightEnvironmentSwitcher : MonoBehaviour
    {
        [Header("Skybox Materials")]
        public Material[] skyboxMaterials;

        [Header("Optional")]
        public Light directionalLight;

        void Start()
        {
            if (skyboxMaterials.Length > 0)
            {
                ApplyEnvironment(0);
            }
        }

        public void ApplyEnvironment(int index)
        {
            if (index < 0 || index >= skyboxMaterials.Length) return;

            RenderSettings.skybox = skyboxMaterials[index];
            DynamicGI.UpdateEnvironment();

            // 可选：同步方向光强度（你以后可以扩展）
            if (directionalLight != null)
            {
                directionalLight.intensity = 1.0f;
            }
        }
    }
}
