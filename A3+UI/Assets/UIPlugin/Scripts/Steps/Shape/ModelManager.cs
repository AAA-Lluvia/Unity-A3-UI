using UnityEngine;
namespace UIPlugin
{
    public class ModelManager : MonoBehaviour
    {
        [Header("All Models")]
        public GameObject[] models;

        private int currentIndex = 0;

        void Start()
        {
            ShowModel(0);
        }

        public void ShowModel(int index)
        {
            if (index < 0 || index >= models.Length) return;

            // 关闭所有模型
            for (int i = 0; i < models.Length; i++)
            {
                models[i].SetActive(false);
            }

            // 打开选中的模型
            models[index].SetActive(true);
            currentIndex = index;
        }

        public Renderer GetCurrentRenderer()
        {
            return models[currentIndex].GetComponentInChildren<Renderer>();
        }
    }
}