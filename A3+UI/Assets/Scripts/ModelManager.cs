using System.Collections.Generic;
using UnityEngine;

public class ModelManager : MonoBehaviour
{
    [Header("模型列表")]
    public List<GameObject> models = new List<GameObject>();
    public int currentIndex = 0;

    [Header("形状参数（-1~1）")]
    [Range(-1f, 1f)]
    public float shapeValue = 0f;

    [Header("V2：slider 绝对值映射")]
    [Tooltip("slider(0~1) 映射到 shapeValue(-1~1) 的曲线。默认线性。")]
    public AnimationCurve sliderToShapeCurve = AnimationCurve.Linear(0, 0, 1, 1);

    [Header("V2b：中点为原始形状（推荐）")]
    [Tooltip("开启后：Slider 0.5 对应 shapeValue=0（原始形状）。0→压缩，1→拉伸。")]
    public bool centerIsNeutral = true;

    [Header("形状缩放范围（当 centerIsNeutral=true 时生效）")]
    [Tooltip("压缩端最小缩放系数（slider=0 -> factor=minScaleFactor）。建议 0.5~0.8")]
    public float minScaleFactor = 0.6f;

    [Tooltip("拉伸端最大缩放系数（slider=1 -> factor=maxScaleFactor）。建议 1.2~2.0")]
    public float maxScaleFactor = 1.6f;

    [Tooltip("切换模型时是否把形状清零并应用（旧行为）。如果 perModelShape=true，一般建议关闭。")]
    public bool resetShapeOnModelSwitch = false;

    [Header("形状应用方式")]
    [Tooltip("形状系数应用到 X 轴缩放")]
    public bool applyToXScaleOnly = true;

    [Tooltip("是否为每个模型保存独立的 shapeValue。推荐开启。")]
    public bool perModelShape = true;

    [Header("调试")]
    public bool logShapeChanges = false;
    public float logEpsilon = 0.02f;

    private Vector3[] originalScales;

    // 每个模型一个 shape 值（可选）
    private float[] shapePerModel;

    // 防止频繁日志
    private float _lastLoggedShape;

    void Start()
    {
        CacheOriginalScales();
        ClampIndex();
        EnsurePerModelBuffer();
        UpdateActiveModel();
        ApplyShape(forceLog: true);
    }

    void ClampIndex()
    {
        if (models.Count <= 0)
        {
            currentIndex = 0;
            return;
        }
        currentIndex = Mathf.Clamp(currentIndex, 0, models.Count - 1);
    }

    void EnsurePerModelBuffer()
    {
        if (!perModelShape) return;

        if (shapePerModel == null || shapePerModel.Length != models.Count)
        {
            shapePerModel = new float[models.Count];
            for (int i = 0; i < shapePerModel.Length; i++)
                shapePerModel[i] = 0f;
        }

        // 同步当前 shapeValue 到数组（防止 inspector 初值不同步）
        if (models.Count > 0 && currentIndex >= 0 && currentIndex < shapePerModel.Length)
            shapePerModel[currentIndex] = shapeValue;
    }

    void CacheOriginalScales()
    {
        int count = models.Count;
        originalScales = new Vector3[count];

        for (int i = 0; i < count; i++)
        {
            if (models[i] != null)
                originalScales[i] = models[i].transform.localScale;
            else
                originalScales[i] = Vector3.one;
        }
    }

    void UpdateActiveModel()
    {
        for (int i = 0; i < models.Count; i++)
        {
            if (models[i] != null)
                models[i].SetActive(i == currentIndex);
        }
    }

    // ===========================
    // V1：旧接口（增量式）
    // ===========================
    public void AdjustShape(float delta)
    {
        if (models.Count == 0) return;

        shapeValue = Mathf.Clamp(shapeValue + delta, -1f, 1f);

        if (perModelShape)
        {
            EnsurePerModelBuffer();
            shapePerModel[currentIndex] = shapeValue;
        }

        ApplyShape(forceLog: false);
    }

    // ===========================
    // V2：新接口（更适合 slider，绝对值式）
    // sliderValue01: 0~1
    // ===========================
    public void SetShapeNormalized01(float sliderValue01)
    {
        if (models.Count == 0) return;

        sliderValue01 = Mathf.Clamp01(sliderValue01);

        if (centerIsNeutral)
        {
            // ✅ 你想要的语义：
            // slider=0.5 -> shapeValue=0 (原始形状)
            // slider<0.5 -> 压缩（shapeValue<0）
            // slider>0.5 -> 拉伸（shapeValue>0）
            float curved01 = Mathf.Clamp01(sliderToShapeCurve.Evaluate(sliderValue01)); // 0..1
            float t = (curved01 - 0.5f) * 2f; // -1..+1
            SetShapeValue(t);
        }
        else
        {
            // 旧的 0..1 -> -1..1
            float curved = Mathf.Clamp01(sliderToShapeCurve.Evaluate(sliderValue01));
            float v = Mathf.Lerp(-1f, 1f, curved);
            SetShapeValue(v);
        }
    }

    // 直接设置 shapeValue（-1~1）
    public void SetShapeValue(float v)
    {
        if (models.Count == 0) return;

        shapeValue = Mathf.Clamp(v, -1f, 1f);

        if (perModelShape)
        {
            EnsurePerModelBuffer();
            shapePerModel[currentIndex] = shapeValue;
        }

        ApplyShape(forceLog: false);
    }

    // ===========================
    // 模型切换：可保持每个模型的 shape 或重置
    // ===========================
    public void NextModel()
    {
        if (models.Count == 0) return;

        SaveCurrentShapeIfNeeded();

        currentIndex++;
        if (currentIndex >= models.Count) currentIndex = 0;

        OnModelSwitched();
        Debug.Log("切换到模型: " + currentIndex);
    }

    public void PreviousModel()
    {
        if (models.Count == 0) return;

        SaveCurrentShapeIfNeeded();

        currentIndex--;
        if (currentIndex < 0) currentIndex = models.Count - 1;

        OnModelSwitched();
        Debug.Log("切换到模型: " + currentIndex);
    }

    void SaveCurrentShapeIfNeeded()
    {
        if (!perModelShape) return;
        EnsurePerModelBuffer();
        shapePerModel[currentIndex] = shapeValue;
    }

    void OnModelSwitched()
    {
        EnsurePerModelBuffer();
        UpdateActiveModel();

        if (resetShapeOnModelSwitch)
        {
            shapeValue = 0f;
            if (perModelShape) shapePerModel[currentIndex] = shapeValue;
        }
        else
        {
            // 读取该模型之前保存的 shape
            if (perModelShape && shapePerModel != null && shapePerModel.Length == models.Count)
                shapeValue = shapePerModel[currentIndex];
        }

        ApplyShape(forceLog: true);
    }

    // ===========================
    // 核心：把 shapeValue 应用到当前模型
    // ===========================
    void ApplyShape(bool forceLog)
    {
        if (models.Count == 0) return;

        if (originalScales == null || originalScales.Length != models.Count)
            CacheOriginalScales();

        GameObject current = models[currentIndex];
        if (current == null) return;

        Vector3 baseScale = originalScales[currentIndex];

        float factor = 1f;

        if (centerIsNeutral)
        {
            // ✅ 中点稳定：shapeValue=0 -> factor=1（原始）
            // shapeValue<0 压缩：minScaleFactor -> 1
            // shapeValue>0 拉伸：1 -> maxScaleFactor
            if (shapeValue >= 0f)
                factor = Mathf.Lerp(1f, Mathf.Max(1f, maxScaleFactor), shapeValue);
            else
                factor = Mathf.Lerp(Mathf.Clamp(minScaleFactor, 0.001f, 1f), 1f, shapeValue + 1f);
        }
        else
        {
            // 旧逻辑：factor = 1 + shapeValue -> [0,2]（仍保留）
            factor = 1f + shapeValue;
            factor = Mathf.Max(0.001f, factor);
        }

        if (applyToXScaleOnly)
        {
            current.transform.localScale = new Vector3(
                baseScale.x * factor,
                baseScale.y,
                baseScale.z
            );
        }
        else
        {
            current.transform.localScale = baseScale * factor;
        }

        if (logShapeChanges)
        {
            if (forceLog || Mathf.Abs(shapeValue - _lastLoggedShape) >= logEpsilon)
            {
                _lastLoggedShape = shapeValue;
                Debug.Log($"[ModelManager] shapeValue={shapeValue:F3} factor={factor:F3} sliderMode={(centerIsNeutral ? "CenterNeutral" : "Legacy")}");
            }
        }
    }

    public void ResetShape()
    {
        if (models.Count == 0) return;

        shapeValue = 0f;

        if (perModelShape)
        {
            EnsurePerModelBuffer();
            shapePerModel[currentIndex] = shapeValue;
        }

        if (originalScales == null || originalScales.Length != models.Count)
            CacheOriginalScales();

        GameObject current = models[currentIndex];
        if (current != null)
            current.transform.localScale = originalScales[currentIndex];

        if (logShapeChanges)
            Debug.Log("[ModelManager] 形状已重置（回到原始缩放）");
    }
}
