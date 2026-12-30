using System;
using System.Collections.Generic;
using UnityEngine;

namespace PlanetDiscover.Presentation
{
    /// <summary>
    /// Pool ultra-leve (Zero-GC) de Point Lights URP sem sombra (LightShadows.None) para dar peso físico real
    /// às habilidades (iluminando o chão, pedras, armaduras e inimigos em tempo real sem derrubar FPS).
    /// - Limite rígido de 8 luzes simultâneas para máxima estabilidade em qualquer GPU Desktop.
    /// - Suporta clarões instantâneos (SpawnFlashLight) e luzes sustentadas pulsantes para Campos/Orbes (AcquireSustainedLight).
    /// </summary>
    public sealed class VfxDynamicLightPool : MonoBehaviour
    {
        public const int MaxSimultaneousLights = 8;

        public sealed class SustainedLightHandle
        {
            internal int SlotIndex;
            public bool IsValid => SlotIndex >= 0;
        }

        private sealed class LightSlot
        {
            public GameObject Go;
            public Light LightComp;
            public bool InUse;
            public bool IsSustained;
            public float Elapsed;
            public float Duration;
            public float BaseIntensity;
            public float IntensityMultiplier = 1f;
            public float BaseRange;
            public float FlickerAmp;
            public float FlickerHz;
            public float PhaseSeed;
            public Color BaseColor;
        }

        private static VfxDynamicLightPool _instance;
        private readonly List<LightSlot> _slots = new List<LightSlot>(MaxSimultaneousLights);

        public static int ActiveLightCount
        {
            get
            {
                if (_instance == null) return 0;
                int count = 0;
                for (int i = 0; i < _instance._slots.Count; i++)
                    if (_instance._slots[i].InUse) count++;
                return count;
            }
        }

        public static VfxDynamicLightPool EnsureInstance()
        {
            if (_instance != null) return _instance;
            var go = new GameObject("_PlanetDiscover_VfxDynamicLightPool");
            if (Application.isPlaying) DontDestroyOnLoad(go);
            _instance = go.AddComponent<VfxDynamicLightPool>();
            _instance.PrewarmSlots();
            return _instance;
        }

        private void PrewarmSlots()
        {
            if (_slots.Count >= MaxSimultaneousLights) return;
            for (int i = _slots.Count; i < MaxSimultaneousLights; i++)
            {
                var lgo = new GameObject($"VfxPointLight_{i}");
                lgo.transform.SetParent(transform, false);
                var l = lgo.AddComponent<Light>();
                l.type = LightType.Point;
                l.shadows = LightShadows.None; // Custo mínimo na GPU URP Forward/Forward+!
                l.renderMode = LightRenderMode.Auto;
                l.enabled = false;
                _slots.Add(new LightSlot
                {
                    Go = lgo,
                    LightComp = l,
                    InUse = false,
                    IntensityMultiplier = 1f,
                    PhaseSeed = i * 1.73f
                });
            }
        }

        /// <summary>
        /// Dispara um clarão de impacto ou relâmpago (curva rápida de subida e queda exponencial suave).
        /// </summary>
        public static void SpawnFlashLight(Vector3 worldPos, Color color, float peakIntensity = 12f, float range = 8.5f, float duration = 0.28f, float flickerAmp = 0.22f)
        {
            var inst = EnsureInstance();
            int idx = inst.AllocateSlot(preferNonSustained: true);
            if (idx < 0) return;

            var s = inst._slots[idx];
            s.InUse = true;
            s.IsSustained = false;
            s.Elapsed = 0f;
            s.Duration = Mathf.Max(0.06f, duration);
            s.BaseIntensity = Mathf.Clamp(peakIntensity, 0.5f, 28f);
            s.IntensityMultiplier = 1f;
            s.BaseRange = Mathf.Clamp(range, 1.5f, 22f);
            s.FlickerAmp = Mathf.Clamp01(flickerAmp);
            s.FlickerHz = 28f;
            s.BaseColor = color;
            s.Go.transform.position = worldPos + Vector3.up * 0.85f;
            s.LightComp.color = color;
            s.LightComp.range = s.BaseRange;
            s.LightComp.intensity = s.BaseIntensity;
            s.LightComp.enabled = true;
        }

        /// <summary>
        /// Adquire uma luz contínua pulsante para Campos Persistentes no Chão ou Orbes Flutuantes.
        /// Deve ser devolvida via ReleaseSustainedLight ao término da entidade.
        /// </summary>
        public static SustainedLightHandle AcquireSustainedLight(Vector3 worldPos, Color color, float intensity = 5.5f, float range = 9.0f, float flickerAmp = 0.16f)
        {
            var inst = EnsureInstance();
            int idx = inst.AllocateSlot(preferNonSustained: true);
            if (idx < 0) return new SustainedLightHandle { SlotIndex = -1 };

            var s = inst._slots[idx];
            s.InUse = true;
            s.IsSustained = true;
            s.Elapsed = 0f;
            s.Duration = 0f;
            s.BaseIntensity = Mathf.Clamp(intensity, 0.5f, 20f);
            s.IntensityMultiplier = 1f;
            s.BaseRange = Mathf.Clamp(range, 1.5f, 22f);
            s.FlickerAmp = Mathf.Clamp01(flickerAmp);
            s.FlickerHz = 9f;
            s.BaseColor = color;
            s.Go.transform.position = worldPos + Vector3.up * 1.15f;
            s.LightComp.color = color;
            s.LightComp.range = s.BaseRange;
            s.LightComp.intensity = s.BaseIntensity;
            s.LightComp.enabled = true;
            return new SustainedLightHandle { SlotIndex = idx };
        }

        public static void UpdateSustainedLight(SustainedLightHandle handle, Vector3 worldPos, float intensityMultiplier = 1f, float rangeOverride = -1f)
        {
            if (_instance == null || handle == null || handle.SlotIndex < 0 || handle.SlotIndex >= _instance._slots.Count) return;
            var s = _instance._slots[handle.SlotIndex];
            if (!s.InUse || !s.IsSustained) return;
            s.Go.transform.position = worldPos + Vector3.up * 1.15f;
            if (rangeOverride > 0.5f) s.BaseRange = rangeOverride;
            s.LightComp.range = s.BaseRange;
            s.IntensityMultiplier = Mathf.Max(0f, intensityMultiplier);
            float flick = 1f + Mathf.Sin((Time.time + s.PhaseSeed) * s.FlickerHz) * s.FlickerAmp;
            s.LightComp.intensity = s.BaseIntensity * flick * s.IntensityMultiplier;
        }

        public static void ReleaseSustainedLight(SustainedLightHandle handle)
        {
            if (_instance == null || handle == null || handle.SlotIndex < 0 || handle.SlotIndex >= _instance._slots.Count) return;
            var s = _instance._slots[handle.SlotIndex];
            s.InUse = false;
            s.IsSustained = false;
            s.IntensityMultiplier = 1f;
            s.LightComp.enabled = false;
            handle.SlotIndex = -1;
        }

        public static void ReleaseAll()
        {
            if (_instance == null) return;
            for (int i = 0; i < _instance._slots.Count; i++)
            {
                _instance._slots[i].InUse = false;
                _instance._slots[i].IsSustained = false;
                _instance._slots[i].IntensityMultiplier = 1f;
                if (_instance._slots[i].LightComp != null)
                    _instance._slots[i].LightComp.enabled = false;
            }
        }

        private int AllocateSlot(bool preferNonSustained)
        {
            PrewarmSlots();
            // 1. Primeiro busca slot livre
            for (int i = 0; i < _slots.Count; i++)
                if (!_slots[i].InUse) return i;

            // 2. Se cheio, recicla o flash mais antigo (nunca derruba uma luz sustentada de campo se houver flash)
            int oldestIdx = -1;
            float oldestAge = -1f;
            for (int i = 0; i < _slots.Count; i++)
            {
                if (preferNonSustained && _slots[i].IsSustained) continue;
                if (_slots[i].Elapsed > oldestAge)
                {
                    oldestAge = _slots[i].Elapsed;
                    oldestIdx = i;
                }
            }
            return oldestIdx >= 0 ? oldestIdx : 0;
        }

        private void Update()
        {
            float dt = Time.deltaTime;
            if (dt <= 0f) return;

            for (int i = 0; i < _slots.Count; i++)
            {
                var s = _slots[i];
                if (!s.InUse) continue;
                s.Elapsed += dt;

                if (s.IsSustained)
                {
                    float flick = 1f + Mathf.Sin((s.Elapsed + s.PhaseSeed) * s.FlickerHz) * s.FlickerAmp;
                    s.LightComp.intensity = s.BaseIntensity * flick * s.IntensityMultiplier;
                    continue;
                }

                float t = Mathf.Clamp01(s.Elapsed / s.Duration);
                if (t >= 1f)
                {
                    s.InUse = false;
                    s.LightComp.enabled = false;
                    continue;
                }

                // Curva cinematográfica: pico rápido nos primeiros 15%, decaimento cúbico suave
                float env = t < 0.15f ? (t / 0.15f) : Mathf.Pow(1f - ((t - 0.15f) / 0.85f), 2.2f);
                float flickF = 1f + Mathf.Sin((s.Elapsed + s.PhaseSeed) * s.FlickerHz) * s.FlickerAmp;
                s.LightComp.intensity = s.BaseIntensity * env * flickF;
            }
        }
    }
}
