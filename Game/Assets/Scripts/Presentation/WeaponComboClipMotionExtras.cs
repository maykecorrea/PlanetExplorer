using System;
using System.Collections.Generic;

namespace PlanetDiscover.Presentation
{
    /// <summary>
    /// Tempos medidos no Blender 4.0.2 (pico de velocidade das mãos em 30 FPS) para os clipes autorados de combo,
    /// disparo, adaga, liberação arcana e <c>Rifle_Fire_Walk</c> que não constam em <c>ClipMotionTable</c> (arquivo gerado).
    /// Segue o mesmo padrão de <see cref="EnemyClipMotionExtras"/> para evitar editar código auto-gerado.
    /// Colunas: len, stride, leftContact, windupEnd, impact, recoveryStart, limb.
    /// </summary>
    public static class WeaponComboClipMotionExtras
    {
        private static readonly Dictionary<string, ClipMotionData> _data = new Dictionary<string, ClipMotionData>(StringComparer.OrdinalIgnoreCase)
        {
            { "Rifle_Fire_Walk",                     new ClipMotionData(1.767f, 0.000f, -1f, 0.245f, 0.868f, 0.950f, "RightHand") },
            { "WeaponAnim_Rifle_Burst_M",            new ClipMotionData(0.967f, 0.000f, -1f, 0.034f, 0.724f, 0.828f, "LeftHand") },
            { "WeaponAnim_Rifle_Burst_F",            new ClipMotionData(0.967f, 0.000f, -1f, 0.034f, 0.724f, 0.828f, "LeftHand") },
            { "WeaponAnim_Rifle_Snipe_M",            new ClipMotionData(1.367f, 0.000f, -1f, 0.024f, 0.683f, 0.805f, "LeftHand") },
            { "WeaponAnim_Rifle_Snipe_F",            new ClipMotionData(1.367f, 0.000f, -1f, 0.024f, 0.683f, 0.805f, "LeftHand") },
            { "WeaponAnim_Rifle_Finisher4_M",        new ClipMotionData(1.167f, 0.000f, -1f, 0.206f, 0.286f, 0.386f, "LeftHand") },
            { "WeaponAnim_Rifle_Finisher4_F",        new ClipMotionData(1.167f, 0.000f, -1f, 0.206f, 0.286f, 0.386f, "LeftHand") },
            { "WeaponAnim_Pistol_Snap_M",            new ClipMotionData(0.833f, 0.000f, -1f, 0.040f, 0.720f, 0.840f, "RightHand") },
            { "WeaponAnim_Pistol_Snap_F",            new ClipMotionData(0.833f, 0.000f, -1f, 0.040f, 0.720f, 0.840f, "RightHand") },
            { "WeaponAnim_Pistol_Fan_M",             new ClipMotionData(1.167f, 0.000f, -1f, 0.029f, 0.343f, 0.457f, "LeftHand") },
            { "WeaponAnim_Pistol_Fan_F",             new ClipMotionData(1.167f, 0.000f, -1f, 0.029f, 0.343f, 0.457f, "LeftHand") },
            { "WeaponAnim_Pistol_Finisher4_M",       new ClipMotionData(1.133f, 0.000f, -1f, 0.265f, 0.559f, 0.676f, "LeftHand") },
            { "WeaponAnim_Pistol_Finisher4_F",       new ClipMotionData(1.133f, 0.000f, -1f, 0.265f, 0.559f, 0.676f, "LeftHand") },
            { "WeaponAnim_DualPistol_Cross_M",       new ClipMotionData(0.967f, 0.000f, -1f, 0.069f, 0.448f, 0.552f, "LeftHand") },
            { "WeaponAnim_DualPistol_Cross_F",       new ClipMotionData(0.967f, 0.000f, -1f, 0.103f, 0.448f, 0.552f, "RightHand") },
            { "WeaponAnim_DualPistol_Spin_M",        new ClipMotionData(1.167f, 0.000f, -1f, 0.286f, 0.429f, 0.543f, "RightHand") },
            { "WeaponAnim_DualPistol_Spin_F",        new ClipMotionData(1.167f, 0.000f, -1f, 0.286f, 0.429f, 0.543f, "RightHand") },
            { "WeaponAnim_DualPistol_Finisher4_M",   new ClipMotionData(1.133f, 0.000f, -1f, 0.059f, 0.500f, 0.600f, "LeftHand") },
            { "WeaponAnim_DualPistol_Finisher4_F",   new ClipMotionData(1.133f, 0.000f, -1f, 0.059f, 0.500f, 0.600f, "LeftHand") },
            { "WeaponAnim_Bow_RapidShot_M",          new ClipMotionData(1.100f, 0.000f, -1f, 0.102f, 0.182f, 0.282f, "LeftHand") },
            { "WeaponAnim_Bow_RapidShot_F",          new ClipMotionData(1.100f, 0.000f, -1f, 0.102f, 0.182f, 0.282f, "LeftHand") },
            { "WeaponAnim_Bow_PowerShot_M",          new ClipMotionData(1.833f, 0.000f, -1f, 0.084f, 0.164f, 0.264f, "LeftHand") },
            { "WeaponAnim_Bow_PowerShot_F",          new ClipMotionData(1.833f, 0.000f, -1f, 0.084f, 0.164f, 0.264f, "LeftHand") },
            { "ClassAnim_Combo_StaffArcane_1",       new ClipMotionData(1.167f, 0.000f, -1f, 0.286f, 0.371f, 0.471f, "RightHand") },
            { "ClassAnim_Combo_StaffArcane_2",       new ClipMotionData(1.167f, 0.000f, -1f, 0.286f, 0.371f, 0.471f, "LeftHand") },
            { "ClassAnim_Combo_StaffArcane_3",       new ClipMotionData(1.167f, 0.000f, -1f, 0.114f, 0.371f, 0.471f, "RightHand") },
            { "ClassAnim_Combo_KatanaIaido_3",       new ClipMotionData(1.167f, 0.000f, -1f, 0.286f, 0.371f, 0.471f, "RightHand") },
            { "ClassAnim_Combo_OrbitalLance_3",      new ClipMotionData(1.167f, 0.000f, -1f, 0.286f, 0.371f, 0.471f, "RightHand") },
            { "ClassAnim_Combo_PsionicWave_3",       new ClipMotionData(1.167f, 0.000f, -1f, 0.086f, 0.371f, 0.471f, "RightHand") },
            { "ClassAnim_Combo_DaggerFlurry_3",      new ClipMotionData(1.167f, 0.000f, -1f, 0.029f, 0.314f, 0.429f, "RightHand") },
            { "WeaponAnim_Dagger_Slash1_M",          new ClipMotionData(1.167f, 0.000f, -1f, 0.206f, 0.286f, 0.386f, "RightHand") },
            { "WeaponAnim_Dagger_Slash1_F",          new ClipMotionData(1.167f, 0.000f, -1f, 0.206f, 0.286f, 0.386f, "RightHand") },
            { "WeaponAnim_Dagger_Backhand2_M",       new ClipMotionData(1.167f, 0.000f, -1f, 0.029f, 0.286f, 0.400f, "RightHand") },
            { "WeaponAnim_Dagger_Backhand2_F",       new ClipMotionData(1.167f, 0.000f, -1f, 0.029f, 0.286f, 0.400f, "RightHand") },
            { "WeaponAnim_Dagger_LungeStab3_M",      new ClipMotionData(1.167f, 0.000f, -1f, 0.263f, 0.343f, 0.443f, "RightHand") },
            { "WeaponAnim_Dagger_LungeStab3_F",      new ClipMotionData(1.167f, 0.000f, -1f, 0.263f, 0.343f, 0.443f, "RightHand") },
            { "CastAnim_PlasmaNova_Release_M",       new ClipMotionData(1.167f, 0.000f, -1f, 0.314f, 0.400f, 0.500f, "LeftHand") },
            { "CastAnim_PlasmaNova_Release_F",       new ClipMotionData(1.167f, 0.000f, -1f, 0.314f, 0.400f, 0.500f, "LeftHand") },
            { "CastAnim_ChronoAstrolabe_Release_M",  new ClipMotionData(1.167f, 0.000f, -1f, 0.086f, 0.429f, 0.529f, "RightHand") },
            { "CastAnim_ChronoAstrolabe_Release_F",  new ClipMotionData(1.167f, 0.000f, -1f, 0.086f, 0.429f, 0.529f, "RightHand") },
            { "CastAnim_PsionicDominion_Release_M",  new ClipMotionData(1.167f, 0.000f, -1f, 0.057f, 0.143f, 0.257f, "LeftHand") },
            { "CastAnim_PsionicDominion_Release_F",  new ClipMotionData(1.167f, 0.000f, -1f, 0.057f, 0.143f, 0.257f, "LeftHand") },
        };

        public static bool TryGet(string clipName, out ClipMotionData data)
            => _data.TryGetValue(clipName ?? string.Empty, out data);
    }
}
