using UnityEngine;
using UnityEngine.UI;

public class ShapeSwitcher : MonoBehaviour
{
    public GameObject shapeA;
    public GameObject shapeB;
    public GameObject shapeC;

    public void SelectA()
    {
        shapeA.SetActive(true);
        shapeB.SetActive(false);
        shapeC.SetActive(false);
    }

    public void SelectB()
    {
        shapeA.SetActive(false);
        shapeB.SetActive(true);
        shapeC.SetActive(false);
    }

    public void SelectC()
    {
        shapeA.SetActive(false);
        shapeB.SetActive(false);
        shapeC.SetActive(true);
    }
}
