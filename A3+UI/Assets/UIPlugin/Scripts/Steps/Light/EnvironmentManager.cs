using UnityEngine;
namespace UIPlugin
{
    public class EnvironmentManager : MonoBehaviour
    {
        [Header("Skybox Materials")]
        public Material[] skyboxes;

        void Start()
        {
            // 默认第一个环境
            if (skyboxes.Length > 0)
            {
                ApplyEnvironment(0);
            }
        }

        public void ApplyEnvironment(int index)
        {
            if (index < 0 || index >= skyboxes.Length)
                return;

            RenderSettings.skybox = skyboxes[index];

            // 重要：刷新环境光照（否则反射不更新）
            DynamicGI.UpdateEnvironment();
        }
    }
}