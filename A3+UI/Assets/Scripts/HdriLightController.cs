using System.Collections;
using UnityEngine;

/// =======================================================
/// HDRI 环境光控制（Skybox/Panoramic） + 反射探针运行时更新
/// ✅ 新增：HDRI 列表切换（8 张）并整合进本脚本（不新建控制器）
/// 兼容：
/// - V1：通过 move(Up/Down/Left/Right) 控制曝光/旋转
/// - V2：通过 sliderDelta 调用 AdjustExposure(delta)/AdjustRotation(delta)（增量）
/// - V2(Absolute)：通过 slider01 调用 SetExposureNormalized01/SetRotationNormalized01（绝对值）
/// - ✅ HDRI 切换：SetHDRIIndex/NextHDRI/PreviousHDRI（用于你的第一阶段 BackgroundSelection）
///
/// ✅ 新增：SetExposureAbsolute(exposure)
/// - UI 使用绝对曝光更直观：exposureMin~exposureMax
/// - 内部仍复用 SetExposureNormalized01(t01)
/// =======================================================
public class HdriLightController : MonoBehaviour
{
    [Header("HDRI Skybox 材质")]
    [Tooltip("用于环境光的 HDRI Skybox 材质（Skybox/Panoramic）")]
    public Material skyboxMaterial;

    [Tooltip("是否在 Start 时把该材质自动赋给 RenderSettings.skybox")]
    public bool assignToRenderSettings = true;

    // =======================================================
    // ✅ HDRI 列表切换（整合进本脚本）
    // =======================================================
    [Header("✅ HDRI 列表切换（Skybox/Panoramic）")]
    [Tooltip("8 张 HDRI 贴图（.hdr/.exr）。会写入 skyboxMaterial 的 _MainTex（Pano）。")]
    public Texture[] hdriTextures;

    [Tooltip("启动时默认使用的 HDRI 索引（0-based）。")]
    public int defaultHDRIIndex = 0;

    [Tooltip("切换 HDRI 时是否强制刷新（GI + 反射探针）。建议开启。")]
    public bool refreshOnHDRISwitch = true;

    [Tooltip("Skybox/Panoramic 的贴图属性名。默认 _MainTex。若你改了 shader/属性名可在这改。")]
    public string panoramicTextureProperty = "_MainTex";

    [Tooltip("当前 HDRI 索引（运行时只读/可观察）。")]
    [SerializeField] private int currentHDRIIndex = 0;

    // -------------------------
    // V1: move 控制灵敏度（保留）
    // -------------------------
    [Header("V1：move 控制灵敏度")]
    [Tooltip("右手左右移动 → 绕 X 轴旋转速度（度/秒）")]
    public float rotationXSpeed = 30f;

    [Tooltip("右手上下移动 → 绕 Y 轴旋转速度（度/秒）")]
    public float rotationYSpeed = 45f;

    [Tooltip("左手上下移动 → 曝光变化速度（单位/秒）")]
    public float exposureSpeed = 0.6f;

    // -------------------------
    // V2: sliderDelta 控制灵敏度（增量）（保留）
    // -------------------------
    [Header("V2：sliderDelta 控制灵敏度（增量 AdjustXxx(delta)）")]
    [Tooltip("sliderDelta=1 对应曝光变化量（单位）。建议 0.6~2.0")]
    public float exposurePerSliderDelta = 1.2f;

    [Tooltip("sliderDelta=1 对应 Yaw 旋转角度（度）。建议 60~240")]
    public float yawDegreesPerSliderDelta = 120f;

    // -------------------------
    // V2: slider01 控制（绝对值）（新增：InteractionManager 最终版需要）
    // -------------------------
    [Header("V2：slider01 控制（绝对值 SetXxxNormalized01(t)）")]
    [Tooltip("曝光 slider 的 0~1 映射到 minExposure~maxExposure")]
    public bool enableAbsoluteExposure = true;

    [Tooltip("旋转 slider 的 0~1 映射到 yawMin~yawMax（默认 0~360）")]
    public bool enableAbsoluteRotation = true;

    [Tooltip("Yaw 最小值（度）。默认 0")]
    public float yawMinDegrees = 0f;

    [Tooltip("Yaw 最大值（度）。默认 360")]
    public float yawMaxDegrees = 360f;

    [Tooltip("Pitch 是否也用绝对值控制（通常不需要，保留扩展）")]
    public bool enableAbsolutePitch = false;

    [Tooltip("Pitch 最小值（度）")]
    public float pitchMinDegrees = -45f;

    [Tooltip("Pitch 最大值（度）")]
    public float pitchMaxDegrees = 45f;

    // -------------------------
    // ✅ 约束（真实写入 Skybox 的曝光范围）
    // -------------------------
    [Header("曝光范围（写入 Skybox _Exposure）")]
    [Tooltip("最小曝光值（若 Skybox Shader 支持 _Exposure）")]
    public float minExposure = 0.2f;

    [Tooltip("最大曝光值")]
    public float maxExposure = 3.5f;

    // -------------------------
    // ✅ 新增：UI 绝对曝光区间（更直观）
    // -------------------------
    [Header("UI 绝对曝光范围（用于 SetExposureAbsolute）")]
    [Tooltip("UI 绝对曝光滑条的最小值（只用于映射，不直接写入材质）。")]
    public float exposureMin = 0f;

    [Tooltip("UI 绝对曝光滑条的最大值（只用于映射，不直接写入材质）。")]
    public float exposureMax = 8f;

    // -------------------------
    // 反射探针更新
    // -------------------------
    [Header("反射探针（运行时更新）")]
    [Tooltip("把场景中的 Reflection Probe 拖进来；可多个。探针建议设置为 Realtime + Via Scripting。")]
    public ReflectionProbe[] reflectionProbes;

    [Tooltip("是否在 HDRI 变化后更新反射探针")]
    public bool updateReflectionProbes = true;

    [Tooltip("推荐开启：在“手势停止/没有移动”时才更新一次探针（最省性能）")]
    public bool updateProbeOnlyWhenIdle = true;

    [Tooltip("探针更新节流（秒）。太小会卡，太大反射更新不够及时。建议 0.2~0.6")]
    public float probeUpdateCooldown = 0.35f;

    [Tooltip("角度变化超过这个阈值才认为需要更新探针（度）")]
    public float probeMinAngleDelta = 1.0f;

    [Tooltip("曝光变化超过这个阈值才认为需要更新探针")]
    public float probeMinExposureDelta = 0.03f;

    // -------------------------
    // GI 更新
    // -------------------------
    [Header("环境（GI）更新")]
    [Tooltip("是否调用 DynamicGI.UpdateEnvironment() 更新环境光/默认反射（可能较重，建议开启节流）")]
    public bool updateDynamicGI = true;

    [Tooltip("GI 更新节流（秒）。建议 0.1~0.3")]
    public float giUpdateCooldown = 0.15f;

    // -------------------------
    // 内部状态
    // -------------------------
    private float currentPitch = 0f;      // 绕 X（对应 _XRotation，可选）
    private float currentYaw = 0f;        // 绕 Y（对应 _Rotation）
    private float currentExposure = 1f;   // 曝光

    private float initialPitch = 0f;
    private float initialYaw = 0f;
    private float initialExposure = 1f;

    private float _lastAppliedPitch;
    private float _lastAppliedYaw;
    private float _lastAppliedExposure;

    private bool _envDirty;
    private bool _probeDirty;
    private bool _probeRenderQueued;

    private float _nextAllowedProbeTime;
    private float _nextAllowedGITime;

    // ✅ HDRI 初始贴图缓存（用于 Reset / Cancel）
    private Texture _initialHDRITexture = null;

    void Start()
    {
        if (skyboxMaterial == null)
            skyboxMaterial = RenderSettings.skybox;

        if (skyboxMaterial == null)
        {
            Debug.LogWarning("HdriLightController：没有 Skybox 材质，环境光控制将不起作用。");
            return;
        }

        if (assignToRenderSettings)
            RenderSettings.skybox = skyboxMaterial;

        // ✅ 记录初始 HDRI（用于 Reset 或 Cancel）
        _initialHDRITexture = GetCurrentHDRITextureFromMaterial();

        // ✅ 启动时应用默认 HDRI（如果列表存在）
        if (hdriTextures != null && hdriTextures.Length > 0)
        {
            currentHDRIIndex = Mathf.Clamp(defaultHDRIIndex, 0, hdriTextures.Length - 1);
            ApplyHDRITexture(hdriTextures[currentHDRIIndex], forceRefresh: true);
        }
        else
        {
            // 没有列表就保持材质原贴图
            currentHDRIIndex = 0;
        }

        // 读取初值（若 shader 支持）
        initialExposure = (skyboxMaterial.HasProperty("_Exposure"))
            ? skyboxMaterial.GetFloat("_Exposure")
            : 1f;

        initialYaw = (skyboxMaterial.HasProperty("_Rotation"))
            ? skyboxMaterial.GetFloat("_Rotation")
            : 0f;

        initialPitch = (skyboxMaterial.HasProperty("_XRotation"))
            ? skyboxMaterial.GetFloat("_XRotation")
            : 0f;

        currentPitch = initialPitch;
        currentYaw = initialYaw;
        currentExposure = initialExposure;

        _lastAppliedPitch = currentPitch;
        _lastAppliedYaw = currentYaw;
        _lastAppliedExposure = currentExposure;

        // ✅ 兼容：如果 UI 绝对区间没设置好，则用真实曝光范围兜底
        if (exposureMax <= exposureMin)
        {
            exposureMin = minExposure;
            exposureMax = maxExposure;
        }

        ApplyToSkybox(force: true);
    }

    // =======================================================
    // ✅ HDRI 切换 API（BackgroundSelection 第一阶段用）
    // =======================================================

    /// <summary>
    /// 设置 HDRI 索引（0-based）。会写入 Skybox/Panoramic 的贴图属性（默认 _MainTex）。
    /// </summary>
    public void SetHDRIIndex(int index, bool forceRefresh = true)
    {
        if (skyboxMaterial == null) return;
        if (hdriTextures == null || hdriTextures.Length == 0) return;

        index = Mathf.Clamp(index, 0, hdriTextures.Length - 1);
        if (index == currentHDRIIndex && !forceRefresh) return;

        currentHDRIIndex = index;
        ApplyHDRITexture(hdriTextures[currentHDRIIndex], forceRefresh);
    }

    public void NextHDRI(bool forceRefresh = true)
    {
        if (hdriTextures == null || hdriTextures.Length == 0) return;
        int next = (currentHDRIIndex + 1) % hdriTextures.Length;
        SetHDRIIndex(next, forceRefresh);
    }

    public void PreviousHDRI(bool forceRefresh = true)
    {
        if (hdriTextures == null || hdriTextures.Length == 0) return;
        int prev = (currentHDRIIndex - 1 + hdriTextures.Length) % hdriTextures.Length;
        SetHDRIIndex(prev, forceRefresh);
    }

    /// <summary>
    /// 恢复到 Start 时的 Skybox 贴图（不依赖列表）。用于 cancel / reset 背景。
    /// </summary>
    public void ResetHDRIToInitial(bool forceRefresh = true)
    {
        if (skyboxMaterial == null) return;
        if (_initialHDRITexture == null)
        {
            Debug.LogWarning("ResetHDRIToInitial：未记录到 initial HDRI texture。");
            return;
        }

        ApplyHDRITexture(_initialHDRITexture, forceRefresh);

        // 如果 initial 也在列表里，顺带同步 index（可选）
        if (hdriTextures != null && hdriTextures.Length > 0)
        {
            for (int i = 0; i < hdriTextures.Length; i++)
            {
                if (hdriTextures[i] == _initialHDRITexture)
                {
                    currentHDRIIndex = i;
                    break;
                }
            }
        }
    }

    public int GetCurrentHDRIIndex() => currentHDRIIndex;

    // ✅ 实际写入材质贴图 + 刷新 GI/Probe
    private void ApplyHDRITexture(Texture tex, bool forceRefresh)
    {
        if (skyboxMaterial == null) return;
        if (tex == null)
        {
            Debug.LogWarning("ApplyHDRITexture：传入 tex 为 null，忽略。");
            return;
        }

        // Skybox/Panoramic 默认贴图属性名为 _MainTex
        if (skyboxMaterial.HasProperty(panoramicTextureProperty))
        {
            skyboxMaterial.SetTexture(panoramicTextureProperty, tex);
        }
        else
        {
            Debug.LogWarning($"HdriLightController：Skybox 材质不包含贴图属性 {panoramicTextureProperty}，请检查 shader 或修改 panoramicTextureProperty。");
        }

        RenderSettings.skybox = skyboxMaterial;

        _envDirty = true;
        _probeDirty = true;

        if (refreshOnHDRISwitch && forceRefresh)
        {
            if (updateDynamicGI)
                DynamicGI.UpdateEnvironment();

            if (updateReflectionProbes && reflectionProbes != null)
            {
                StartCoroutine(RenderProbesNextFrame());
            }
        }
        else
        {
            if (!updateProbeOnlyWhenIdle)
                TryRenderProbeIfDirty();

            if (updateDynamicGI && Time.time >= _nextAllowedGITime)
            {
                _nextAllowedGITime = Time.time + giUpdateCooldown;
                DynamicGI.UpdateEnvironment();
                _envDirty = false;
            }
        }
    }

    private Texture GetCurrentHDRITextureFromMaterial()
    {
        if (skyboxMaterial == null) return null;

        if (skyboxMaterial.HasProperty(panoramicTextureProperty))
            return skyboxMaterial.GetTexture(panoramicTextureProperty);

        return null;
    }

    // =======================================================
    // ✅ 新增：UI 绝对曝光接口（最小改动）
    // =======================================================
    /// <summary>
    /// UI 传入绝对曝光值（exposureMin~exposureMax），内部映射到 0..1 后复用 SetExposureNormalized01。
    /// </summary>
    public void SetExposureAbsolute(float exposure)
    {
        if (exposureMax <= exposureMin)
        {
            // 兜底：避免除零
            exposureMin = minExposure;
            exposureMax = maxExposure;
            if (exposureMax <= exposureMin) exposureMax = exposureMin + 0.0001f;
        }

        float t = Mathf.InverseLerp(exposureMin, exposureMax, exposure);
        SetExposureNormalized01(t);
    }

    // =======================================================
    // V2(Absolute)：InteractionManager 最终版需要（slider01 -> 绝对值控制）
    // =======================================================

    /// <summary>
    /// 把 slider 的 0~1 映射为曝光 minExposure~maxExposure（绝对值）
    /// </summary>
    public void SetExposureNormalized01(float t01)
    {
        if (!enableAbsoluteExposure) return;
        if (skyboxMaterial == null) return;

        t01 = Mathf.Clamp01(t01);
        float target = Mathf.Lerp(minExposure, maxExposure, t01);

        if (Mathf.Abs(target - currentExposure) <= 0.00001f)
        {
            if (updateProbeOnlyWhenIdle) TryRenderProbeIfDirty();
            return;
        }

        currentExposure = target;
        ApplyToSkybox(force: false);

        if (!updateProbeOnlyWhenIdle)
            TryRenderProbeIfDirty();
    }

    /// <summary>
    /// 把 slider 的 0~1 映射为 yawMin~yawMax（默认 0~360）（绝对值）
    /// </summary>
    public void SetRotationNormalized01(float t01)
    {
        if (!enableAbsoluteRotation) return;
        if (skyboxMaterial == null) return;

        t01 = Mathf.Clamp01(t01);
        float targetYaw = Mathf.Lerp(yawMinDegrees, yawMaxDegrees, t01);

        if (Mathf.Abs(yawMaxDegrees - yawMinDegrees) >= 359.9f)
            targetYaw = Mathf.Repeat(targetYaw, 360f);

        if (Mathf.Abs(Mathf.DeltaAngle(currentYaw, targetYaw)) <= 0.00001f)
        {
            if (updateProbeOnlyWhenIdle) TryRenderProbeIfDirty();
            return;
        }

        currentYaw = targetYaw;
        ApplyToSkybox(force: false);

        if (!updateProbeOnlyWhenIdle)
            TryRenderProbeIfDirty();
    }

    /// <summary>
    /// 可选：若未来你也想用 slider 控 pitch（绝对值）
    /// </summary>
    public void SetPitchNormalized01(float t01)
    {
        if (!enableAbsolutePitch) return;
        if (skyboxMaterial == null) return;

        t01 = Mathf.Clamp01(t01);
        float targetPitch = Mathf.Lerp(pitchMinDegrees, pitchMaxDegrees, t01);

        if (Mathf.Abs(Mathf.DeltaAngle(currentPitch, targetPitch)) <= 0.00001f)
        {
            if (updateProbeOnlyWhenIdle) TryRenderProbeIfDirty();
            return;
        }

        currentPitch = targetPitch;
        ApplyToSkybox(force: false);

        if (!updateProbeOnlyWhenIdle)
            TryRenderProbeIfDirty();
    }

    // =======================================================
    // V2(Delta)：InteractionManager 旧方案（sliderDelta -> 连续控制）（保留）
    // =======================================================

    public void AdjustExposure(float sliderDelta)
    {
        if (skyboxMaterial == null) return;

        float delta = sliderDelta * exposurePerSliderDelta;

        if (Mathf.Abs(delta) <= 0.00001f)
        {
            if (updateProbeOnlyWhenIdle) TryRenderProbeIfDirty();
            return;
        }

        currentExposure = Mathf.Clamp(currentExposure + delta, minExposure, maxExposure);
        ApplyToSkybox(force: false);

        if (!updateProbeOnlyWhenIdle)
            TryRenderProbeIfDirty();
    }

    public void AdjustRotation(float sliderDelta)
    {
        if (skyboxMaterial == null) return;

        float dYaw = sliderDelta * yawDegreesPerSliderDelta;

        if (Mathf.Abs(dYaw) <= 0.00001f)
        {
            if (updateProbeOnlyWhenIdle) TryRenderProbeIfDirty();
            return;
        }

        currentYaw += dYaw;
        currentYaw = Mathf.Repeat(currentYaw, 360f);

        ApplyToSkybox(force: false);

        if (!updateProbeOnlyWhenIdle)
            TryRenderProbeIfDirty();
    }

    // =======================================================
    // V1：旧接口（move 控制）—— 保留兼容
    // =======================================================

    public void UpdateRotationFromRightHand(OneHandStatus rightHand)
    {
        if (skyboxMaterial == null || rightHand == null) return;

        bool isMoving = IsMoveCommand(rightHand.move);
        if (!isMoving)
        {
            if (updateProbeOnlyWhenIdle)
                TryRenderProbeIfDirty();
            return;
        }

        float dt = Time.deltaTime;
        float dPitch = 0f;
        float dYaw = 0f;

        if (rightHand.move == "Right") dPitch = rotationXSpeed * dt;
        else if (rightHand.move == "Left") dPitch = -rotationXSpeed * dt;

        if (rightHand.move == "Up") dYaw = rotationYSpeed * dt;
        else if (rightHand.move == "Down") dYaw = -rotationYSpeed * dt;

        currentPitch += dPitch;
        currentYaw += dYaw;
        currentYaw = Mathf.Repeat(currentYaw, 360f);

        ApplyToSkybox(force: false);

        if (!updateProbeOnlyWhenIdle)
            TryRenderProbeIfDirty();
    }

    public void UpdateExposureFromLeftHand(OneHandStatus leftHand)
    {
        if (skyboxMaterial == null || leftHand == null) return;

        bool isMoving = IsMoveCommand(leftHand.move);
        if (!isMoving)
        {
            if (updateProbeOnlyWhenIdle)
                TryRenderProbeIfDirty();
            return;
        }

        float dt = Time.deltaTime;
        float delta = 0f;

        if (leftHand.move == "Up") delta = exposureSpeed * dt;
        else if (leftHand.move == "Down") delta = -exposureSpeed * dt;

        if (Mathf.Abs(delta) > 0f)
        {
            currentExposure = Mathf.Clamp(currentExposure + delta, minExposure, maxExposure);
            ApplyToSkybox(force: false);

            if (!updateProbeOnlyWhenIdle)
                TryRenderProbeIfDirty();
        }
    }

    // =======================================================
    // Reset 系列
    // =======================================================
    public void ResetExposure()
    {
        currentExposure = initialExposure;
        ApplyToSkybox(force: true);
        Debug.Log("环境曝光已重置");
    }

    public void ResetRotation()
    {
        currentPitch = initialPitch;
        currentYaw = initialYaw;
        ApplyToSkybox(force: true);
        Debug.Log("环境旋转已重置");
    }

    public void ResetLight()
    {
        currentPitch = initialPitch;
        currentYaw = initialYaw;
        currentExposure = initialExposure;
        ApplyToSkybox(force: true);
        Debug.Log("环境光已整体重置");
    }

    // =======================================================
    // 核心：应用到 Skybox + dirty 标记 + GI 节流
    // =======================================================
    private void ApplyToSkybox(bool force)
    {
        if (skyboxMaterial == null) return;

        if (skyboxMaterial.HasProperty("_Exposure"))
            skyboxMaterial.SetFloat("_Exposure", currentExposure);

        if (skyboxMaterial.HasProperty("_Rotation"))
            skyboxMaterial.SetFloat("_Rotation", currentYaw);

        if (skyboxMaterial.HasProperty("_XRotation"))
            skyboxMaterial.SetFloat("_XRotation", currentPitch);

        RenderSettings.skybox = skyboxMaterial;

        float dYaw = Mathf.Abs(Mathf.DeltaAngle(_lastAppliedYaw, currentYaw));
        float dPitch = Mathf.Abs(Mathf.DeltaAngle(_lastAppliedPitch, currentPitch));
        float dExp = Mathf.Abs(_lastAppliedExposure - currentExposure);

        bool changedEnough =
            force ||
            dYaw >= probeMinAngleDelta ||
            dPitch >= probeMinAngleDelta ||
            dExp >= probeMinExposureDelta;

        if (changedEnough)
        {
            _envDirty = true;
            _probeDirty = true;

            _lastAppliedYaw = currentYaw;
            _lastAppliedPitch = currentPitch;
            _lastAppliedExposure = currentExposure;
        }

        if (updateDynamicGI && _envDirty && Time.time >= _nextAllowedGITime)
        {
            _nextAllowedGITime = Time.time + giUpdateCooldown;
            DynamicGI.UpdateEnvironment();
            _envDirty = false;
        }
    }

    // =======================================================
    // 反射探针：节流渲染
    // =======================================================
    private void TryRenderProbeIfDirty()
    {
        if (!updateReflectionProbes) return;
        if (!_probeDirty) return;
        if (reflectionProbes == null || reflectionProbes.Length == 0) return;

        if (Time.time < _nextAllowedProbeTime) return;
        if (_probeRenderQueued) return;

        _nextAllowedProbeTime = Time.time + probeUpdateCooldown;
        StartCoroutine(RenderProbesNextFrame());
    }

    private IEnumerator RenderProbesNextFrame()
    {
        _probeRenderQueued = true;

        yield return null;

        if (reflectionProbes != null)
        {
            for (int i = 0; i < reflectionProbes.Length; i++)
            {
                var p = reflectionProbes[i];
                if (p == null) continue;
                p.RenderProbe();
            }
        }

        _probeDirty = false;
        _probeRenderQueued = false;
    }

    private bool IsMoveCommand(string move)
    {
        return move == "Right" || move == "Left" || move == "Up" || move == "Down";
    }

    // =======================================================
    // （可选）对外查询（调试/显示用）
    // =======================================================
    public float GetCurrentExposure() => currentExposure;
    public float GetCurrentYaw() => currentYaw;
    public float GetCurrentPitch() => currentPitch;

    public Texture GetCurrentHDRITexture() => GetCurrentHDRITextureFromMaterial();
}
