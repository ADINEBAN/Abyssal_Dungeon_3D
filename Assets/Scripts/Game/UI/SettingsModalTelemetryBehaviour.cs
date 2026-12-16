using System;
using UnityEngine;
using UnityEngine.UI;

namespace AbyssGame
{
    /// <summary>
    /// Periodically updates live GPU/FPS/memory telemetry inside the Settings Modal.
    /// Top-level MonoBehaviour in matching filename for clean Unity scene & prefab serialization.
    /// </summary>
    public sealed class SettingsModalTelemetryBehaviour : MonoBehaviour
    {
        public Func<Text> GetTelemetryText;
        private float _timer;

        private void Update()
        {
            _timer -= Time.unscaledDeltaTime;
            if (_timer > 0f) return;
            _timer = 0.35f;

            Text txt = GetTelemetryText?.Invoke();
            var gm = GraphicsManager.Instance;
            if (txt == null || gm == null) return;

            var hw = gm.HardwareReport;
            var pm = gm.PerfMonitor;
            var aq = gm.AdaptiveController;
            float fps = pm != null ? pm.SmoothedFps : (1f / Mathf.Max(0.001f, Time.unscaledDeltaTime));
            float low1 = pm != null ? pm.OnePercentLowFps : fps;
            float ms = pm != null ? pm.SmoothedCpuFrameTimeMs : (Time.unscaledDeltaTime * 1000f);
            float rScale = aq != null ? aq.CurrentRenderScale : (gm.SettingsData != null ? gm.SettingsData.renderScale : 1f);

            string memType = hw.isIntegratedOrSharedMemory
                ? $"Bộ nhớ chia sẻ ({hw.reportedVramMB} MB • An toàn ~{hw.estimatedDedicatedVramMB} MB)"
                : $"VRAM rời {hw.reportedVramMB} MB (RAM {hw.systemRamMB} MB)";

            txt.text =
                $"<color=#EBCC82>KHÍ CỤ:</color> {hw.gpuName}  •  <color=#A6D68E>Khung hình: {fps:0} FPS (Thấp 1%: {low1:0} • {ms:0.1} ms) • Sắc nét: {Mathf.RoundToInt(rScale * 100)}%</color>\n" +
                $"• Bộ nhớ: <color=#E8D9BD>{memType}</color> • Đang dùng: <color=#E8D9BD>{(pm != null ? pm.TotalAllocatedMemoryMB : 0f):0} MB</color>\n" +
                $"• Trạng thái: <color=#A6D68E>{(aq != null ? aq.StatusSummary : hw.recommendationSummary)}</color>";
        }
    }
}
