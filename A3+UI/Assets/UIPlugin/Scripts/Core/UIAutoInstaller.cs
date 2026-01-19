using UnityEngine;

namespace UIPlugin
{
    public static class UIAutoInstaller
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void InstallUI()
        {
            // 1️⃣ 如果 Scene 里已经有 UI_Root，就不重复创建
            if (GameObject.FindObjectOfType<UIPluginRoot>() != null)
            {
                return;
            }

            // 2️⃣ 从 Resources 加载 UI Prefab
            GameObject uiPrefab = Resources.Load<GameObject>("UI_Root");

            if (uiPrefab == null)
            {
                Debug.LogError("[UIPlugin] UI_Root prefab not found in Resources!");
                return;
            }

            // 3️⃣ 实例化 UI
            GameObject uiInstance = Object.Instantiate(uiPrefab);
            uiInstance.name = "UI_Root (Auto)";
        }
    }
}
