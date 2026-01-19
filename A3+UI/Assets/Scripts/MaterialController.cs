using System.Collections.Generic;
using UnityEngine;

public class MaterialController : MonoBehaviour
{
    public ModelManager modelManager;

    // ====== 基础材质 & 类型 ======
    [Header("基础材质（不填则沿用原来的单材质模式）")]
    [Tooltip("非常光滑的金属材质（你现在用在 sphere / golfball 上的那个）")]
    public Material metalBaseMaterial;

    [Tooltip("非常光滑的非金属陶瓷材质")]
    public Material ceramicBaseMaterial;

    public enum MaterialKind
    {
        Metal = 0,
        Ceramic = 1
    }

    [Header("当前材质类型（调试用）")]
    public MaterialKind currentKind = MaterialKind.Metal;

    [Header("公共粗糙度（0=光滑,1=粗糙）")]
    [Range(0f, 1f)]
    public float roughness = 0.5f;
    public float defaultRoughness = 0.5f;

    /// <summary>
    /// 是否启用“金属 / 陶瓷”材质切换功能（两个基础材质都填了才启用）
    /// </summary>
    public bool EnableMaterialSelection =>
        metalBaseMaterial != null && ceramicBaseMaterial != null;

    // ====== V2：建议每个模型独立保持 roughness（可选） ======
    [Header("V2：按模型保存粗糙度（推荐）")]
    [Tooltip("开启后：每个模型都有自己独立的 roughness，不会因为切模型而丢失上一次调节。")]
    public bool perModelRoughness = true;

    private float[] roughnessPerModel;

    // ====== 运行时材质实例缓存（避免频繁 new Material） ======
    // Key: model instance id
    // Value: instance material per kind
    private class MaterialInstancePack
    {
        public Material metalInst;
        public Material ceramicInst;
        public Material singleInst;
    }

    private Dictionary<int, MaterialInstancePack> _matCache = new Dictionary<int, MaterialInstancePack>();

    // ====== 对外接口：粗糙度调整（V1：增量式） ======
    public void AdjustRoughness(float delta)
    {
        SetRoughness(Mathf.Clamp01(roughness + delta));
    }

    // ====== 对外接口：粗糙度（V2：slider 绝对值） ======
    public void SetRoughnessNormalized01(float sliderValue01)
    {
        SetRoughness(Mathf.Clamp01(sliderValue01));
    }

    public void SetRoughness(float value01)
    {
        roughness = Mathf.Clamp01(value01);
        SaveRoughnessToCurrentModelIfNeeded();
        ApplyMaterialAndRoughness();
    }

    public void ResetRoughness()
    {
        SetRoughness(defaultRoughness);
        Debug.Log("粗糙度已重置到默认值");
    }

    // ====== 对外接口：材质类型切换 ======
    public void NextMaterial()
    {
        if (!EnableMaterialSelection) return;

        currentKind = (currentKind == MaterialKind.Metal)
            ? MaterialKind.Ceramic
            : MaterialKind.Metal;

        ApplyMaterialAndRoughness();
        Debug.Log($"[MaterialController] 切换到材质：{currentKind} (保持当前粗糙度 = {roughness})");
    }

    public void PreviousMaterial()
    {
        // 目前只有两种材质，上一种和下一种逻辑相同
        NextMaterial();
    }

    public void ResetMaterialKindKeepingRoughness()
    {
        if (!EnableMaterialSelection) return;
        currentKind = MaterialKind.Metal;
        ApplyMaterialAndRoughness();
        Debug.Log("[MaterialController] 材质类型重置为 Metal，保持当前粗糙度不变");
    }

    public void ResetMaterialSelection()
    {
        if (!EnableMaterialSelection)
        {
            ResetRoughness();
            return;
        }

        currentKind = MaterialKind.Metal;
        SetRoughness(defaultRoughness);
        Debug.Log("[MaterialController] 材质选择已重置为默认（金属 + 默认粗糙度）");
    }

    // =========================================================
    // V2：给 InteractionManager / ModelManager 的辅助钩子
    // 当模型切换后，恢复该模型 roughness（若开启 perModelRoughness）
    // =========================================================
    public void OnModelSwitched()
    {
        LoadRoughnessFromCurrentModelIfNeeded();
        ApplyMaterialAndRoughness();
    }

    void EnsurePerModelBuffer()
    {
        if (!perModelRoughness) return;
        if (modelManager == null) return;

        int n = modelManager.models.Count;
        if (n <= 0) return;

        if (roughnessPerModel == null || roughnessPerModel.Length != n)
        {
            roughnessPerModel = new float[n];
            for (int i = 0; i < n; i++) roughnessPerModel[i] = defaultRoughness;
        }

        // 同步一次当前 index
        int idx = modelManager.currentIndex;
        if (idx >= 0 && idx < roughnessPerModel.Length)
            roughnessPerModel[idx] = roughness;
    }

    void SaveRoughnessToCurrentModelIfNeeded()
    {
        if (!perModelRoughness) return;
        if (modelManager == null) return;

        EnsurePerModelBuffer();
        int idx = modelManager.currentIndex;
        if (roughnessPerModel != null && idx >= 0 && idx < roughnessPerModel.Length)
            roughnessPerModel[idx] = roughness;
    }

    void LoadRoughnessFromCurrentModelIfNeeded()
    {
        if (!perModelRoughness) return;
        if (modelManager == null) return;

        EnsurePerModelBuffer();
        int idx = modelManager.currentIndex;

        if (roughnessPerModel != null && idx >= 0 && idx < roughnessPerModel.Length)
            roughness = roughnessPerModel[idx];
        else
            roughness = defaultRoughness;
    }

    // ====== 实际应用到模型上的逻辑（核心） ======
    void ApplyMaterialAndRoughness()
    {
        if (modelManager == null || modelManager.models == null || modelManager.models.Count == 0) return;

        int idx = modelManager.currentIndex;
        if (idx < 0 || idx >= modelManager.models.Count) return;

        GameObject current = modelManager.models[idx];
        if (current == null) return;

        Renderer r = current.GetComponentInChildren<Renderer>();
        if (r == null) Debug.LogError("[Color] Renderer not found on model or children!");
        if (r == null) return;

        // 确保 roughnessPerModel 与当前模型同步（避免 model 列表变化导致数组过期）
        EnsurePerModelBuffer();

        // 保留当前颜色（你原本的需求）
        Color colorToKeep = Color.white;
        Material existing = Application.isPlaying ? r.material : r.sharedMaterial;
        if (existing != null && existing.HasProperty("_Color"))
            colorToKeep = existing.color;

        // 单材质模式：不切换基材，只调整 smoothness
        if (!EnableMaterialSelection)
        {
            Material inst = GetOrCreateSingleInstance(current, r, existing);
            ApplySmoothnessToMaterial(inst, roughness);
            ApplyColorToMaterial(inst, colorToKeep);
            AssignMaterialToRenderer(r, inst);
            return;
        }

        // 多材质：按 currentKind 选择对应实例（每个模型缓存实例，避免不断 new）
        Material targetInst = GetOrCreateKindInstance(current, r, colorToKeep);

        if (targetInst == null)
        {
            // 回退：用现有材质调 smoothness
            Material fallback = Application.isPlaying ? r.material : r.sharedMaterial;
            if (fallback == null) return;

            ApplySmoothnessToMaterial(fallback, roughness);
            ApplyColorToMaterial(fallback, colorToKeep);
            AssignMaterialToRenderer(r, fallback);

            Debug.LogWarning("[MaterialController] 基础材质为空，回退到现有材质粗糙度控制。");
            return;
        }

        ApplySmoothnessToMaterial(targetInst, roughness);
        ApplyColorToMaterial(targetInst, colorToKeep);
        AssignMaterialToRenderer(r, targetInst);
    }

    MaterialInstancePack GetOrCreatePack(GameObject go)
    {
        int id = go.GetInstanceID();
        if (_matCache.TryGetValue(id, out var pack) && pack != null)
            return pack;

        pack = new MaterialInstancePack();
        _matCache[id] = pack;
        return pack;
    }

    Material GetOrCreateSingleInstance(GameObject go, Renderer r, Material existing)
    {
        var pack = GetOrCreatePack(go);
        if (pack.singleInst != null) return pack.singleInst;

        // 单材质模式：优先基于 existing 实例化（避免修改 shared）
        Material baseMat = existing != null ? existing : r.sharedMaterial;
        if (baseMat == null) return null;

        pack.singleInst = new Material(baseMat);
        pack.singleInst.name = baseMat.name + "_SingleInst";
        return pack.singleInst;
    }

    Material GetOrCreateKindInstance(GameObject go, Renderer r, Color colorToKeep)
    {
        var pack = GetOrCreatePack(go);

        if (currentKind == MaterialKind.Metal)
        {
            if (pack.metalInst == null)
            {
                if (metalBaseMaterial == null) return null;
                pack.metalInst = new Material(metalBaseMaterial);
                pack.metalInst.name = metalBaseMaterial.name + "_MetalInst";
            }
            return pack.metalInst;
        }
        else
        {
            if (pack.ceramicInst == null)
            {
                if (ceramicBaseMaterial == null) return null;
                pack.ceramicInst = new Material(ceramicBaseMaterial);
                pack.ceramicInst.name = ceramicBaseMaterial.name + "_CeramicInst";
            }
            return pack.ceramicInst;
        }
    }

    void ApplySmoothnessToMaterial(Material mat, float rough01)
    {
        if (mat == null) return;

        float smoothness = 1f - Mathf.Clamp01(rough01);

        if (mat.HasProperty("_Glossiness"))
            mat.SetFloat("_Glossiness", smoothness);
        else if (mat.HasProperty("_Smoothness"))
            mat.SetFloat("_Smoothness", smoothness);
    }

    void ApplyColorToMaterial(Material mat, Color c)
    {
        if (mat == null) return;
        if (mat.HasProperty("_Color"))
            mat.color = c;
    }

    void AssignMaterialToRenderer(Renderer r, Material mat)
    {
        if (r == null || mat == null) return;

        // Play 模式下用 r.material（实例材质），编辑器下尽量用 sharedMaterial
        if (Application.isPlaying)
            r.material = mat;
        else
            r.sharedMaterial = mat;
    }

    void OnDestroy()
    {
        // 清理缓存的实例材质（避免运行时创建的材质残留）
        foreach (var kv in _matCache)
        {
            var pack = kv.Value;
            if (pack == null) continue;

            if (pack.metalInst != null) Destroy(pack.metalInst);
            if (pack.ceramicInst != null) Destroy(pack.ceramicInst);
            if (pack.singleInst != null) Destroy(pack.singleInst);
        }
        _matCache.Clear();
    }
}
