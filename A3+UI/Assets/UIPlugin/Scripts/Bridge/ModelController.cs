using UnityEngine;

namespace UIPlugin
{
    public class ModelController : MonoBehaviour
    {
        [Header("Models")]
        public GameObject[] models;

        private int currentIndex = 0;

        void Start()
        {
            ShowModel(0);
        }

        public void ShowModel(int index)
        {
            if (models == null || models.Length == 0) return;
            if (index < 0 || index >= models.Length) return;

            for (int i = 0; i < models.Length; i++)
            {
                models[i].SetActive(i == index);
            }

            currentIndex = index;
        }

        public GameObject GetCurrentModel()
        {
            return models[currentIndex];
        }
    }
}
