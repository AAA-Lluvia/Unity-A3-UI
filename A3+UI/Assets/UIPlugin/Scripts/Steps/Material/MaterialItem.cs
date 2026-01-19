using UnityEngine;
using UnityEngine.UI;
namespace UIPlugin
{
    public class MaterialItem : MonoBehaviour
    {
        [Header("Material Data")]
        public Material targetMaterial;

        [Header("UI")]
        public Image previewImage;

        private MaterialController materialController;

        void Start()
        {
            materialController = FindObjectOfType<MaterialController>();
        }

        public void OnClick()
        {
            if (materialController != null)
            {
                materialController.ApplyMaterial(targetMaterial);
            }
        }
    }
}